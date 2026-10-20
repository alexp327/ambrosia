#!/usr/bin/env bash
# Runs the built image the way production runs it — migrator entrypoint, then
# API — and asserts it answers the health endpoint. The integration suite boots
# the app in-process, so this is the only check that the artifact itself works.
set -euo pipefail

# shellcheck source=lib/credentials.sh
source "$(dirname "$0")/lib/credentials.sh"

IMAGE="${1:?usage: smoke-test-image.sh <image>}"
NETWORK="ambrosia-smoke-$$"
PASSWORD="$(random_password)"
CONNECTION="Host=db;Port=5432;Database=ambrosia;Username=ambrosia;Password=${PASSWORD}"

cleanup() {
  docker rm -f "smoke-api-$$" "smoke-db-$$" >/dev/null 2>&1 || true
  docker network rm "$NETWORK" >/dev/null 2>&1 || true
}
trap cleanup EXIT

docker network create "$NETWORK" >/dev/null

docker run -d --name "smoke-db-$$" --network "$NETWORK" --network-alias db \
  -e POSTGRES_DB=ambrosia -e POSTGRES_USER=ambrosia -e "POSTGRES_PASSWORD=${PASSWORD}" \
  --health-cmd "pg_isready -U ambrosia -d ambrosia" --health-interval 3s --health-retries 20 \
  postgres:18-alpine >/dev/null

echo "==> Waiting for Postgres"
for _ in $(seq 1 40); do
  [[ "$(docker inspect -f '{{.State.Health.Status}}' "smoke-db-$$")" == "healthy" ]] && break
  sleep 2
done
[[ "$(docker inspect -f '{{.State.Health.Status}}' "smoke-db-$$")" == "healthy" ]] || {
  echo "Postgres never became healthy" >&2; exit 1; }

echo "==> Migrator entrypoint"
docker run --rm --network "$NETWORK" \
  -e "ConnectionStrings__Ambrosia=${CONNECTION}" \
  "$IMAGE" --migrate

echo "==> API entrypoint"
# Required to start, never contacted: health answers without a token, and the
# authority's keys are only fetched to check one.
docker run -d --name "smoke-api-$$" --network "$NETWORK" \
  -e "ConnectionStrings__Ambrosia=${CONNECTION}" \
  -e "Ambrosia__Auth__Authority=https://clerk.smoke-test.invalid" \
  "$IMAGE" >/dev/null

for _ in $(seq 1 30); do
  if docker exec "smoke-api-$$" curl -fsS http://127.0.0.1:8080/health >/dev/null 2>&1; then
    echo "==> Health endpoint answered"
    echo "Smoke test passed for ${IMAGE}."
    exit 0
  fi
  sleep 2
done

echo "FAIL: ${IMAGE} never answered /health" >&2
docker logs "smoke-api-$$" >&2 || true
exit 1
