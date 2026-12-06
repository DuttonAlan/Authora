"""Fills Authora with data and checks that it survives an upgrade and a restore. Called by run.sh with a step:

seed      on the previous release: creates a User with an authenticator app, a Group with a Role and a Client, and
          signs the User in to the Client.
upgraded  the User is still signed in, the Refresh Token works, and so does everything in check_data.
change    creates a User who must be gone after the restore.
restored  that User is gone, the old Session and Refresh Token do not work, and everything in check_data does.

What a step must remember for the next one is in /tmp/state.json. Runs in the "runner" container.
"""

import base64
import hashlib
import hmac
import html
import json
import os
import re
import secrets
import struct
import sys
import time
from urllib.parse import parse_qs, urlsplit

import httpx

ISSUER = "https://authora:9443"
STATE = "/tmp/state.json"
ADMIN_EMAIL = "admin@example.com"
USER_EMAIL = "jane@example.com"
LATER_EMAIL = "later@example.com"
REDIRECT_URI = "https://app.example.com/callback"


def expect(condition, message):
    if not condition:
        sys.exit(f"check: {message}")


def expect_status(response, status):
    expect(response.status_code == status,
           f"{response.request.method} {response.request.url.path} returned {response.status_code}, "
           f"expected {status}: {response.text[:500]}")
    return response


def browser():
    return httpx.Client(base_url=ISSUER, verify=False, timeout=30)


def wait_until_healthy():
    deadline = time.monotonic() + 120
    result = "no answer"
    while time.monotonic() < deadline:
        try:
            response = httpx.get(f"{ISSUER}/health", verify=False, timeout=10)
            if response.status_code == 200:
                return
            result = response.text
        except httpx.TransportError as error:
            result = str(error)
        time.sleep(1)
    sys.exit(f"check: Authora is not healthy: {result}")


def submit(http, page, field, values):
    """Submits the form of a page that contains the field, with its hidden inputs, like a browser does."""
    for form in re.findall(r"<form.*?</form>", page.text, re.DOTALL):
        if f'name="{field}"' not in form or 'type="hidden" name="Code"' in form:
            continue
        data = {}
        for tag in re.findall(r"<input[^>]*>", form):
            attributes = dict(re.findall(r'([\w-]+)="([^"]*)"', tag))
            if attributes.get("type") == "hidden" and "name" in attributes:
                data[attributes["name"]] = html.unescape(attributes.get("value", ""))
        return http.post(str(page.url), data=data | values)
    sys.exit(f"check: {page.url} has no form with the field {field}.")


def follow(http, response):
    """Follows redirects within Authora and returns the first other response."""
    while response.is_redirect:
        target = response.headers["Location"]
        if target.startswith("https://") and not target.startswith(ISSUER):
            break
        response = http.get(target)
    return response


