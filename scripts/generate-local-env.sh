#!/usr/bin/env bash
# Generates a local .env so `docker compose up` needs no setup ritual. Real
# credentials never live in the repository, so this is the one place they are
# created for local work.
#
# Local runs sign in against Clerk's development instance. Its values are not
# generated: they are read from the environment if set, and asked for if not.
# The publishable key, secret key and Frontend API URL are on the Clerk
# dashboard's API keys page; the e2e test User's ID is on their user page.
set -euo pipefail

# shellcheck source=lib/credentials.sh
source "$(dirname "$0")/lib/credentials.sh"

cd "$(dirname "$0")/.."

if [[ -f .env ]]; then
  if ! grep -q '^CLERK_PUBLISHABLE_KEY=.' .env; then
    echo ".env predates Clerk sign-in. Add the CLERK_* and E2E_CLERK_USER_ID" >&2
    echo "values from .env.example to it, or delete it and run this again." >&2
    exit 1
  fi
  echo ".env already exists; leaving it alone."
  exit 0
fi

ask() {
  local name="$1" prompt="$2"
  if [[ -z "${!name:-}" ]]; then
    read -rp "${prompt}: " "${name?}"
  fi
  [[ -n "${!name}" ]] || { echo "${name} is required." >&2; exit 1; }
}

ask CLERK_PUBLISHABLE_KEY "Clerk development publishable key (pk_test_...)"
ask CLERK_FRONTEND_API_URL "Clerk development Frontend API URL (https://...clerk.accounts.dev)"
ask CLERK_SECRET_KEY "Clerk development secret key (sk_test_..., for the browser journeys)"
ask E2E_CLERK_USER_ID "Clerk user ID of the e2e test User (user_...)"

cat > .env <<ENV
POSTGRES_PASSWORD=$(openssl rand -hex 16)
CLERK_PUBLISHABLE_KEY=${CLERK_PUBLISHABLE_KEY}
CLERK_FRONTEND_API_URL=${CLERK_FRONTEND_API_URL}
CLERK_SECRET_KEY=${CLERK_SECRET_KEY}
E2E_CLERK_USER_ID=${E2E_CLERK_USER_ID}
AMBROSIA_SITE_ADDRESS=
AMBROSIA_ACME_EMAIL=
CADDY_HTTP_PORT=8080
CADDY_HTTPS_PORT=8443
ENV

ensure_edge_network

echo "Wrote .env. Sign in at http://localhost:8080 with a User of the development instance."
