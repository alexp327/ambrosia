#!/usr/bin/env bash
# Asserts externally observable behaviour of the deployed stack: every service
# reports healthy, Caddy is the only way in, data survives a restart, and a
# failing migration stops the API from ever starting.
set -euo pipefail

# shellcheck source=lib/credentials.sh
source "$(dirname "$0")/lib/credentials.sh"

cd "$(dirname "$0")/.."

PROJECT="ambrosia-stacktest"
# The edge network is shared with every stack on this machine, a running dev
# stack included. Under the default "local" aliases Caddy would reach whichever
# stack answered first, and test a build other than this one. Exported, because
# the shell's environment beats the env file in compose.
export EDGE_ALIAS_PREFIX="$PROJECT"
PORT="${STACK_TEST_PORT:-18080}"
BASE="http://localhost:${PORT}"
USER_NAME="ambrosia"
PASSWORD="$(random_password)"

compose() {
  docker compose -p "$PROJECT" --env-file "$ENV_FILE" "$@"
}

fail() {
  echo "FAIL: $*" >&2
  compose ps || true
  compose logs --tail 50 || true
  exit 1
}

pass() {
  echo "  ok: $*"
}

ENV_FILE="$(mktemp)"
HASH="$(hash_password "$PASSWORD")"
cat > "$ENV_FILE" <<ENV
POSTGRES_PASSWORD=$(random_password)
AMBROSIA_USER_ID=11111111-2222-3333-4444-555555555555
# The browser journeys below are written against these rows rather than an
# empty database.
AMBROSIA_SEED_FIXTURES=true
# Never MusicBrainz: a suite that depends on a service failing one call in four
# is a suite that fails at random. ADR-0009.
AMBROSIA_CATALOG_SOURCE=fixture
AMBROSIA_BASIC_AUTH_USER=${USER_NAME}
AMBROSIA_BASIC_AUTH_HASH=${HASH}
AMBROSIA_SITE_ADDRESS=
CADDY_HTTP_PORT=${PORT}
CADDY_HTTPS_PORT=18443
ENV

cleanup() {
  compose down -v --remove-orphans >/dev/null 2>&1 || true
  rm -f "$ENV_FILE"
}
trap cleanup EXIT

ensure_edge_network

echo "==> Building and starting the stack"
compose up -d --build --wait --wait-timeout 300 || fail "stack did not come up healthy"

echo "==> Every service reports healthy"
for service in db api web caddy; do
  id="$(compose ps -q "$service")"
  [[ -n "$id" ]] || fail "$service is not running"
  status="$(docker inspect -f '{{.State.Health.Status}}' "$id")"
  [[ "$status" == "healthy" ]] || fail "$service reports $status"
  pass "$service healthy"
done

echo "==> The migrator ran once and exited zero"
migrator="$(compose ps -aq migrator)"
[[ "$(docker inspect -f '{{.State.Status}}' "$migrator")" == "exited" ]] || fail "migrator is still running"
[[ "$(docker inspect -f '{{.State.ExitCode}}' "$migrator")" == "0" ]] || fail "migrator exited non-zero"
pass "migrator completed"

echo "==> Caddy is the only service publishing ports"
for service in db api web; do
  published="$(docker inspect -f '{{range $port, $bindings := .NetworkSettings.Ports}}{{if $bindings}}{{$port}} {{end}}{{end}}' "$(compose ps -q "$service")")"
  [[ -z "${published// /}" ]] || fail "$service publishes $published to the host"
  pass "$service publishes nothing"
done

# And nothing is actually listening on the ports they would have used.
for port in 5432 8080; do
  ! (exec 3<>"/dev/tcp/127.0.0.1/$port") 2>/dev/null || fail "something answers on host port $port"
  pass "host port $port refuses connections"
done

echo "==> Basic auth"
code="$(curl -s -o /dev/null -w '%{http_code}' "$BASE/")"
[[ "$code" == "401" ]] || fail "unauthenticated request returned $code, expected 401"
pass "unauthenticated request returns 401"

code="$(curl -s -o /dev/null -w '%{http_code}' -u "wrong:credentials" "$BASE/")"
[[ "$code" == "401" ]] || fail "wrong credentials returned $code, expected 401"
pass "wrong credentials return 401"

body="$(curl -sf -u "${USER_NAME}:${PASSWORD}" "$BASE/")" || fail "authenticated request to the SPA failed"
grep -q "<title>Ambrosia</title>" <<<"$body" || fail "the SPA was not served"
pass "authenticated request reaches the SPA"

code="$(curl -s -o /dev/null -w '%{http_code}' -u "${USER_NAME}:${PASSWORD}" "$BASE/api/health")"
[[ "$code" == "200" ]] || fail "API health through Caddy returned $code"
pass "API routes reach the API"

echo "==> Postgres data survives a restart"
compose exec -T db psql -U ambrosia -d ambrosia -c \
  "INSERT INTO projects (id, musicbrainz_id, artist, title, primary_type, secondary_types, first_release_date, genres) \
   VALUES ('aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee', 'bbbbbbbb-cccc-dddd-eeee-ffffffffffff', 'Survivor', 'Survives A Restart', 'Album', '{}', '2026', '{}');" >/dev/null \
  || fail "could not write a row"
compose stop >/dev/null
compose up -d --wait --wait-timeout 300 >/dev/null || fail "stack did not come back up"
rows="$(compose exec -T db psql -U ambrosia -d ambrosia -tAc \
  "SELECT count(*) FROM projects WHERE musicbrainz_id = 'bbbbbbbb-cccc-dddd-eeee-ffffffffffff';")"
[[ "${rows//[$'\r\n ']/}" == "1" ]] || fail "the row did not survive a restart"
pass "data persists on the named volume"

# After the restart above, and before the failing migration below: the journeys
# revise the seeded rows, and re-running the migrator over a fixture Review the
# reviewer replaced is a conflict this stack cannot restart through. Running
# here rather than in a job of their own is what keeps the stack booting once.
echo "==> End-to-end journeys through the browser"
E2E_BASE_URL="$BASE" E2E_USER="$USER_NAME" E2E_PASSWORD="$PASSWORD" \
  ./scripts/test-e2e.sh || fail "the end-to-end journeys did not pass"

echo "==> A failing migration stops the API from starting"
compose down >/dev/null
compose up -d db --wait --wait-timeout 120 >/dev/null
# Forgetting the migration while its table still exists makes the migration fail
# when it is applied again, the same way a bad migration would.
compose exec -T db psql -U ambrosia -d ambrosia -c \
  "DELETE FROM \"__EFMigrationsHistory\";" >/dev/null
set +e
compose up -d migrator api --wait --wait-timeout 120 >/dev/null 2>&1
set -e
migrator="$(compose ps -aq migrator)"
[[ "$(docker inspect -f '{{.State.ExitCode}}' "$migrator")" != "0" ]] || fail "migrator succeeded against a broken schema"
pass "migrator exits non-zero"
api="$(compose ps -aq api)"
if [[ -n "$api" ]]; then
  [[ "$(docker inspect -f '{{.State.Status}}' "$api")" != "running" ]] || fail "the API started despite a failed migration"
fi
pass "the API never starts"

echo
echo "Stack test passed."
