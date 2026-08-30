#!/usr/bin/env bash
# Requires a passing CI check before anything merges to main, so a broken change
# cannot be green-lit from a phone by accident. Agents still never merge their
# own pull requests: the human merge is the safety mechanism.
set -euo pipefail

REPO="${1:-alexp327/ambrosia}"

gh api --method PUT "repos/${REPO}/branches/main/protection" \
  --input - <<'JSON'
{
  "required_status_checks": {
    "strict": true,
    "contexts": ["Tests", "Stack test", "Build and publish images"]
  },
  "enforce_admins": false,
  "required_pull_request_reviews": null,
  "restrictions": null,
  "allow_force_pushes": false,
  "allow_deletions": false
}
JSON

echo "Branch protection applied to ${REPO}:main."
