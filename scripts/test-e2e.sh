#!/usr/bin/env bash
# Drives the deployed stack through a browser: Caddy, Clerk sign-in, the built
# frontend and a real Postgres seeded with fixtures. Everything below the
# browser is the artifact that ships, which is the whole reason this exists.
#
# The journeys sign in as the e2e test User on Clerk's development instance,
# so this needs the CLERK_* and E2E_CLERK_USER_ID values: from the environment
# in CI, from .env locally.
#
# Called with E2E_BASE_URL already set — which is how test-stack.sh calls it, and
# how CI reaches it — this drives the stack that is already up, so the compose
# stack is built and booted exactly once per run. Called with nothing set, it
# brings up a stack of its own, so the journeys can be run on their own.
set -euo pipefail

# shellcheck source=lib/credentials.sh
source "$(dirname "$0")/lib/credentials.sh"

cd "$(dirname "$0")/.."

require_clerk_test_env .env

run_specs() {
  cd web
  [[ -d node_modules ]] || npm ci
  E2E_BASE_URL="$1" npx playwright test "${@:2}"
}

if [[ -n "${E2E_BASE_URL:-}" ]]; then
  echo "==> Running the end-to-end journeys against ${E2E_BASE_URL}"
  run_specs "$E2E_BASE_URL" "$@"
  echo
  echo "End-to-end journeys passed."
  exit 0
fi

PROJECT="ambrosia-e2e"
# The edge network is shared with every stack on this machine, a running dev
# stack included. Under the default "local" aliases Caddy would reach whichever
# stack answered first, and test a build other than this one. Exported, because
# the shell's environment beats the env file in compose.
export EDGE_ALIAS_PREFIX="$PROJECT"
PORT="${E2E_PORT:-18081}"

compose() {
  docker compose -p "$PROJECT" --env-file "$ENV_FILE" "$@"
}

fail() {
  echo "FAIL: $*" >&2
  compose ps || true
  compose logs --tail 50 || true
  exit 1
}

ENV_FILE="$(mktemp)"
cat > "$ENV_FILE" <<ENV
POSTGRES_PASSWORD=$(random_password)
CLERK_PUBLISHABLE_KEY=${CLERK_PUBLISHABLE_KEY}
CLERK_FRONTEND_API_URL=${CLERK_FRONTEND_API_URL}
# Never MusicBrainz: a suite that depends on a service failing one call in four
# is a suite that fails at random. ADR-0009.
AMBROSIA_CATALOG_SOURCE=fixture
AMBROSIA_SITE_ADDRESS=
CADDY_HTTP_PORT=${PORT}
CADDY_HTTPS_PORT=18444
ENV

cleanup() {
  compose down -v --remove-orphans >/dev/null 2>&1 || true
  rm -f "$ENV_FILE"
}
trap cleanup EXIT

ensure_edge_network

echo "==> Building and starting the stack"
compose up -d --build --wait --wait-timeout 300 || fail "stack did not come up healthy"

# The specs are written against these rows rather than an empty database, in
# the library of the User they sign in as.
echo "==> Seeding fixtures"
compose run --rm migrator --seed-fixtures "$E2E_CLERK_USER_ID" >/dev/null || fail "seeding fixtures failed"

echo "==> Running the end-to-end journeys"
run_specs "http://localhost:${PORT}" "$@"

echo
echo "End-to-end journeys passed."
