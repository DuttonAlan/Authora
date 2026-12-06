#!/usr/bin/env bash
# Tests the upgrade from the previous release and the restore of backups, as docs/how-to/upgrade-authora.md and
# docs/how-to/back-up-and-restore.md describe them:
#
#   1. Start the previous release from its published images and fill it with data (check.py seed).
#   2. Back up, migrate and start Authora built from this repository. Everything still works (check.py upgraded).
#   3. Back up, change something, then restore that backup (check.py restored).
#   4. Restore the backup of the previous release and migrate it (check.py restored).
#
# Needs bash, Git, Docker with Compose and OpenSSL. Used by .github/workflows/upgrade.yml; locally:
#
#   bash tests/upgrade/run.sh
#   PREVIOUS_VERSION=0.4.0 bash tests/upgrade/run.sh   # from another release
set -euo pipefail

# Git Bash on Windows would turn the OpenSSL subject "/CN=…" and paths in the containers into Windows paths.
export MSYS_NO_PATHCONV=1

cd "$(dirname "$0")"

# The newest release that does not contain this commit, so a release is tested against the one before it.
PREVIOUS_VERSION="${PREVIOUS_VERSION:-$(git tag --list 'v*.*.*' --no-contains HEAD --sort=-version:refname | sed -n '1s/^v//p')}"

if [ -z "$PREVIOUS_VERSION" ]; then
    echo "No previous release found. Fetch the Git tags or set PREVIOUS_VERSION." >&2
    exit 1
fi

REGISTRY="${REGISTRY:-ghcr.io/duttonalan}"

compose() {
    docker compose --file docker-compose.yml --profile tools "$@"
}

cleanup() {
    status=$?
    if [ "$status" -ne 0 ]; then
        echo "==> Failed. Last log lines of Authora:" >&2
        compose logs --no-color --tail 80 authora >&2 || true
    fi
    compose down --volumes --remove-orphans > /dev/null 2>&1 || true
}

# SQL from standard input.
sql() {
    compose exec -T db psql --quiet --set ON_ERROR_STOP=1 --username "$1" --dbname "$2"
}

use_previous_release() {
    export AUTHORA_IMAGE="$REGISTRY/authora:$PREVIOUS_VERSION" MIGRATOR_IMAGE="$REGISTRY/authora-migrator:$PREVIOUS_VERSION"
}

use_this_version() {
    export AUTHORA_IMAGE=authora:upgrade MIGRATOR_IMAGE=authora-migrator:upgrade
}

migrate() {
    compose run --rm --no-deps -T migrate < /dev/null
}

start() {
    compose up --detach --no-deps authora
}

check() {
    compose exec -T runner python /check.py "$1" < /dev/null
}

backup() {
    compose exec -T db pg_dump --format=custom --username authora_migrator --file="/tmp/$1.dump" authora < /dev/null
}

# The steps of docs/how-to/back-up-and-restore.md.
restore() {
    compose stop authora
    echo 'DROP DATABASE authora WITH (FORCE);' | sql postgres postgres
    echo 'CREATE DATABASE authora OWNER authora_migrator;' | sql postgres postgres
    compose exec -T db pg_restore --exit-on-error --username postgres --dbname=authora "/tmp/$1.dump" < /dev/null
    migrate
    echo 'TRUNCATE auth.access_tokens, auth.refresh_tokens, auth.grants, auth.authorization_codes, auth.sessions, auth.email_tokens;' \
        | sql authora_migrator authora
    start
}

echo "==> Preparing keys and passwords"
compose down --volumes --remove-orphans
rm -rf .work
mkdir -p .work/secrets

openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:2048 -out .work/secrets/signing-key.pem 2> /dev/null
openssl req -x509 -newkey rsa:2048 -nodes -days 2 -subj "/CN=authora" -addext "subjectAltName=DNS:authora" \
    -keyout .work/secrets/tls.key -out .work/secrets/tls.crt 2> /dev/null
# Authora runs as a non-root user in its container.
chmod 644 .work/secrets/*

# Only for this run: the stack is removed afterwards.
ADMIN_PASSWORD="admin-$(openssl rand -hex 16)"
export ADMIN_PASSWORD

trap cleanup EXIT

echo "==> Building Authora from this repository"
docker build --quiet --target runtime --tag authora:upgrade ../..
docker build --quiet --target migrator --tag authora-migrator:upgrade ../..

echo "==> Starting Authora $PREVIOUS_VERSION"
use_previous_release
compose up --detach --quiet-pull --wait db runner
compose exec -T runner pip install --quiet httpx==0.28.1 < /dev/null
sql postgres postgres <<'SQL'
CREATE ROLE authora_migrator LOGIN PASSWORD 'upgrade';
CREATE ROLE authora_app LOGIN PASSWORD 'upgrade';
CREATE DATABASE authora OWNER authora_migrator;
SQL
migrate
sql authora_migrator authora < grants.sql
start
check seed

echo "==> Upgrading from $PREVIOUS_VERSION to this version"
compose stop authora
backup previous
use_this_version
migrate
start
check upgraded

echo "==> Restoring a backup of this version"
backup current
check change
restore current
check restored

echo "==> Restoring the backup of $PREVIOUS_VERSION"
check change
restore previous
check restored

echo "==> The upgrade from $PREVIOUS_VERSION and both restores work."
