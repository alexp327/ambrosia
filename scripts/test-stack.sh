#!/usr/bin/env bash
# Asserts externally observable behaviour of the deployed stack: every service
# reports healthy, Caddy is the only way in, the API refuses anyone without a
# token, data survives a restart, a failing migration stops the API from ever
# starting, the API's traces, metrics and logs and the containers' logs reach a
# backend through the real Collector, and Caddy's metrics reach one too while
# its admin API stays closed to other containers, and the local Grafana loads
# the committed dashboards.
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
# Seconds rather than the SDK's minute, so the metrics check below isn't the
# slowest thing in the script.
OTEL_METRIC_EXPORT_INTERVAL=5000
GRAFANA_PORT=13000
OTEL_LGTM_LOGS=true
ENV

cleanup() {
  compose down -v --remove-orphans >/dev/null 2>&1 || true
  rm -f "$ENV_FILE"
}
trap cleanup EXIT

ensure_edge_network

# The VM's Collector tails staging's containers as well as production's, and
# scrapes the one Caddy that serves both hostnames, which a single local stack
# cannot show. So the committed config runs here, as production's, against
# Docker log lines written the way json-file writes them, with the compose
# labels the logging options ask for, and against a stand-in Caddy serving
# per-host metrics for both hostnames. Its output goes to files.
echo "==> The Collector labels tailed lines by compose project and service"
LOG_FIXTURE="$(mktemp -d)"
FIXTURE_NETWORK="${PROJECT}-fixture"
fixture_cleanup() {
  docker rm -f "${PROJECT}-fixture-caddy" >/dev/null 2>&1 || true
  docker network rm "$FIXTURE_NETWORK" >/dev/null 2>&1 || true
  rm -rf "$LOG_FIXTURE"
}
trap 'cleanup; fixture_cleanup' EXIT
docker_log_line() { # project service message
  local attrs=""
  [[ -n "$1" ]] && attrs=",\"attrs\":{\"com.docker.compose.project\":\"$1\",\"com.docker.compose.service\":\"$2\"}"
  printf '{"log":"%s\\n","stream":"stdout"%s,"time":"2026-10-27T10:00:00.000000000Z"}\n' "$3" "$attrs"
}
for fixture in "ambrosia-staging db staging-postgres" "ambrosia-production web production-web" \
               "ambrosia-production caddy production-caddy" "ambrosia-production migrator production-migrator" \
               "ambrosia-stacktest db local-postgres" " api unlabelled-api" "ambrosia-production api production-api"; do
  read -r project service message <<<"${fixture/# /- }"
  [[ "$project" == "-" ]] && project=""
  container="$(openssl rand -hex 32)"
  mkdir -p "$LOG_FIXTURE/containers/$container"
  docker_log_line "$project" "$service" "$message" > "$LOG_FIXTURE/containers/$container/$container-json.log"
done
mkdir -p "$LOG_FIXTURE/out"
collector_image="$(sed -n 's/^ *image: \(otel\/opentelemetry-collector-contrib:.*\)$/\1/p' docker-compose.yml)"
caddy_image="$(sed -n 's/^ *image: \(caddy:.*\)$/\1/p' docker-compose.yml)"
# Caddy's own format, with per_host's host label: production's hostname,
# staging's, and the catch-all for anything else.
docker network create "$FIXTURE_NETWORK" >/dev/null
docker run -d --name "${PROJECT}-fixture-caddy" --network "$FIXTURE_NETWORK" --network-alias fixture-caddy \
  "$caddy_image" caddy respond --listen :2020 --header 'Content-Type: text/plain; version=0.0.4' --body '# HELP caddy_http_requests_total Counter of HTTP(S) requests made.
