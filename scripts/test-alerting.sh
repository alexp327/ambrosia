#!/usr/bin/env bash
# Asserts the committed alerting works before anyone applies it to Grafana
# Cloud: infra/grafana/apply-alerting.sh loads the rules, contact point and
# policy into a throwaway Grafana through the same HTTP API Cloud serves, every
# rule's query finds the series it is about, staging never counts towards a
# rule, and the rules evaluate without error and fire on production data.
#
# Production telemetry can't be produced locally, so the API's request metrics
# and Synthetic Monitoring's probe results are written straight into the local
# Prometheus over OTLP, labelled the way production's are. The host metrics the
# disk and memory rules read come from the real Collector config. ADR-0016.
#
# The local Grafana has no SMTP, so a rule that fires here sends no email; the
# script checks that before applying anything.
set -euo pipefail

# shellcheck source=lib/credentials.sh
source "$(dirname "$0")/lib/credentials.sh"

cd "$(dirname "$0")/.."

PROJECT="ambrosia-alerttest"
# Off the shared edge network's default aliases, so this stack's Collector is
# never mistaken for a dev stack's.
export EDGE_ALIAS_PREFIX="$PROJECT"
GRAFANA_PORT="${ALERT_TEST_GRAFANA_PORT:-13001}"
GRAFANA="http://localhost:${GRAFANA_PORT}"
RULES="infra/grafana/alerting/rules.yaml"

compose() {
  docker compose -p "$PROJECT" --env-file "$ENV_FILE" --profile observability "$@"
}

fail() {
  echo "FAIL: $*" >&2
  compose ps || true
  compose logs --tail 30 otel-lgtm collector || true
  exit 1
}

pass() {
  echo "  ok: $*"
}

# Only the Collector and otel-lgtm start. The rest of the file still has to
# interpolate, so its required variables get values nothing reads.
ENV_FILE="$(mktemp)"
cat > "$ENV_FILE" <<ENV
POSTGRES_PASSWORD=unused
CLERK_PUBLISHABLE_KEY=unused
CLERK_FRONTEND_API_URL=https://unused.invalid
GRAFANA_PORT=${GRAFANA_PORT}
ENV

cleanup() {
  compose down -v --remove-orphans >/dev/null 2>&1 || true
  rm -f "$ENV_FILE"
}
trap cleanup EXIT

yaml_to_json() {
  python3 -I -c 'import json, sys, yaml; json.dump(yaml.safe_load(sys.stdin), sys.stdout)'
}

