#!/usr/bin/env bash
# Requires a passing CI check before anything merges to main, so a broken change
# cannot be green-lit from a phone by accident. Agents still never merge their
# own pull requests: the human merge is the safety mechanism.
set -euo pipefail

REPO="${1:-alexp327/ambrosia}"

payload="$(mktemp)"
response="$(mktemp)"
trap 'rm -f "$payload" "$response"' EXIT

# Both suites and the image build gate the merge. The deploy jobs deliberately
# do not: staging deploys from the branch rather than from the merge, and
# production only runs after the merge has already happened.
cat > "$payload" <<'JSON'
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

if gh api --method PUT "repos/${REPO}/branches/main/protection" \
     --input "$payload" > "$response" 2>&1; then
  echo "Branch protection applied to ${REPO}:main."
  exit 0
fi

# Two failures here need a human decision rather than a retry, and both arrive
# as an undifferentiated 403. Name them.
if grep -qi 'not accessible by personal access token' "$response"; then
  cat >&2 <<EOF
Cannot protect ${REPO}:main — the token gh is using cannot administer the
repository. Branch protection needs Administration: write.

If gh is using a fine-grained token (it starts \`github_pat_\`, which
\`gh auth status\` will show), grant it at
https://github.com/settings/personal-access-tokens — Repository permissions →
Administration → Read and write. \`gh auth refresh\` cannot widen a
fine-grained token: its scope flags apply only to classic OAuth tokens.

Otherwise re-authenticate with a classic token carrying \`repo\`:

  gh auth refresh -h github.com -s repo
EOF
  exit 1
fi

if grep -qi 'Upgrade to GitHub Pro' "$response"; then
  cat >&2 <<EOF
Cannot protect ${REPO}:main — GitHub does not offer branch protection or
rulesets on a private repository on the Free plan.

Two ways to get the merge gate this project asked for:

  1. Make the repository public. Protection and rulesets become available at
     no cost. Nothing in this repository holds a secret: credentials live in
     files on the VM, and CI reads only repository secrets.
  2. Upgrade the account to GitHub Pro.

Until one of those, CI still runs on every push and its result is visible on
the pull request — but nothing stops a merge over a red check.
EOF
  exit 1
fi

cat "$response" >&2
exit 1
