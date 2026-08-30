#!/usr/bin/env bash
# Runs on the VM. Reads the GHCR token from stdin so it never appears in a
# process listing or a log. Credentials for the app itself live only in the
# environment file on this box, which CI never writes.
set -euo pipefail

environment="$1"
image_repository="$2"
image_tag="$3"

project_directory="/opt/ambrosia/${environment}"
env_file="/opt/ambrosia/${environment}.env"

[[ -f "$env_file" ]] || { echo "Missing ${env_file}; create it with the wizard." >&2; exit 1; }

read -rs registry_token
echo "$registry_token" | docker login ghcr.io -u "${REGISTRY_USERNAME}" --password-stdin
unset registry_token

cd "$project_directory"

export API_IMAGE="${image_repository}/api:${image_tag}"
export WEB_IMAGE="${image_repository}/web:${image_tag}"
export COMPOSE_PROJECT_NAME="ambrosia-${environment}"

# One Caddy per VM: only one process can hold :443 and answer the ACME
# challenge. It lives in the production project and also serves the dev
# hostname from staging's containers over the shared edge network.
services=(db migrator api web caddy)
if [[ "$environment" == "staging" ]]; then
  services=(db migrator api web)
fi

echo "==> Pulling ${image_tag}"
docker compose --env-file "$env_file" pull api web

echo "==> Applying migrations and starting"
# --wait fails the deploy if the migrator exits non-zero or a container never
# becomes healthy, rather than leaving a dead container running.
if ! docker compose --env-file "$env_file" up -d --wait --wait-timeout 300 --remove-orphans "${services[@]}"; then
  echo "Deploy failed; recent logs:" >&2
  docker compose --env-file "$env_file" ps >&2 || true
  docker compose --env-file "$env_file" logs --tail 100 >&2 || true
  exit 1
fi

docker image prune -f >/dev/null

echo "==> ${environment} is running ${image_tag}"
docker compose --env-file "$env_file" ps