echo "==> Synthetic Monitoring checks fit the free tier"
executions=0
for check in infra/grafana/synthetic-monitoring/*.json; do
  jq -e '.job and .target and .frequency and (.settings.http.validStatusCodes == [200])' "$check" >/dev/null \
    || fail "$check is not an HTTP check of /api/health expecting 200"
  # One probe location per check: the probe is chosen when it is applied.
  executions=$(( executions + 30 * 24 * 60 * 60 * 1000 / $(jq -r .frequency "$check") ))
done
[[ "$executions" -le 100000 ]] || fail "checks run ${executions} times a month; the free tier allows 100000"
pass "${executions} runs a month from one probe location each"

ensure_edge_network
compose up -d --wait otel-lgtm collector >/dev/null || fail "the observability stack did not come up healthy"

prometheus() { # promql -> the API's JSON response
  compose exec -T otel-lgtm curl -fsS -G "http://localhost:9090/api/v1/query" --data-urlencode "query=$1"
}

# A cumulative OTLP histogram of API requests, or an OTLP gauge, posted to the
# local backend's own OTLP receiver.
otlp() {
  compose exec -T otel-lgtm curl -fsS -o /dev/null -H 'Content-Type: application/json' \
    --data-binary @- "http://localhost:4318/v1/metrics"
}
requests() { # environment, route, then "status count" pairs
  local environment="$1" route="$2"; shift 2
  local now points="" status count
  now="$(date +%s%N)"
  while [[ $# -gt 0 ]]; do
    status="$1" count="$2"; shift 2
    points+="${points:+,}{\"attributes\":[
      {\"key\":\"http.response.status_code\",\"value\":{\"intValue\":\"${status}\"}},
      {\"key\":\"http.route\",\"value\":{\"stringValue\":\"${route}\"}},
      {\"key\":\"http.request.method\",\"value\":{\"stringValue\":\"GET\"}}],
      \"startTimeUnixNano\":\"${START}\",\"timeUnixNano\":\"${now}\",
      \"count\":\"${count}\",\"sum\":$(( count / 10 )),\"explicitBounds\":[1],\"bucketCounts\":[\"${count}\",\"0\"]}"
  done
  otlp <<JSON
{"resourceMetrics":[{"resource":{"attributes":[
  {"key":"service.name","value":{"stringValue":"ambrosia-api"}},
  {"key":"service.instance.id","value":{"stringValue":"${environment}-api"}},
  {"key":"deployment.environment.name","value":{"stringValue":"${environment}"}}]},
 "scopeMetrics":[{"metrics":[{"name":"http.server.request.duration","unit":"s",
  "histogram":{"aggregationTemporality":2,"dataPoints":[${points}]}}]}]}]}
JSON
}
# Synthetic Monitoring names each check's series by its job.
probe() { # job, success
  otlp <<JSON
{"resourceMetrics":[{"resource":{"attributes":[
  {"key":"service.name","value":{"stringValue":"$1"}}]},
 "scopeMetrics":[{"metrics":[{"name":"probe_success",
  "gauge":{"dataPoints":[{"timeUnixNano":"$(date +%s%N)","asDouble":$2}]}}]}]}]}
JSON
}

echo "==> Production-like telemetry"
START="$(date +%s%N)"
# Production: one request in ten fails, under ten times as many health checks,
# which a rule counting them would dilute to one in a hundred. Staging: every
# request fails, which a rule counting staging would show. Production's probe
# fails and staging's succeeds, so the dashboard shows each its own.
requests production /api/reviews 200 90 500 10 || fail "could not write request metrics"
requests production /api/health 200 900
requests staging /api/reviews 500 100
probe ambrosia-production-health 0 || fail "could not write probe results"
probe ambrosia-staging-health 1
sleep 15
requests production /api/reviews 200 180 500 20
requests production /api/health 200 1800
requests staging /api/reviews 500 200
probe ambrosia-production-health 0
probe ambrosia-staging-health 1
pass "written"

query_of() { # rule uid -> its data query's PromQL
  yaml_to_json < "$RULES" | jq -r --arg uid "$1" \
    '.groups[].rules[] | select(.uid == $uid) | .data[] | select(.datasourceUid != "__expr__") | .model.expr'
}

echo "==> Every rule's query finds its series"
mapfile -t uids < <(yaml_to_json < "$RULES" | jq -r '.groups[].rules[].uid')
[[ "${#uids[@]}" -eq 4 ]] || fail "expected 4 rules, found ${#uids[@]}"
for uid in "${uids[@]}"; do
  expr="$(query_of "$uid")"
  [[ -n "$expr" ]] || fail "rule ${uid} has no PromQL query"
  # Host metrics arrive once a minute.
  found=""
  for _ in $(seq 1 30); do
    if prometheus "$expr" | jq -e '.data.result | length > 0' >/dev/null 2>&1; then found=1; break; fi
    sleep 3
  done
  [[ -n "$found" ]] || fail "rule ${uid}'s query found no series: ${expr}"
  pass "${uid}"
done

echo "==> Staging never counts towards a rule"
ratio="$(prometheus "$(query_of api-5xx-ratio)" | jq -r '.data.result[0].value[1]')"
awk -v r="$ratio" 'BEGIN { exit !(r > 0.0999 && r < 0.1001) }' \
  || fail "the 5xx ratio was ${ratio}, expected production's 0.1, health checks left out"
pass "the 5xx ratio is production's alone, health checks left out"
jobs="$(prometheus "$(query_of production-health-probe)" | jq -r '[.data.result[].metric.job] | join(",")')"
[[ "$jobs" == "ambrosia-production-health" ]] || fail "the probe rule read ${jobs}, expected production's probe alone"
pass "the probe rule reads production's probe alone"

echo "==> The API overview shows each environment's probe"
probe_expr="$(jq -r '.panels[] | select(.title == "Up (external probe)") | .targets[0].expr' \
  infra/grafana/dashboards/api-overview.json)"
[[ -n "$probe_expr" ]] || fail "the API overview has no probe panel"
for environment in production staging; do
  # $env, as the dashboard's variable would fill it in.
  shown="$(prometheus "${probe_expr//\$\{env\}/$environment}" | jq -r '[.data.result[] | "\(.metric.job)=\(.value[1])"] | join(",")')"
  expected="ambrosia-${environment}-health=$([[ $environment == production ]] && echo 0 || echo 1)"
  [[ "$shown" == "$expected" ]] || fail "the probe panel for ${environment} showed '${shown}', expected ${expected}"
  pass "${environment}: ${shown}"
done

echo "==> The local Grafana cannot send email"
smtp="$(compose exec -T otel-lgtm curl -fsS -u admin:admin "http://localhost:3000/api/admin/settings" | jq -r .smtp.enabled)"
[[ "$smtp" == "false" ]] || fail "SMTP is enabled in the local Grafana; a firing rule would email the owner"
pass "SMTP is off"

echo "==> The committed alerting applies through the provisioning API"
# A service account token, as Cloud is applied with.
account="$(curl -fsS -u admin:admin -H 'Content-Type: application/json' \
  -d '{"name":"alerttest","role":"Admin"}' "${GRAFANA}/api/serviceaccounts" | jq -r .id)"
token="$(curl -fsS -u admin:admin -H 'Content-Type: application/json' \
  -d '{"name":"alerttest"}' "${GRAFANA}/api/serviceaccounts/${account}/tokens" | jq -r .key)"
# Reserved for documentation, so a mail that somehow left reaches nobody.
ALERT_EMAIL="owner@example.com"
apply() {
  GRAFANA_URL="$GRAFANA" GRAFANA_TOKEN="$token" PROMETHEUS_DATASOURCE_UID=prometheus \
    ALERT_EMAIL="$ALERT_EMAIL" infra/grafana/apply-alerting.sh
}
GRAFANA_URL="$GRAFANA" GRAFANA_TOKEN="$token" PROMETHEUS_DATASOURCE_UID=prometheus \
  infra/grafana/apply-alerting.sh >/dev/null 2>&1 && fail "apply-alerting.sh ran without ALERT_EMAIL"
pass "refuses to apply without ALERT_EMAIL"
apply >/dev/null || fail "apply-alerting.sh failed"
apply >/dev/null || fail "apply-alerting.sh failed when re-run"
pass "applied, twice"

grafana() { curl -fsS -H "Authorization: Bearer ${token}" "${GRAFANA}$1"; }
grafana /api/v1/provisioning/contact-points \
  | jq -e --arg email "$ALERT_EMAIL" 'any(.[]; .type == "email" and .settings.addresses == $email)' >/dev/null \
  || fail "no email contact point for ALERT_EMAIL"
receiver="$(grafana /api/v1/provisioning/policies | jq -r .receiver)"
grafana /api/v1/provisioning/contact-points | jq -e --arg r "$receiver" 'any(.[]; .name == $r and .type == "email")' >/dev/null \
  || fail "the notification policy sends to '${receiver}', not the owner's email"
pass "alerts go to the owner's email"

echo "==> The rules evaluate, and fire on production's failures"
state() { # rule title -> "health state", empty until it has been evaluated
  grafana /api/prometheus/grafana/api/v1/rules \
    | jq -r --arg t "$1" '[.data.groups[].rules[]
        | select(.name == $t and (.lastEvaluation | startswith("0001") | not))
        | "\(.health) \(.state)"][0] // ""'
}
mapfile -t titles < <(yaml_to_json < "$RULES" | jq -r '.groups[].rules[].title')
for title in "${titles[@]}"; do
  got=""
  for _ in $(seq 1 30); do
    got="$(state "$title")"
    [[ "$got" == ok\ * ]] && break
    sleep 3
  done
  [[ "$got" == ok\ * ]] || fail "rule '${title}' did not evaluate cleanly: ${got:-not loaded}"
  pass "${title}: ${got#ok }"
done
for uid in api-5xx-ratio production-health-probe; do
  title="$(yaml_to_json < "$RULES" | jq -r --arg uid "$uid" '.groups[].rules[] | select(.uid == $uid) | .title')"
  [[ "$(state "$title")" == "ok firing" ]] || fail "rule '${title}' is not firing on production's failures"
  pass "${title} fires"
done

echo "All alerting checks passed."
