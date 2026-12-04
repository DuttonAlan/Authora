// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using Authora.Api.Authentication;
using Authora.Api.Pages.Account;
using Authora.Core.Abstractions;
using Authora.Core.Application.Authorization;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;
using Authora.Infrastructure.Cleanup;
using Authora.Infrastructure.Persistence;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Checks pushed authorization requests (RFC 9126): the endpoint authenticates the Client and validates the
///     request, and the authorization endpoint accepts its single-use, short-lived reference instead of the parameters.
/// </summary>
/// <param name="factory">The Api under test.</param>
public sealed class PushedAuthorizationRequestTests(AuthoraApiFactory factory) : IClassFixture<AuthoraApiFactory>
{
    private const string Secret = "par-test-client-secret-0123456789";

    private const string RequestUriPrefix = "urn:ietf:params:oauth:request_uri:";

    // Cookies are sent explicitly, see IdTokenTests.
    private readonly HttpClient _client = factory.CreateClient(
        new WebApplicationFactoryClientOptions { BaseAddress = AuthoraApiFactory.BaseAddress, AllowAutoRedirect = false, HandleCookies = false });

    [Fact]
    public async Task Push_ThenAuthorize_IssuesCodeThatGetsTokens()
    {
        var sessionToken = await factory.CreateSessionAsync(await factory.CreateUserAsync());
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");

        using var push = await PushAsync(AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid"));

        Assert.Equal(HttpStatusCode.Created, push.StatusCode);
        Assert.True(push.Headers.CacheControl?.NoStore);

        var body = await push.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        var requestUri = body.GetProperty("request_uri").GetString()!;
        Assert.StartsWith(RequestUriPrefix, requestUri, StringComparison.Ordinal);
        Assert.Equal(60, body.GetProperty("expires_in").GetInt32());

        var reference = Reference(clientId, requestUri);
        using var response = await AuthorizationCodeFlow.AllowAsync(_client, reference, reference, sessionToken);

        var code = AssertCode(response, redirectUri, "test-state");

        using var token = await ExchangeAsync(clientId, redirectUri, code);
        Assert.Equal(HttpStatusCode.OK, token.StatusCode);
    }

    [Fact]
    public async Task Consent_CarriesOnlyTheReference()
    {
        var sessionToken = await factory.CreateSessionAsync(await factory.CreateUserAsync());
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var requestUri = await PushRequestUriAsync(AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid"));

        using var consent = await AuthorizationCodeFlow.GetAsync(_client, Reference(clientId, requestUri), sessionToken);

        Assert.Equal(HttpStatusCode.OK, consent.StatusCode);

        var html = await consent.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("name=\"request_uri\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"code_challenge\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"redirect_uri\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Authorize_IgnoresOtherQueryParameters()
    {
        var sessionToken = await factory.CreateSessionAsync(await factory.CreateUserAsync());
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var (_, otherRedirectUri) = await factory.CreatePublicClientAsync("openid");
        var requestUri = await PushRequestUriAsync(AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid"));

        // Changed in the browser: neither the Redirect URI nor the state of the pushed request change.
        var changed = Reference(clientId, requestUri);
        changed["redirect_uri"] = otherRedirectUri;
        changed["state"] = "changed-state";
        changed["code_challenge"] = "changed";

        using var response = await AuthorizationCodeFlow.AllowAsync(_client, changed, changed, sessionToken);

        AssertCode(response, redirectUri, "test-state");
    }

    [Fact]
    public async Task Reference_IsSingleUse()
    {
        var sessionToken = await factory.CreateSessionAsync(await factory.CreateUserAsync());
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var reference = Reference(clientId, await PushRequestUriAsync(AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid")));

        using (var first = await AuthorizationCodeFlow.AllowAsync(_client, reference, reference, sessionToken))
        {
            AssertCode(first, redirectUri, "test-state");
        }

        using var second = await AuthorizationCodeFlow.GetAsync(_client, reference, sessionToken);

        AssertNotRedirected(second);
    }

    [Fact]
    public async Task Reference_IsConsumedByAnErrorResponse()
    {
        var sessionToken = await factory.CreateSessionAsync(await factory.CreateUserAsync());
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var reference = Reference(clientId, await PushRequestUriAsync(AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid")));
        var antiforgery = await OpenConsentAsync(reference, sessionToken);

        // The User denies the request on the consent screen.
        using (var deny = await SubmitConsentAsync(reference, sessionToken, antiforgery, "deny"))
        {
            Assert.Equal(HttpStatusCode.SeeOther, deny.StatusCode);
            Assert.Equal("access_denied", QueryHelpers.ParseQuery(deny.Headers.Location!.Query)["error"].Single());
        }

        // The consent form submitted again, e.g. from a second tab, gets no second response.
        using (var allow = await SubmitConsentAsync(reference, sessionToken, antiforgery, "allow"))
        {
            AssertNotRedirected(allow);
        }

        using var reopened = await AuthorizationCodeFlow.GetAsync(_client, reference, sessionToken);
        AssertNotRedirected(reopened);
    }

    [Fact]
    public async Task Reference_StaysValidUntilTheResponse()
    {
        var sessionToken = await factory.CreateSessionAsync(await factory.CreateUserAsync());
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var reference = Reference(clientId, await PushRequestUriAsync(AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid")));

        // Opening the consent screen does not consume the reference, so the page can be shown again.
        using (var first = await AuthorizationCodeFlow.GetAsync(_client, reference, sessionToken))
        {
            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        }

        using var response = await AuthorizationCodeFlow.AllowAsync(_client, reference, reference, sessionToken);

        AssertCode(response, redirectUri, "test-state");
    }

    [Fact]
    public async Task ExpiredReference_IsRejectedWithoutRedirect()
    {
        var sessionToken = await factory.CreateSessionAsync(await factory.CreateUserAsync());
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var requestUri = await PushRequestUriAsync(AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid"));

        await ExpireAsync(clientId);

        using var response = await AuthorizationCodeFlow.GetAsync(_client, Reference(clientId, requestUri), sessionToken);

        AssertNotRedirected(response);
    }

    [Fact]
    public async Task FirstUse_ExtendsTheLifetimeForTheInteraction()
    {
        var sessionToken = await factory.CreateSessionAsync(await factory.CreateUserAsync());
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var reference = Reference(clientId, await PushRequestUriAsync(AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid")));

        using (var consent = await AuthorizationCodeFlow.GetAsync(_client, reference, sessionToken))
        {
            Assert.Equal(HttpStatusCode.OK, consent.StatusCode);
        }

        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
        var pushed = await context.PushedAuthorizationRequests.SingleAsync(request => request.ClientId == clientId, TestContext.Current.CancellationToken);

        Assert.NotNull(pushed.InteractionStartedAt);
        Assert.Equal(pushed.InteractionStartedAt.Value + PushedAuthorizationRequest.InteractionLifetime, pushed.ExpiresAt);
        Assert.Null(pushed.ConsumedAt);
    }

    [Fact]
    public async Task UnknownReference_IsRejectedWithoutRedirect()
    {
        var sessionToken = await factory.CreateSessionAsync(await factory.CreateUserAsync());
        var (clientId, _) = await factory.CreatePublicClientAsync("openid");

        using var response = await AuthorizationCodeFlow.GetAsync(_client, Reference(clientId, RequestUriPrefix + "unknown"), sessionToken);

        AssertNotRedirected(response);
    }

    [Fact]
    public async Task ReferenceOfAnotherClient_IsRejectedWithoutRedirect()
    {
        var sessionToken = await factory.CreateSessionAsync(await factory.CreateUserAsync());
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var (otherClientId, _) = await factory.CreatePublicClientAsync("openid");
        var requestUri = await PushRequestUriAsync(AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid"));

        using var foreign = await AuthorizationCodeFlow.GetAsync(_client, Reference(otherClientId, requestUri), sessionToken);
        AssertNotRedirected(foreign);

        using var withoutClientId = await AuthorizationCodeFlow.GetAsync(_client, new() { ["request_uri"] = requestUri }, sessionToken);
        AssertNotRedirected(withoutClientId);
    }

    [Fact]
    public async Task Push_InvalidRequest_AnswersWithJsonError()
    {
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");

        var unknownScope = AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid unknown-scope");
        await AssertPushErrorAsync(unknownScope, HttpStatusCode.BadRequest, "invalid_scope");

        // The Redirect URI is not trusted, but the error goes to the Client directly anyway.
        var unregistered = AuthorizationCodeFlow.Parameters(clientId, "https://evil.example.com/callback", "openid");
        await AssertPushErrorAsync(unregistered, HttpStatusCode.BadRequest, "invalid_request");

        var withoutPkce = AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid");
        withoutPkce.Remove("code_challenge");
        withoutPkce.Remove("code_challenge_method");
        await AssertPushErrorAsync(withoutPkce, HttpStatusCode.BadRequest, "invalid_request");

        var withRequestUri = AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid");
        withRequestUri["request_uri"] = RequestUriPrefix + "pushed";
        await AssertPushErrorAsync(withRequestUri, HttpStatusCode.BadRequest, "invalid_request");

        var withRequestObject = AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid");
        withRequestObject["request"] = "eyJhbGciOiJub25lIn0.e30.";
        await AssertPushErrorAsync(withRequestObject, HttpStatusCode.BadRequest, "request_not_supported");

        var tooLong = AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid");
        tooLong["state"] = new string('s', PushedAuthorizationRequest.MaxParametersLength);
        await AssertPushErrorAsync(tooLong, HttpStatusCode.BadRequest, "invalid_request");
    }

    [Fact]
    public async Task Push_RequiresFormBody()
    {
        using var response = await _client.PostAsJsonAsync("/oauth/par", new { client_id = Guid.NewGuid() }, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_request", (await ReadErrorAsync(response)).Error);
    }

    [Fact]
    public async Task Push_AuthenticatesTheClient()
    {
        var (clientId, redirectUri) = await CreateConfidentialClientAsync();
        var parameters = AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid");

        // client_secret_basic, without client_id in the body.
        parameters.Remove("client_id");
        using (var basic = await PushAsync(parameters, basicSecret: Secret, basicClientId: clientId))
        {
            Assert.Equal(HttpStatusCode.Created, basic.StatusCode);
        }

        using (var wrongSecret = await PushAsync(parameters, basicSecret: "wrong", basicClientId: clientId))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, wrongSecret.StatusCode);
            Assert.Equal("invalid_client", (await ReadErrorAsync(wrongSecret)).Error);
        }

        // client_secret_post.
        parameters["client_id"] = clientId.ToString();
        parameters["client_secret"] = Secret;
        using (var post = await PushAsync(parameters))
        {
            Assert.Equal(HttpStatusCode.Created, post.StatusCode);
        }

        // A Confidential Client without its Secret.
        parameters.Remove("client_secret");
        using var withoutSecret = await PushAsync(parameters);
        Assert.Equal(HttpStatusCode.Unauthorized, withoutSecret.StatusCode);

        // A Public Client must not send a Secret.
        var (publicClientId, publicRedirectUri) = await factory.CreatePublicClientAsync("openid");
        var publicParameters = AuthorizationCodeFlow.Parameters(publicClientId, publicRedirectUri, "openid");
        publicParameters["client_secret"] = Secret;
        using var publicWithSecret = await PushAsync(publicParameters);
        Assert.Equal(HttpStatusCode.Unauthorized, publicWithSecret.StatusCode);
    }

    [Fact]
    public async Task Push_ConfidentialClient_StoresNoSecret()
    {
        var (clientId, redirectUri) = await CreateConfidentialClientAsync();
        var parameters = AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid");
        parameters["client_secret"] = Secret;

        using (var push = await PushAsync(parameters))
        {
            Assert.Equal(HttpStatusCode.Created, push.StatusCode);
        }

        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
        var pushed = await context.PushedAuthorizationRequests.SingleAsync(request => request.ClientId == clientId, TestContext.Current.CancellationToken);

        Assert.DoesNotContain(Secret, pushed.Parameters, StringComparison.Ordinal);
        Assert.Empty(pushed.GetValues("client_secret"));
        Assert.Equal([redirectUri], pushed.GetValues("redirect_uri"));
    }

    [Fact]
    public async Task Resources_ArePushedAndBoundToTheCode()
    {
        var prefix = $"par{Guid.NewGuid():N}";
        var (ordersIdentifier, ordersId) = await CreateApiAsync($"{prefix}.read");
        var (billingIdentifier, billingId) = await CreateApiAsync($"{prefix}.write");
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid", $"{prefix}.read", $"{prefix}.write");
        var sessionToken = await factory.CreateSessionAsync(await factory.CreateUserAsync());

        var parameters = AuthorizationCodeFlow.Parameters(clientId, redirectUri, $"openid {prefix}.read {prefix}.write")
            .Select(parameter => new KeyValuePair<string, string>(parameter.Key, parameter.Value!))
            .ToList();

        // Validated like at the authorization endpoint: an unknown resource is rejected.
        using (var unknown = await PostFormAsync([.. parameters, new("resource", "https://unknown.example.com")]))
        {
            Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
            Assert.Equal("invalid_target", (await ReadErrorAsync(unknown)).Error);
        }

        string requestUri;

        using (var push = await PostFormAsync([.. parameters, new("resource", ordersIdentifier), new("resource", billingIdentifier)]))
        {
            Assert.Equal(HttpStatusCode.Created, push.StatusCode);
            requestUri = (await push.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("request_uri").GetString()!;
        }

        var reference = Reference(clientId, requestUri);
        using (var response = await AuthorizationCodeFlow.AllowAsync(_client, reference, reference, sessionToken))
        {
            AssertCode(response, redirectUri, "test-state");
        }

        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
        var code = await context.AuthorizationCodes.SingleAsync(code => code.ClientId == clientId, TestContext.Current.CancellationToken);

        Assert.Equal(new[] { ordersId, billingId }.Order(), code.Resources.Order());
    }

    [Fact]
    public async Task SignIn_ReturnsToTheReference()
    {
        var userId = await factory.CreateUserAsync();
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var reference = Reference(clientId, await PushRequestUriAsync(AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid")));

        using var signIn = await AuthorizationCodeFlow.GetAsync(_client, reference, sessionToken: null);

        var returned = AssertSentTo(signIn, "/account/login", "returnUrl");
        Assert.Equal(reference.Keys.Order(), returned.Keys.Order());

        var sessionToken = await factory.CreateSessionAsync(userId);
        using var response = await AuthorizationCodeFlow.AllowAsync(_client, Returned(returned), Returned(returned), sessionToken);

        AssertCode(response, redirectUri, "test-state");
    }

    [Fact]
    public async Task PromptLogin_IsSatisfiedByTheSignInDuringTheRequest()
    {
        var userId = await factory.CreateUserAsync();
        var oldSession = await factory.CreateSessionAsync(userId, signedInAt: DateTime.UtcNow.AddHours(-1));
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var parameters = AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid");
        parameters["prompt"] = "login";
        parameters["max_age"] = "0";
        var reference = Reference(clientId, await PushRequestUriAsync(parameters));

        using (var signIn = await AuthorizationCodeFlow.GetAsync(_client, reference, oldSession))
        {
            AssertSentTo(signIn, "/account/login", "returnUrl");
        }

        // Signed in again after the request started (in the next whole second, as the Session records whole seconds):
        // not sent to the sign-in page again and again.
        var startedAt = await GetInteractionStartedAtAsync(clientId);
        var newSession = await factory.CreateSessionAsync(userId, signedInAt: TruncateToSeconds(startedAt).AddSeconds(1));
        using var response = await AuthorizationCodeFlow.AllowAsync(_client, reference, reference, newSession);

        AssertCode(response, redirectUri, "test-state");
    }

    [Fact]
    public async Task PromptLogin_SessionFromTheSameSecondBeforeTheStart_MustSignIn()
    {
        var userId = await factory.CreateUserAsync();
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var parameters = AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid");
        parameters["prompt"] = "login";
        var reference = Reference(clientId, await PushRequestUriAsync(parameters));

        using (var signIn = await AuthorizationCodeFlow.GetAsync(_client, reference, sessionToken: null))
        {
            AssertSentTo(signIn, "/account/login", "returnUrl");
        }

        // Signed in at the start of the second in which the request started, so possibly before it: not a sign-in
        // for this request, although the rounded times are equal.
        var startedAt = await GetInteractionStartedAtAsync(clientId);
        var sameSecond = await factory.CreateSessionAsync(userId, signedInAt: TruncateToSeconds(startedAt));

        using var response = await AuthorizationCodeFlow.GetAsync(_client, reference, sameSecond);

        AssertSentTo(response, "/account/login", "returnUrl");
    }

    [Fact]
    public async Task SecondFactor_ReturnsToTheReference()
    {
        var userId = await factory.CreateUserAsync();
        await factory.EnrollTotpAsync(userId);
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var parameters = AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid");
        parameters["acr_values"] = "urn:authora:acr:mfa";
        var reference = Reference(clientId, await PushRequestUriAsync(parameters));

        using var stepUp = await AuthorizationCodeFlow.GetAsync(_client, reference, await factory.CreateSessionAsync(userId));

        var returned = AssertSentTo(stepUp, StepUpModel.PagePath, "returnUrl");
        Assert.Equal(reference.Keys.Order(), returned.Keys.Order());

        var steppedUp = await factory.CreateSessionAsync(userId, authenticationMethods: ["pwd", "otp"]);
        using var response = await AuthorizationCodeFlow.AllowAsync(_client, Returned(returned), Returned(returned), steppedUp);

        AssertCode(response, redirectUri, "test-state");
    }

    [Fact]
    public async Task ClientRequirement_RejectsRequestsThatWereNotPushed()
    {
        var sessionToken = await factory.CreateSessionAsync(await factory.CreateUserAsync());
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var adminToken = await factory.IssueAccessTokenAsync(await factory.CreateAdministratorAsync(), [AdminApiScope.Name]);

        using (var update = await SendAdminAsync(HttpMethod.Put, $"/api/clients/{clientId}", adminToken, new { requiresPushedAuthorizationRequests = true }))
        {
            Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
        }

        using (var get = await SendAdminAsync(HttpMethod.Get, $"/api/clients/{clientId}", adminToken))
        {
            var client = await get.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
            Assert.True(client.GetProperty("requiresPushedAuthorizationRequests").GetBoolean());
        }

        var parameters = AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid");

        using (var notPushed = await AuthorizationCodeFlow.GetAsync(_client, parameters, sessionToken))
        {
            AssertRedirectedError(notPushed, redirectUri, "invalid_request");
        }

        var reference = Reference(clientId, await PushRequestUriAsync(parameters));
        using var pushed = await AuthorizationCodeFlow.AllowAsync(_client, reference, reference, sessionToken);

        AssertCode(pushed, redirectUri, "test-state");
    }

    [Fact]
    public async Task GlobalRequirement_RejectsRequestsThatWereNotPushed_AndIsPublished()
    {
        await using var required = factory.WithWebHostBuilder(builder => builder.UseSetting("Authora:OAuth:RequirePushedAuthorizationRequests", "true"));
        using var client = required.CreateClient(
            new WebApplicationFactoryClientOptions { BaseAddress = AuthoraApiFactory.BaseAddress, AllowAutoRedirect = false, HandleCookies = false });

        var sessionToken = await factory.CreateSessionAsync(await factory.CreateUserAsync());
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var parameters = AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid");

        using (var notPushed = await AuthorizationCodeFlow.GetAsync(client, parameters, sessionToken))
        {
            AssertRedirectedError(notPushed, redirectUri, "invalid_request");
        }

        using (var push = await PostFormAsync(parameters.Select(parameter => new KeyValuePair<string, string>(parameter.Key, parameter.Value!)), client))
        {
            Assert.Equal(HttpStatusCode.Created, push.StatusCode);
        }

        var document = await client.GetFromJsonAsync<JsonElement>("/.well-known/openid-configuration", TestContext.Current.CancellationToken);
        Assert.True(document.GetProperty("require_pushed_authorization_requests").GetBoolean());
        Assert.Equal($"{AuthoraApiFactory.Issuer}/oauth/par", document.GetProperty("pushed_authorization_request_endpoint").GetString());
    }

    [Fact]
    public async Task GlobalRequirement_AdminInterfaceStillSignsIn()
    {
        await using var required = factory.WithWebHostBuilder(builder => builder.UseSetting("Authora:OAuth:RequirePushedAuthorizationRequests", "true"));
        using var client = required.CreateClient(
            new WebApplicationFactoryClientOptions { BaseAddress = AuthoraApiFactory.BaseAddress, AllowAutoRedirect = false, HandleCookies = false });

        var sessionToken = await factory.CreateSessionAsync(await factory.CreateAdministratorAsync());

        using var start = await client.GetAsync("/admin/signin", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);

        using var request = new HttpRequestMessage(HttpMethod.Get, start.Headers.Location);
        request.Headers.Add("Cookie", $"{SessionCookie.Name}={sessionToken}");
        using var authorization = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.SeeOther, authorization.StatusCode);
        Assert.True(QueryHelpers.ParseQuery(authorization.Headers.Location!.Query).ContainsKey("code"));
    }

    [Fact]
    public async Task Cleanup_DeletesExpiredAndUsedRequests()
    {
        var sessionToken = await factory.CreateSessionAsync(await factory.CreateUserAsync());
        var (usedClientId, usedRedirectUri) = await factory.CreatePublicClientAsync("openid");
        var (expiredClientId, expiredRedirectUri) = await factory.CreatePublicClientAsync("openid");
        var (openClientId, openRedirectUri) = await factory.CreatePublicClientAsync("openid");

        var used = Reference(usedClientId, await PushRequestUriAsync(AuthorizationCodeFlow.Parameters(usedClientId, usedRedirectUri, "openid")));
        using (var response = await AuthorizationCodeFlow.AllowAsync(_client, used, used, sessionToken))
        {
            AssertCode(response, usedRedirectUri, "test-state");
        }

        await PushRequestUriAsync(AuthorizationCodeFlow.Parameters(expiredClientId, expiredRedirectUri, "openid"));
        await ExpireAsync(expiredClientId);
        await PushRequestUriAsync(AuthorizationCodeFlow.Parameters(openClientId, openRedirectUri, "openid"));

        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ExpiredDataCleaner>().CleanAsync(DateTime.UtcNow, TestContext.Current.CancellationToken);

        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
        var remaining = await context.PushedAuthorizationRequests
            .Where(request => request.ClientId == usedClientId || request.ClientId == expiredClientId || request.ClientId == openClientId)
            .Select(request => request.ClientId)
            .ToListAsync(TestContext.Current.CancellationToken);

        Assert.Equal([openClientId], remaining);
    }

    private static Dictionary<string, string?> Reference(Guid clientId, string requestUri)
    {
        return new Dictionary<string, string?> { ["client_id"] = clientId.ToString(), ["request_uri"] = requestUri };
    }

    private static Dictionary<string, string?> Returned(Dictionary<string, StringValues> returned)
    {
        return returned.ToDictionary(parameter => parameter.Key, parameter => (string?)parameter.Value.Single());
    }

    private static string AssertCode(HttpResponseMessage response, string redirectUri, string state)
    {
        Assert.Equal(HttpStatusCode.SeeOther, response.StatusCode);
        Assert.StartsWith(redirectUri, response.Headers.Location!.ToString(), StringComparison.Ordinal);

        var query = QueryHelpers.ParseQuery(response.Headers.Location.Query);
        Assert.Equal(state, query["state"].Single());

        return query["code"].Single()!;
    }

    private static void AssertRedirectedError(HttpResponseMessage response, string redirectUri, string error)
    {
        Assert.Equal(HttpStatusCode.SeeOther, response.StatusCode);
        Assert.StartsWith(redirectUri, response.Headers.Location!.ToString(), StringComparison.Ordinal);
        Assert.Equal(error, QueryHelpers.ParseQuery(response.Headers.Location.Query)["error"].Single());
    }

    /// <summary>
    ///     The error is shown to the User, because the Redirect URI of an unknown or foreign reference is not trusted.
    /// </summary>
    private static void AssertNotRedirected(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    private static Dictionary<string, StringValues> AssertSentTo(HttpResponseMessage response, string pagePath, string returnUrlName)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        var location = response.Headers.Location!.OriginalString;
        Assert.StartsWith(pagePath, location, StringComparison.Ordinal);

        var returnUrl = QueryHelpers.ParseQuery(location[location.IndexOf('?', StringComparison.Ordinal)..])[returnUrlName].Single()!;
        Assert.StartsWith("/oauth/authorize?", returnUrl, StringComparison.Ordinal);

        return QueryHelpers.ParseQuery(returnUrl[returnUrl.IndexOf('?', StringComparison.Ordinal)..]);
    }

    private static async Task<(string Error, string? Description)> ReadErrorAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

        return (body.GetProperty("error").GetString()!, body.TryGetProperty("error_description", out var description) ? description.GetString() : null);
    }

    private async Task AssertPushErrorAsync(Dictionary<string, string?> parameters, HttpStatusCode statusCode, string error)
    {
        using var response = await PushAsync(parameters);

        Assert.Equal(statusCode, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(error, (await ReadErrorAsync(response)).Error);
    }

    private async Task<string> PushRequestUriAsync(Dictionary<string, string?> parameters)
    {
        using var response = await PushAsync(parameters);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

        return body.GetProperty("request_uri").GetString()!;
    }

    private Task<HttpResponseMessage> PushAsync(Dictionary<string, string?> parameters, string? basicSecret = null, Guid? basicClientId = null)
    {
        var form = parameters
            .Where(parameter => parameter.Value is not null)
            .Select(parameter => new KeyValuePair<string, string>(parameter.Key, parameter.Value!));

        return PostFormAsync(form, _client, basicClientId is null ? null : $"{basicClientId}:{basicSecret}");
    }

    private Task<HttpResponseMessage> PostFormAsync(IEnumerable<KeyValuePair<string, string>> form)
    {
        return PostFormAsync(form, _client);
    }

    private static async Task<HttpResponseMessage> PostFormAsync(
        IEnumerable<KeyValuePair<string, string>> form,
        HttpClient client,
        string? basicCredentials = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/oauth/par") { Content = new FormUrlEncodedContent(form) };

        if (basicCredentials is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(basicCredentials)));
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<(string Token, string Cookie)> OpenConsentAsync(Dictionary<string, string?> reference, string sessionToken)
    {
        using var consent = await AuthorizationCodeFlow.GetAsync(_client, reference, sessionToken);

        Assert.Equal(HttpStatusCode.OK, consent.StatusCode);

        return await AuthorizationCodeFlow.ReadAntiforgeryAsync(consent);
    }

    private async Task<HttpResponseMessage> SubmitConsentAsync(
        Dictionary<string, string?> reference,
        string sessionToken,
        (string Token, string Cookie) antiforgery,
        string decision)
    {
        var form = reference
            .Select(parameter => new KeyValuePair<string, string>(parameter.Key, parameter.Value!))
            .Append(new("decision", decision))
            .Append(new("__RequestVerificationToken", antiforgery.Token));

        using var request = new HttpRequestMessage(HttpMethod.Post, "/oauth/authorize") { Content = new FormUrlEncodedContent(form) };
        request.Headers.Add("Cookie", $"{SessionCookie.Name}={sessionToken}; {antiforgery.Cookie}");

        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<HttpResponseMessage> SendAdminAsync(HttpMethod method, string path, string accessToken, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<HttpResponseMessage> ExchangeAsync(Guid clientId, string redirectUri, string code)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/oauth/token")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["code"] = code,
                ["redirect_uri"] = redirectUri,
                ["code_verifier"] = AuthorizationCodeFlow.CodeVerifier,
                ["client_id"] = clientId.ToString()
            })
        };

        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static DateTime TruncateToSeconds(DateTime value)
    {
        return value.AddTicks(-(value.Ticks % TimeSpan.TicksPerSecond));
    }

    private async Task<DateTime> GetInteractionStartedAtAsync(Guid clientId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
        var pushed = await context.PushedAuthorizationRequests.SingleAsync(request => request.ClientId == clientId, TestContext.Current.CancellationToken);

        return pushed.InteractionStartedAt!.Value;
    }

    private async Task ExpireAsync(Guid clientId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        await context.PushedAuthorizationRequests
            .Where(request => request.ClientId == clientId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(request => request.ExpiresAt, DateTime.UtcNow.AddSeconds(-1)), TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Creates a new Scope and an API (a Confidential Client with a Resource Identifier) that serves it.
    /// </summary>
    private async Task<(string Identifier, Guid Id)> CreateApiAsync(string scopeName)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        var served = Scope.Create(scopeName, "PAR test");
        context.Scopes.Add(served);

        var identifier = $"https://{Guid.NewGuid():N}.example.com/api";
        var api = Client.Create("PAR test API", ClientType.Confidential);
        api.SetResourceIdentifier(identifier, allowHttp: false);
        api.ServeScope(served);

        context.Clients.Add(api);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        return (identifier, api.Id);
    }

    private async Task<(Guid ClientId, string RedirectUri)> CreateConfidentialClientAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
        var secretHasher = scope.ServiceProvider.GetRequiredService<ISecretHasher>();

        var redirectUri = $"https://{Guid.NewGuid():N}.example.com/callback";

        var client = Client.Create("PAR Test Client", ClientType.Confidential);
        client.AddRedirectUri(redirectUri);
        client.AddSecret(secretHasher.Hash(Secret), DateTime.UtcNow, expiresAt: null);
        client.AllowScope(await context.Scopes.SingleAsync(allowed => allowed.Name == "openid", TestContext.Current.CancellationToken));

        context.Clients.Add(client);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        return (client.Id, redirectUri);
    }
}
