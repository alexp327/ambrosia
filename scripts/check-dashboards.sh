#!/usr/bin/env bash
# Lints the committed Grafana dashboards so the same JSON loads in the local
# Grafana and imports into Grafana Cloud, where every datasource has a
# different uid. Each dashboard must:
#   - be valid JSON with a stable uid (re-imports overwrite, not duplicate)
#     and no numeric id or export-for-sharing __inputs
#   - declare the prometheus, loki and tempo datasource variables and an env
#     variable (host for Caddy), so every panel can be filtered by environment
#   - name its datasources only through those variables, never a fixed uid
# Needs jq; nothing else, so CI runs it without a stack.
set -euo pipefail

cd "$(dirname "$0")/.."

DIR="${1:-infra/grafana/dashboards}"
failed=0

problem() {
  echo "FAIL: $1: $2" >&2
  failed=1
}

shopt -s nullglob
files=("$DIR"/*.json)
[[ ${#files[@]} -gt 0 ]] || { echo "FAIL: no dashboards in $DIR" >&2; exit 1; }

for file in "${files[@]}"; do
  if ! jq -e . "$file" >/dev/null 2>&1; then
    problem "$file" "not valid JSON"
    continue
  fi

  jq -e '(.uid | type) == "string" and (.uid | test("^[A-Za-z0-9_-]{1,40}$"))' "$file" >/dev/null \
    || problem "$file" "needs a stable uid of at most 40 letters, digits, - or _"
  jq -e '(.title | type) == "string" and .title != ""' "$file" >/dev/null \
    || problem "$file" "needs a title"
  jq -e '.id == null' "$file" >/dev/null \
    || problem "$file" "has a numeric id; strip it so imports don't collide"
  jq -e 'has("__inputs") | not' "$file" >/dev/null \
    || problem "$file" "was exported for sharing externally (__inputs); export with that off"

  for name in prometheus loki tempo; do
    jq -e --arg n "$name" 'any(.templating.list[]?; .name == $n and .type == "datasource" and .query == $n)' "$file" >/dev/null \
      || problem "$file" "has no datasource variable \"$name\""
  done
  # Caddy's metrics carry no environment (one Caddy serves both), so the edge
  # dashboard filters by host, which is what tells the environments apart.
  jq -e 'any(.templating.list[]?; .name == "env" or .name == "host")' "$file" >/dev/null \
    || problem "$file" "has no env (or, for Caddy, host) variable"

  # Every datasource reference, in panels, targets and variables alike. The
  # datasource variables themselves have no datasource, so aren't caught.
  fixed="$(jq -r '[.. | objects | select(has("datasource")) | .datasource
      | if type == "object" then .uid else . end
      | select(. != null)
      | select(IN("${prometheus}", "${loki}", "${tempo}") | not)]
    | unique | join(", ")' "$file")"
  [[ -z "$fixed" ]] || problem "$file" "names a datasource other than \${prometheus}, \${loki} or \${tempo}: $fixed"

  # A panel that queries without saying where would fall back to the default
  # datasource, which in Cloud is whatever the stack's default happens to be.
  bare="$(jq -r '[.. | objects | select(has("targets")) | select(.datasource == null) | .title // "untitled"] | join(", ")' "$file")"
  [[ -z "$bare" ]] || problem "$file" "has panels with no datasource: $bare"
done

uids="$(for file in "${files[@]}"; do jq -r '.uid // empty' "$file" 2>/dev/null || true; done | sort)"
dupes="$(uniq -d <<<"$uids")"
[[ -z "$dupes" ]] || problem "$DIR" "uid used twice: $dupes"

[[ $failed == 0 ]] || exit 1
echo "Dashboards OK: ${#files[@]} checked in $DIR"