# TYPE caddy_http_requests_total counter
caddy_http_requests_total{handler="reverse_proxy",host="ambrosia.test",server="srv0"} 5
caddy_http_requests_total{handler="reverse_proxy",host="dev.ambrosia.test",server="srv0"} 3
caddy_http_requests_total{handler="reverse_proxy",host="_other",server="srv0"} 1
' >/dev/null
# As this user rather than the VM's root, so the fixture can be deleted after;
# the read offsets move into the fixture for the same reason. OTLP stands in
# for docker_stats, which refuses to start without the Docker socket this user
# cannot read, and for host_metrics, whose filesystem walk on Docker Desktop
# outgrows the memory limiter, which then refuses the Caddy series under test.
# host_metrics still needs the host root mounted to pass validation.
tailer="$(docker run -d --user "$(id -u):$(id -g)" --network "$FIXTURE_NETWORK" \
  -e COLLECTOR_EXPORT_ENDPOINT=http://127.0.0.1:4318 -e COLLECTOR_EXPORT_AUTHORIZATION= \
  -e EDGE_ALIAS_PREFIX=fixture -e AMBROSIA_ENVIRONMENT=production -e AMBROSIA_STAGING_SITE_ADDRESS=dev.ambrosia.test \
  -v "$PWD/infra/collector/config.yaml:/etc/otelcol-contrib/config.yaml:ro" \
  -v /:/hostfs:ro \
  -v "$LOG_FIXTURE/containers:/var/lib/docker/containers:ro" \
  -v "$LOG_FIXTURE/out:/out" \
  "$collector_image" --config=/etc/otelcol-contrib/config.yaml \
  --config='yaml:extensions::file_storage::directory: /out' \
  --config='yaml:exporters::file/fixture::path: /out/logs.json' \
  --config='yaml:service::pipelines::metrics/containers::receivers: [otlp]' \
  --config='yaml:service::pipelines::metrics/host::receivers: [otlp]' \
  --config='yaml:service::pipelines::logs/containers::exporters: [file/fixture]' \
  --config='yaml:exporters::file/caddy::path: /out/caddy.json' \
  --config='yaml:service::pipelines::metrics/caddy::exporters: [file/caddy]')"
tailed() { # message -> "service.name environment", empty if never exported
  jq -r --arg m "$1" '.resourceLogs[]
    | ([.resource.attributes[] | {(.key): .value.stringValue}] | add) as $r
    | select(any(.scopeLogs[].logRecords[]; .body.stringValue | startswith($m)))
    | "\($r["service.name"]) \($r["deployment.environment.name"])"' \
    "$LOG_FIXTURE/out/logs.json" 2>/dev/null | head -n 1 || true
}
scraped() { # "host environment" per Caddy request series exported
  jq -r '.resourceMetrics[].scopeMetrics[].metrics[] | select(.name == "caddy_http_requests_total")
    | .sum.dataPoints[] | [.attributes[] | {(.key): .value.stringValue}] | add
    | "\(.host) \(.["deployment.environment.name"])"' "$LOG_FIXTURE/out/caddy.json" 2>/dev/null | sort -u || true
}
# Caddy is scraped every 15s.
for _ in $(seq 1 40); do
  [[ -n "$(tailed production-migrator)" && "$(scraped | wc -l)" -ge 3 ]] && break
  sleep 1
done
docker logs "$tailer" > "$LOG_FIXTURE/tailer.log" 2>&1 || true
docker rm -f "$tailer" >/dev/null
for expected in "staging-postgres postgres staging" "production-web ambrosia-web production" \
                "production-caddy caddy production" "production-migrator migrator production" \
                "local-postgres postgres local"; do
  read -r message service environment <<<"$expected"
  got="$(tailed "$message")"
  [[ "$got" == "$service $environment" ]] \
    || { cat "$LOG_FIXTURE/tailer.log" >&2; fail "'$message' was tailed as '${got:-nothing}', expected '$service $environment'"; }
  pass "$message tailed as $service in $environment"
done
for message in unlabelled-api production-api; do
  [[ -z "$(tailed "$message")" ]] || fail "the API's log line '$message' was tailed; it reaches Loki over OTLP"
  pass "$message not tailed"
done

echo "==> The Collector labels Caddy's series by the host they served"
got="$(scraped)"
for expected in "ambrosia.test production" "dev.ambrosia.test staging" "_other production"; do
  grep -qxF "$expected" <<<"$got" \
    || { cat "$LOG_FIXTURE/tailer.log" >&2; fail "no Caddy series '$expected' (got: ${got//$'\n'/, })"; }
  pass "${expected% *} is ${expected#* }"
done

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

echo "==> The local Grafana loads the committed dashboards"
# Through Grafana's own API, so a dashboard Grafana rejects fails here rather
# than as a missing one in the UI. What came back is linted again: Grafana
# would load a fixed datasource uid that only exists locally.
grafana() {
  compose exec -T otel-lgtm curl -fsS -u admin:admin "http://localhost:3000$1"
}
for uid in ambrosia-api ambrosia-host ambrosia-edge; do
  loaded=""
  for _ in $(seq 1 30); do
    loaded="$(grafana "/api/dashboards/uid/${uid}" 2>/dev/null)" && break
    sleep 1
  done
  [[ -n "$loaded" ]] || fail "Grafana did not load dashboard ${uid}"
  [[ "$(jq -r '.meta.folderTitle' <<<"$loaded")" == "Ambrosia" ]] || fail "dashboard ${uid} is not in the Ambrosia folder"
  dashboard_dir="$(mktemp -d)"
  jq '.dashboard | del(.id)' <<<"$loaded" > "$dashboard_dir/${uid}.json"
  ./scripts/check-dashboards.sh "$dashboard_dir" >/dev/null || { rm -rf "$dashboard_dir"; fail "dashboard ${uid} as Grafana loaded it does not lint"; }
  rm -rf "$dashboard_dir"
  pass "dashboard ${uid} loaded, datasources by variable only"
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

