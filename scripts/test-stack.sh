#!/usr/bin/env bash
# Asserts externally observable behaviour of the deployed stack: every service
# reports healthy, Caddy is the only way in, the API refuses anyone without a
# token, data survives a restart, a failing migration stops the API from ever
# starting, a request's trace reaches a backend through the real Collector, and
# Caddy's metrics reach one too while its admin API stays closed to other
# containers.
#
# Signs in against Clerk's development instance, so it needs the CLERK_* and
# E2E_CLERK_USER_ID values: from the environment in CI, from .env locally.
set -euo pipefail

# shellcheck source=lib/credentials.sh
source "$(dirname "$0")/lib/credentials.sh"

cd "$(dirname "$0")/.."

require_clerk_test_env .env

PROJECT="ambrosia-stacktest"
# The edge network is shared with every stack on this machine, a running dev
# stack included. Under the default "local" aliases Caddy would reach whichever
# stack answered first, and test a build other than this one. Exported, because
# the shell's environment beats the env file in compose.
export EDGE_ALIAS_PREFIX="$PROJECT"
PORT="${STACK_TEST_PORT:-18080}"
BASE="http://localhost:${PORT}"

# With the observability profile, so the Collector config production runs is
# the one under test, exporting to a local otel-lgtm. ADR-0016.
compose() {
  docker compose -p "$PROJECT" --env-file "$ENV_FILE" --profile observability "$@"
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
cat > "$ENV_FILE" <<ENV
POSTGRES_PASSWORD=$(random_password)
CLERK_PUBLISHABLE_KEY=${CLERK_PUBLISHABLE_KEY}
CLERK_FRONTEND_API_URL=${CLERK_FRONTEND_API_URL}
# Never MusicBrainz: a suite that depends on a service failing one call in four
# is a suite that fails at random. ADR-0009.
AMBROSIA_CATALOG_SOURCE=fixture
AMBROSIA_SITE_ADDRESS=
CADDY_HTTP_PORT=${PORT}
CADDY_HTTPS_PORT=18443
# By edge alias: the bare service name also answers on the shared edge network,
# from whichever stack's Collector got there first.
OTEL_EXPORTER_OTLP_ENDPOINT=http://${PROJECT}-collector:4317
GRAFANA_PORT=13000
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
for service in db api web caddy collector; do
  id="$(compose ps -q "$service")"
  [[ -n "$id" ]] || fail "$service is not running"
  status="$(docker inspect -f '{{.State.Health.Status}}' "$id")"
  [[ "$status" == "healthy" ]] || fail "$service reports $status"
  pass "$service healthy"
done

echo "==> A request's trace reaches Tempo through the Collector"
# The trace id is ours, sent the way any caller's would be, so the trace can be
# asked for by id. Health is never traced, so this is a refused API request.
trace_id="$(openssl rand -hex 16)"
curl -s -o /dev/null -H "traceparent: 00-${trace_id}-$(openssl rand -hex 8)-01" \
  "$BASE/api/reviews?page=1&size=10"
found=""
# The API batches spans for a few seconds, then the Collector does.
for _ in $(seq 1 60); do
  if compose exec -T otel-lgtm curl -fsS -o /dev/null "http://localhost:3200/api/traces/${trace_id}" 2>/dev/null; then
    found=1
    break
  fi
  sleep 2
done
[[ -n "$found" ]] || fail "trace ${trace_id} never reached Tempo"
pass "trace ${trace_id} found in Tempo"

echo "==> Host and per-container metrics reach Prometheus through the Collector"
# Each query names the labels a dashboard or alert filters on, so a metric
# that arrives unlabelled fails here rather than as an empty panel. Container
# names pin it to this stack: the Collector sees every container on the host.
for query in \
  'system_memory_utilization_ratio{state="used"}' \
  'system_filesystem_utilization_ratio' \
  "container_memory_usage_total_bytes{container_name=\"${PROJECT}-db-1\",service_name=\"postgres\",deployment_environment_name=\"local\"}" \
  "container_cpu_utilization_ratio{container_name=\"${PROJECT}-web-1\",service_name=\"ambrosia-web\",deployment_environment_name=\"local\"}"; do
  found=""
  # Collected once a minute, then batched on their way out.
  for _ in $(seq 1 60); do
    if compose exec -T otel-lgtm curl -fsS -G "http://localhost:9090/api/v1/query" \
      --data-urlencode "query=${query}" 2>/dev/null | grep -q '"value"'; then
      found=1
      break
    fi
    sleep 2
  done
  [[ -n "$found" ]] || fail "no series for ${query} in Prometheus"
  pass "${query} found in Prometheus"
done

echo "==> Caddy's metrics are on a listener of their own, and its admin API is not"
# Asked from another container, by Caddy's edge alias: the bare name answers on
# the shared edge network for every stack's Caddy.
caddy_host="${PROJECT}-caddy"
metrics="$(compose exec -T web wget -q -T 5 -O- "http://${caddy_host}:2020/metrics" 2>/dev/null)" \
  || fail "Caddy's metrics did not answer on :2020 from another container"
grep -q '^caddy_http_' <<<"$metrics" || fail "Caddy's :2020 listener did not serve its HTTP metrics"
pass "Caddy's metrics answer on :2020 from another container"

admin_error="$(compose exec -T web wget -q -T 5 -O- "http://${caddy_host}:2019/config/" 2>&1)" \
  && fail "Caddy's admin API answered another container"
grep -qi "refused" <<<"$admin_error" || fail "Caddy's admin API did not refuse the connection: $admin_error"
pass "Caddy's admin API refuses connections from another container"

# What a production deploy runs after every start: it goes through the admin
# API from inside the container, so it must survive the lock-down.
compose exec -T caddy caddy reload --config /etc/caddy/Caddyfile --adapter caddyfile >/dev/null 2>&1 \
  || fail "caddy reload failed inside its own container"
pass "caddy reload still works from inside its container"

echo "==> Caddy's metrics reach Prometheus through the Collector"
found=""
# The Collector scrapes every 15s, then batches, then Prometheus ingests.
for _ in $(seq 1 60); do
  series="$(compose exec -T otel-lgtm curl -fsS -G "http://localhost:9090/api/v1/query" \
    --data-urlencode 'query=count({__name__=~"caddy_http_requests_total", job="caddy"})' 2>/dev/null || true)"
  if grep -q '"value"' <<<"$series"; then
    found=1
    break
  fi
  sleep 2
