#!/usr/bin/env bash
# Generates a local .env with fresh credentials so `docker compose up` needs no
# setup ritual. Real credentials never live in the repository, so this is the
# one place they are created for local work.
set -euo pipefail

# shellcheck source=lib/credentials.sh
source "$(dirname "$0")/lib/credentials.sh"

cd "$(dirname "$0")/.."

if [[ -f .env ]]; then
  echo ".env already exists; leaving it alone."
  exit 0
fi

basic_auth_password="ambrosia"
hash="$(hash_password "$basic_auth_password")"

cat > .env <<ENV
POSTGRES_PASSWORD=$(openssl rand -hex 16)
AMBROSIA_USER_ID=$(uuidgen | tr '[:upper:]' '[:lower:]')
AMBROSIA_BASIC_AUTH_USER=ambrosia
AMBROSIA_BASIC_AUTH_HASH=${hash}
AMBROSIA_SITE_ADDRESS=
AMBROSIA_ACME_EMAIL=
CADDY_HTTP_PORT=8080
CADDY_HTTPS_PORT=8443
ENV

ensure_edge_network

echo "Wrote .env. Local basic auth is ambrosia / ${basic_auth_password}."