echo "==> The API's metrics reach Prometheus through the Collector"
found=""
for _ in $(seq 1 60); do
  if compose exec -T otel-lgtm curl -fsS -G "http://localhost:9090/api/v1/query" \
      --data-urlencode 'query=http_server_request_duration_seconds_count{job="ambrosia-api"}' 2>/dev/null \
      | grep -q '"__name__"'; then
    found=1
    break
  fi
  sleep 2
done
[[ -n "$found" ]] || fail "the API's HTTP server metrics never reached Prometheus"
pass "HTTP server metrics found in Prometheus"

echo "==> The API's logs reach Loki through the Collector"
found=""
for _ in $(seq 1 60); do
  if compose exec -T otel-lgtm curl -fsS -G "http://localhost:3100/loki/api/v1/query_range" \
      --data-urlencode 'query={service_name="ambrosia-api"}' --data-urlencode 'limit=1' 2>/dev/null \
      | grep -q '"values"'; then
    found=1
    break
  fi
  sleep 2
done
if [[ -z "$found" ]]; then
  # Says which hop lost them: the Collector's own counters show whether the
  # API's records arrived and left, and Loki's labels show what did land.
  echo "Collector log-record counters:" >&2
  compose exec -T collector /probe/busybox wget -qO- http://localhost:8888/metrics 2>/dev/null \
    | grep -E '^otelcol_(receiver_(accepted|refused)|exporter_(sent|send_failed)|processor_[a-z_]*refused)_log_records' >&2 || true
  echo "otel-lgtm's own Collector, and what Loki discarded and why:" >&2
  compose exec -T otel-lgtm sh -c 'curl -fsS localhost:8888/metrics; curl -fsS localhost:3100/metrics' 2>/dev/null \
    | grep -E '^otelcol_(receiver_(accepted|refused)|exporter_(sent|send_failed))_log_records|^otelcol_exporter_queue_size.*logs|^loki_discarded_(samples|bytes)_total' >&2 || true
  echo "otel-lgtm's warnings and errors, first ones first:" >&2
  compose logs --no-log-prefix otel-lgtm 2>/dev/null \
    | grep -iE 'level=(warn|error)|\t(warn|error)\t|shutting|stopping|signal|read.?only|disk usage' 2>/dev/null \
    | grep -vE 'err="Ingester is shutting down"|Exporting failed. Will retry' 2>/dev/null | head -40 | cut -c1-600 >&2 || true
  echo "Loki service_name values:" >&2
  compose exec -T otel-lgtm curl -fsS "http://localhost:3100/loki/api/v1/label/service_name/values" >&2 || true
  echo >&2
  fail "the API's logs never reached Loki"
fi
pass "API logs found in Loki"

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
    --data-urlencode 'query=count(caddy_http_requests_total{job="caddy", deployment_environment_name="local"})' 2>/dev/null || true)"
  if grep -q '"value"' <<<"$series"; then
    found=1
    break
  fi
  sleep 2
done
[[ -n "$found" ]] || fail "no Caddy metrics labelled service.name=caddy and environment local reached Prometheus"
pass "Caddy metrics found in Prometheus under job=caddy, environment local"

echo "==> Container logs reach Loki through the Collector's file tailer"
# Lines the tailer sent carry the log file's name; the API's own logs arrive
# over OTLP without one, so any tailed API line would be a duplicate.
tailed_services() {
  compose exec -T otel-lgtm curl -fsS -G "http://localhost:3100/loki/api/v1/query" \
    --data-urlencode "query=sum by (service_name) (count_over_time({deployment_environment_name=\"local\"} | log_file_name != \"\" [1h]))" \
    2>/dev/null | jq -r '.data.result[].metric.service_name' 2>/dev/null | sort -u || true
}
services=""
for _ in $(seq 1 60); do
  services="$(tailed_services)"
  grep -qx ambrosia-web <<<"$services" && grep -qx postgres <<<"$services" && break
  sleep 2
done
for service in ambrosia-web postgres; do
  grep -qx "$service" <<<"$services" || fail "no tailed $service lines in Loki (found: ${services//$'\n'/ })"
  pass "tailed $service lines in Loki"
done
unexpected="$(grep -vxE 'caddy|ambrosia-web|postgres|migrator' <<<"$services" || true)"
[[ -z "$unexpected" ]] || fail "the file tailer sent lines for ${unexpected//$'\n'/ }"
pass "no API lines from the file tailer"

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