done
[[ -n "$found" ]] || fail "no Caddy metrics labelled service.name=caddy reached Prometheus"
pass "Caddy metrics found in Prometheus under job=caddy"

echo "==> The migrator ran once and exited zero"
migrator="$(compose ps -aq migrator)"
[[ "$(docker inspect -f '{{.State.Status}}' "$migrator")" == "exited" ]] || fail "migrator is still running"
[[ "$(docker inspect -f '{{.State.ExitCode}}' "$migrator")" == "0" ]] || fail "migrator exited non-zero"
pass "migrator completed"

# The browser journeys below are written against these rows rather than an
# empty database, seeded into the User they sign in as. A deploy never seeds;
# this is the same one-off command a new environment is seeded with by hand.
echo "==> Fixtures seed on request"
compose run --rm migrator --seed-fixtures "$E2E_CLERK_USER_ID" >/dev/null || fail "seeding fixtures failed"
pass "fixtures seeded"

# The local Grafana publishes too, but on 127.0.0.1 only and never on the VM.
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

echo "==> The API refuses anyone without a token"
code="$(curl -s -o /dev/null -w '%{http_code}' "$BASE/api/reviews?page=1&size=10")"
[[ "$code" == "401" ]] || fail "an /api/* request without a token returned $code, expected 401"
pass "an /api/* request without a token returns 401"

code="$(curl -s -o /dev/null -w '%{http_code}' -H "Authorization: Bearer not-a-token" "$BASE/api/reviews?page=1&size=10")"
[[ "$code" == "401" ]] || fail "an /api/* request with a bad token returned $code, expected 401"
pass "an /api/* request with a bad token returns 401"

code="$(curl -s -o /dev/null -w '%{http_code}' "$BASE/api/health")"
[[ "$code" == "200" ]] || fail "API health through Caddy returned $code"
pass "health is reachable without one"

body="$(curl -sf "$BASE/")" || fail "the SPA was not served"
grep -q "<title>Ambrosia</title>" <<<"$body" || fail "the SPA was not served"
pass "the SPA is served, to show sign-in"

# The key is the container's, not the build's: one image, any Clerk instance.
config="$(curl -sf "$BASE/config.js")" || fail "the SPA's runtime config was not served"
grep -qF "\"${CLERK_PUBLISHABLE_KEY}\"" <<<"$config" || fail "config.js does not carry the configured publishable key"
pass "the publishable key is read at runtime"

# Running here rather than in a job of their own is what keeps the stack
# booting once.
echo "==> End-to-end journeys through the browser"
E2E_BASE_URL="$BASE" ./scripts/test-e2e.sh || fail "the end-to-end journeys did not pass"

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
