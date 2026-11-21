#!/usr/bin/env bash
# Puts the committed alert rules, contact point and notification policy into a
# Grafana stack, by hand: Grafana Cloud, or the local otel-lgtm. Cloud can't
# load Grafana's provisioning files, so this sends the same resources through
# the alerting provisioning HTTP API, which takes its own JSON shape. Safe to
# re-run: every resource is created or overwritten by its uid. ADR-0016.
#
#   GRAFANA_URL                https://<stack>.grafana.net
#   GRAFANA_TOKEN              a service account token with the Admin role
#   PROMETHEUS_DATASOURCE_UID  the stack's Prometheus datasource, which the
#                              committed rules call `prometheus`
#   ALERT_EMAIL                where alerts are emailed; the committed contact
#                              point holds a placeholder, not an address
#
# Needs curl, jq, and python3 with PyYAML.
set -euo pipefail

: "${GRAFANA_URL:?GRAFANA_URL is required, e.g. https://<stack>.grafana.net}"
: "${GRAFANA_TOKEN:?GRAFANA_TOKEN is required: a service account token with the Admin role}"
: "${PROMETHEUS_DATASOURCE_UID:?PROMETHEUS_DATASOURCE_UID is required: the uid of the stack Prometheus datasource}"
: "${ALERT_EMAIL:?ALERT_EMAIL is required: the address alerts are emailed to}"

ALERTING="$(dirname "$0")/alerting"
FOLDER_UID="ambrosia"

yaml_to_json() {
  python3 -I -c 'import json, sys, yaml; json.dump(yaml.safe_load(sys.stdin), sys.stdout)' < "$1"
}

# Unprovenanced, so a rule can still be edited in the UI: firing each one once
# by lowering its threshold is part of checking a new stack.
grafana() { # method, path, [body on stdin]
  local method="$1" path="$2"
  shift 2
  curl -fsS -X "$method" "${GRAFANA_URL%/}${path}" \
    -H "Authorization: Bearer ${GRAFANA_TOKEN}" \
    -H 'Content-Type: application/json' \
    -H 'X-Disable-Provenance: true' "$@"
}

rules="$(yaml_to_json "${ALERTING}/rules.yaml")"
folder_title="$(jq -r '.groups[0].folder' <<<"$rules")"

if ! grafana GET "/api/folders/${FOLDER_UID}" -o /dev/null 2>/dev/null; then
  jq -n --arg uid "$FOLDER_UID" --arg title "$folder_title" '{uid: $uid, title: $title}' \
    | grafana POST /api/folders --data-binary @- -o /dev/null
fi
echo "folder ${folder_title}"

jq -c --arg folder "$FOLDER_UID" --arg prometheus "$PROMETHEUS_DATASOURCE_UID" '
  def seconds: capture("^(?<n>[0-9]+)(?<u>[smh])$") | (.n | tonumber) * {"s": 1, "m": 60, "h": 3600}[.u];
  .groups[] | . as $group | {
    title: .name,
    folderUid: $folder,
    interval: (.interval | seconds),
    rules: [.rules[] | . + {
      folderUID: $folder,
      ruleGroup: $group.name,
      orgID: $group.orgId,
      data: [.data[] | if .datasourceUid == "__expr__" then . else .datasourceUid = $prometheus end]
    }]
  }' <<<"$rules" | while read -r group; do
  name="$(jq -r .title <<<"$group")"
  grafana PUT "/api/v1/provisioning/folder/${FOLDER_UID}/rule-groups/${name}" --data-binary @- -o /dev/null <<<"$group"
  echo "rule group ${name}: $(jq -r '[.rules[].title] | join(", ")' <<<"$group")"
done

existing="$(grafana GET /api/v1/provisioning/contact-points)"
yaml_to_json "${ALERTING}/contact-points.yaml" \
  | jq -c --arg email "$ALERT_EMAIL" '.contactPoints[] | .name as $name | .receivers[] | . + {name: $name}
      | .settings |= with_entries(if .value == "${ALERT_EMAIL}" then .value = $email else . end)' \
  | while read -r receiver; do
  uid="$(jq -r .uid <<<"$receiver")"
  if jq -e --arg uid "$uid" 'any(.[]; .uid == $uid)' <<<"$existing" >/dev/null; then
    grafana PUT "/api/v1/provisioning/contact-points/${uid}" --data-binary @- -o /dev/null <<<"$receiver"
  else
    grafana POST /api/v1/provisioning/contact-points --data-binary @- -o /dev/null <<<"$receiver"
  fi
  echo "contact point $(jq -r '"\(.name) (\(.type))"' <<<"$receiver")"
done

yaml_to_json "${ALERTING}/policies.yaml" | jq -c '.policies[0] | del(.orgId)' \
  | grafana PUT /api/v1/provisioning/policies --data-binary @- -o /dev/null
echo "notification policy: everything to $(yaml_to_json "${ALERTING}/policies.yaml" | jq -r '.policies[0].receiver')"
