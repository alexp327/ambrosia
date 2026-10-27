#!/usr/bin/env bash
# Creates or updates the committed Synthetic Monitoring checks in Grafana Cloud,
# by hand: the HTTP checks of production's and staging's /api/health from
# outside the VM (ADR-0016). Each runs from one probe location every minute,
# which keeps the two inside the free tier's 100k runs a month. Safe to re-run:
# a check is matched to the existing one by its job name.
#
#   SM_API_URL       the Synthetic Monitoring API for the stack's region, from
#                    Testing & synthetics, Synthetics, Config
#   SM_TOKEN         an access token from the same page
#   SM_PROBE         the probe location to run from, by name (e.g. London)
#   PRODUCTION_HOST  the production hostname, e.g. example.com
#   STAGING_HOST     the staging hostname, e.g. dev.example.com
#
# Needs curl and jq.
set -euo pipefail

: "${SM_API_URL:?SM_API_URL is required, e.g. https://synthetic-monitoring-api-eu-west-2.grafana.net}"
: "${SM_TOKEN:?SM_TOKEN is required: a Synthetic Monitoring access token}"
: "${SM_PROBE:?SM_PROBE is required: a probe location name, e.g. London}"
: "${PRODUCTION_HOST:?PRODUCTION_HOST is required, e.g. example.com}"
: "${STAGING_HOST:?STAGING_HOST is required, e.g. dev.example.com}"

sm() { # method, path, [body on stdin]
  local method="$1" path="$2"
  shift 2
  curl -fsS -X "$method" "${SM_API_URL%/}${path}" \
    -H "Authorization: Bearer ${SM_TOKEN}" -H 'Content-Type: application/json' "$@"
}

probe_id="$(sm GET /api/v1/probe/list | jq -r --arg name "$SM_PROBE" 'map(select(.name == $name)) | .[0].id // empty')"
[[ -n "$probe_id" ]] || {
  echo "No probe named '${SM_PROBE}'. Probes: $(sm GET /api/v1/probe/list | jq -r 'map(.name) | join(", ")')" >&2
  exit 1
}

existing="$(sm GET /api/v1/check/list)"
for definition in "$(dirname "$0")"/synthetic-monitoring/*.json; do
  check="$(jq -c --argjson probe "$probe_id" \
    --arg production "$PRODUCTION_HOST" --arg staging "$STAGING_HOST" '
      .probes = [$probe]
      | .target |= (sub("\\$\\{PRODUCTION_HOST\\}"; $production) | sub("\\$\\{STAGING_HOST\\}"; $staging))' \
    "$definition")"
  job="$(jq -r .job <<<"$check")"
  current="$(jq -c --arg job "$job" 'map(select(.job == $job)) | .[0] // empty' <<<"$existing")"
  if [[ -n "$current" ]]; then
    jq -c --argjson current "$current" '. + {id: $current.id, tenantId: $current.tenantId}' <<<"$check" \
      | sm POST /api/v1/check/update --data-binary @- -o /dev/null
    echo "updated ${job}: $(jq -r .target <<<"$check")"
  else
    sm POST /api/v1/check/add --data-binary @- -o /dev/null <<<"$check"
    echo "added ${job}: $(jq -r .target <<<"$check")"
  fi
done
