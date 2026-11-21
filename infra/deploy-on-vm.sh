#!/usr/bin/env bash
# Runs on the VM. Reads the GHCR token from stdin so it never appears in a
# process listing or a log. Credentials for the app itself live only in the
# environment file on this box, which CI never writes. The Clerk instance this
# environment signs in with arrives from CI instead, as CLERK_PUBLISHABLE_KEY
# and CLERK_FRONTEND_API_URL: both are public, and keeping them with the deploy
# means staging and production cannot be pointed at each other's instance by
# an edit on the box.
set -euo pipefail

environment="$1"
image_repository="$2"
image_tag="$3"

project_directory="/opt/ambrosia/${environment}"
env_file="/opt/ambrosia/${environment}.env"

[[ -f "$env_file" ]] || { echo "Missing ${env_file}; create it with the wizard." >&2; exit 1; }
: "${CLERK_PUBLISHABLE_KEY:?CLERK_PUBLISHABLE_KEY is required; the deploy passes it}"
: "${CLERK_FRONTEND_API_URL:?CLERK_FRONTEND_API_URL is required; the deploy passes it}"
# Exported, because the shell's environment beats the env file in compose.
export CLERK_PUBLISHABLE_KEY CLERK_FRONTEND_API_URL

read -rs registry_token
echo "$registry_token" | docker login ghcr.io -u "${REGISTRY_USERNAME}" --password-stdin
unset registry_token

cd "$project_directory"

export API_IMAGE="${image_repository}/api:${image_tag}"
export WEB_IMAGE="${image_repository}/web:${image_tag}"
export COMPOSE_PROJECT_NAME="ambrosia-${environment}"
# Derived here rather than read from the environment file: the Caddyfile's dev
# site block proxies to the `staging-` aliases by name, so this cannot drift.
export EDGE_ALIAS_PREFIX="$([[ "$environment" == "production" ]] && echo prod || echo staging)"
# What every span is labelled with, so staging never muddies production's
# numbers. Derived for the same reason as the alias. ADR-0016.
export AMBROSIA_ENVIRONMENT="$environment"
# Both environments' APIs send to production's Collector by its edge alias, the
# way staging's containers are reached by production's Caddy. Set here rather
# than in the env file, so neither can be pointed elsewhere by an edit on the box.
export OTEL_EXPORTER_OTLP_ENDPOINT="http://prod-collector:4317"

# One Caddy per VM: only one process can hold :443 and answer the ACME
# challenge. It lives in the production project and also serves the dev
# hostname from staging's containers over the shared edge network. The one
# Collector follows the same pattern (ADR-0016). Naming it starts it despite its
# profile, along with the one-shot its health check depends on.
services=(db migrator api web caddy collector)
if [[ "$environment" == "staging" ]]; then
  services=(db migrator api web)
else
  # Without these the Collector falls back to the local otel-lgtm address, stays
  # healthy, and exports nothing. The wizard's Grafana Cloud step writes them.
  for key in COLLECTOR_EXPORT_ENDPOINT COLLECTOR_EXPORT_AUTHORIZATION; do
    grep -q "^${key}=." "$env_file" || {
      echo "${key} is missing from ${env_file}; run the wizard's Grafana Cloud step." >&2
      exit 1
    }
  done
fi

echo "==> Pulling ${image_tag}"
docker compose --env-file "$env_file" pull api web

echo "==> Applying migrations and starting"
# --wait fails the deploy if the migrator exits non-zero or a container never
# becomes healthy, rather than leaving a dead container running.
# --no-build so a missing tag fails the deploy instead of quietly building the
# image on the box, which would make the deployed artifact not the tested one.
if ! docker compose --env-file "$env_file" up -d --wait --wait-timeout 300 \
     --no-build --remove-orphans "${services[@]}"; then
  echo "Deploy failed; recent logs:" >&2
  docker compose --env-file "$env_file" ps >&2 || true
  docker compose --env-file "$env_file" logs --tail 100 >&2 || true
  exit 1
fi

# The Caddyfile is a read-only bind mount, so a routing or hostname change does
# not recreate the container. Reload it explicitly or the change never applies.
if [[ "$environment" == "production" ]]; then
  docker compose --env-file "$env_file" exec -T caddy \
    caddy reload --config /etc/caddy/Caddyfile --adapter caddyfile
fi

docker image prune -f >/dev/null

echo "==> ${environment} is running ${image_tag}"
docker compose --env-file "$env_file" ps