def totp_code(state):
    """The next code of the authenticator app. A code works only once, so this waits for a new one."""
    while (step := int(time.time()) // 30) <= state.get("totp_step", 0):
        time.sleep(1)
    state["totp_step"] = step
    secret = state["totp_secret"]
    key = base64.b32decode(secret + "=" * (-len(secret) % 8))
    digest = hmac.new(key, struct.pack(">Q", step), hashlib.sha1).digest()
    offset = digest[-1] & 15
    return f"{(struct.unpack('>I', digest[offset:offset + 4])[0] & 0x7FFFFFFF) % 1_000_000:06}"


def administrator():
    """Signs in to the admin interface with the password and returns a function that calls the admin API."""
    http = browser()
    login = follow(http, http.get("/admin/signin"))
    follow(http, submit(http, login, "Password", {"Email": ADMIN_EMAIL, "Password": os.environ["ADMIN_PASSWORD"]}))
    expect("__Host-authora_admin" in http.cookies, "The administrator cannot sign in.")

    def call(method, path, body=None, status=200):
        response = http.request(method, f"/api{path}", json=body, headers={"X-Authora-Admin": "1"})
        expect_status(response, status)
        return response.json() if response.content else None

    return call


def token_request(state, **parameters):
    return httpx.post(f"{ISSUER}/oauth/token", data=parameters, auth=(state["client_id"], state["client_secret"]),
                      verify=False, timeout=30)


def sign_in_to_client(state):
    """The Authorization Code flow with password and authenticator app, in a new browser. Returns the tokens."""
    http = browser()
    verifier = secrets.token_urlsafe(48)
    challenge = base64.urlsafe_b64encode(hashlib.sha256(verifier.encode()).digest()).rstrip(b"=").decode()
    page = follow(http, http.get("/oauth/authorize", params={
        "client_id": state["client_id"], "response_type": "code", "redirect_uri": REDIRECT_URI,
        "scope": "openid email", "state": "s", "code_challenge": challenge, "code_challenge_method": "S256"}))
    page = follow(http, submit(http, page, "Password", {"Email": USER_EMAIL, "Password": state["password"]}))
    expect("/account/login" not in page.url.path or page.is_redirect or 'name="Code"' in page.text,
           "The User cannot sign in with their password.")
    result = follow(http, submit(http, page, "Code", {"Code": totp_code(state)}))
    expect(result.is_redirect, f"The code of the authenticator app was not accepted: {result.url}")

    code = parse_qs(urlsplit(result.headers["Location"]).query)["code"][0]
    tokens = expect_status(token_request(state, grant_type="authorization_code", code=code, code_verifier=verifier,
                                         redirect_uri=REDIRECT_URI), 200).json()
    state["cookies"] = dict(http.cookies)
    state["refresh_token"] = tokens["refresh_token"]
    return tokens


def is_signed_in(state):
    # As a header, because the cookie jar does not match cookies set by hand to a host name without a dot.
    cookie = "; ".join(f"{name}={value}" for name, value in state["cookies"].items())
    return httpx.get(f"{ISSUER}/account/security", headers={"Cookie": cookie}, verify=False, timeout=30).status_code == 200


def key_ids():
    return [key["kid"] for key in httpx.get(f"{ISSUER}/.well-known/jwks.json", verify=False).json()["keys"]]


def check_data(state):
    """Password, authenticator app, Client Secret, User Id, rights, signing key and audit log are intact."""
    tokens = sign_in_to_client(state)
    claims = httpx.get(f"{ISSUER}/oauth/userinfo", verify=False,
                       headers={"Authorization": f"Bearer {tokens['access_token']}"}).json()
    expect(claims.get("sub") == state["user_id"] and claims.get("email") == USER_EMAIL, f"Wrong UserInfo: {claims}")
    expect(key_ids() == state["key_ids"], "The signing keys changed.")

    api = administrator()
    permissions = {permission["name"] for permission in api("GET", f"/users/{state['user_id']}/permissions")}
    expect(permissions == {"groups.read"}, f"The User has other Permissions: {permissions}")
    verification = api("GET", "/audit-events/verification")
    expect(verification["isIntact"] and verification["eventsChecked"] > 0, f"The audit log is not intact: {verification}")
    return api


def seed(state):
    api = administrator()
    state["password"] = f"user-{secrets.token_hex(16)}"
    user_id = api("POST", "/users", {"email": USER_EMAIL, "firstName": "Jane", "lastName": "Doe",
                                     "password": state["password"]}, 201)["id"]
    state["user_id"] = user_id

    permission = next(p["id"] for p in api("GET", "/permissions") if p["name"] == "groups.read")
    role = api("POST", "/roles", {"name": "reader", "displayName": "Reader"}, 201)["id"]
    api("PUT", f"/roles/{role}/permissions/{permission}", status=204)
    group = api("POST", "/groups", {"name": "staff", "displayName": "Staff"}, 201)["id"]
    api("PUT", f"/groups/{group}/roles/{role}", status=204)
    api("PUT", f"/groups/{group}/members/{user_id}", status=204)

    scopes = [scope["id"] for scope in api("GET", "/scopes") if scope["name"] in ("openid", "email")]
    client = api("POST", "/clients", {"name": "App", "type": "Confidential", "redirectUris": [REDIRECT_URI],
                                      "scopeIds": scopes}, 201)
    state["client_id"], state["client_secret"] = client["id"], client["secret"]["secret"]
    api("PUT", f"/clients/{client['id']}/first-party", status=204)

    # The secret of the authenticator app is encrypted with the Data Protection keys.
    http = browser()
    follow(http, submit(http, http.get("/account/login"), "Password", {"Email": USER_EMAIL, "Password": state["password"]}))
    page = follow(http, http.get("/account/security/authenticator"))
    match = re.search(r'<code class="secret">([^<]+)</code>', page.text)
    expect(match, "The page to set up an authenticator app has no secret.")
    state["totp_secret"] = re.sub(r"\s", "", match.group(1))
    done = follow(http, submit(http, page, "Code", {"Code": totp_code(state)}))
    expect('class="codes"' in done.text, "The authenticator app was not set up.")

    state["key_ids"] = key_ids()
    sign_in_to_client(state)
    expect(is_signed_in(state), "The User is not signed in.")

    # The audit log is sealed in the background; the backup should contain a chain.
    deadline = time.monotonic() + 120
    while api("GET", "/audit-events/verification")["eventsChecked"] == 0:
        expect(time.monotonic() < deadline, "The audit log was not sealed.")
        time.sleep(2)


def upgraded(state):
    expect(is_signed_in(state), "The upgrade signed the User out.")
    expect_status(token_request(state, grant_type="refresh_token", refresh_token=state["refresh_token"]), 200)
    check_data(state)


def change(_):
    administrator()("POST", "/users", {"email": LATER_EMAIL, "firstName": "Later", "lastName": "User",
                                       "password": f"later-{secrets.token_hex(16)}"}, 201)


def restored(state):
    expect(not is_signed_in(state), "A Session of the backup still works.")
    refreshed = token_request(state, grant_type="refresh_token", refresh_token=state["refresh_token"])
    expect(refreshed.status_code == 400, "A Refresh Token of the backup still works.")
    api = check_data(state)
    expect(api("GET", f"/users?search={LATER_EMAIL}")["total"] == 0, "The backup was not restored.")


def main():
    step = {"seed": seed, "upgraded": upgraded, "change": change, "restored": restored}[sys.argv[1]]
    state = {}
    if os.path.exists(STATE):
        with open(STATE, encoding="utf-8") as file:
            state = json.load(file)

    wait_until_healthy()
    step(state)

    with open(STATE, "w", encoding="utf-8") as file:
        json.dump(state, file)
    print(f"check: {sys.argv[1]} passed")


if __name__ == "__main__":
    main()
