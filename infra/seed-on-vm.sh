#!/usr/bin/env bash
# Runs on the VM, by hand, once: seeds fixture reviews into a new environment's
# database. Deploys never seed, because re-seeding a database someone has used
# brings back every fixture they deleted.
#
# Targets the stack deploy-on-vm.sh brought up — same project name, same
# environment file — and seeds with the image that stack is already running, so
# there is nothing to pull and nothing to build.
set -euo pipefail

environment="${1:?usage: seed-on-vm.sh staging}"

# Fixtures are fake reviews. Production holds real ones.
[[ "$environment" != "production" ]] || { echo "Refusing to seed production." >&2; exit 1; }

project_directory="/opt/ambrosia/${environment}"
env_file="/opt/ambrosia/${environment}.env"

[[ -f "$env_file" ]] || { echo "Missing ${env_file}; create it with the wizard." >&2; exit 1; }

cd "$project_directory"

export COMPOSE_PROJECT_NAME="ambrosia-${environment}"

api="$(docker compose --env-file "$env_file" ps -q api)"
[[ -n "$api" ]] || { echo "${environment} is not running; deploy it first." >&2; exit 1; }
API_IMAGE="$(docker inspect -f '{{.Config.Image}}' "$api")"
export API_IMAGE

echo "==> Seeding fixtures into ${environment} with ${API_IMAGE}"
docker compose --env-file "$env_file" run --rm --no-deps --pull never migrator --seed-fixtures
