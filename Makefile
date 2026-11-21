.PHONY: up up-observability down seed test test-api test-web test-stack test-e2e test-alerting build-web check-dashboards

# One command, no setup ritual: generates local credentials if absent, then
# brings the whole stack up.
up:
	./scripts/generate-local-env.sh
	docker compose up --build

# The same stack, plus the Collector and a throwaway Grafana (Loki, Tempo,
# Prometheus) on http://localhost:3000. Telemetry goes through the Collector
# config production runs, so a broken one shows up here first. ADR-0016.
up-observability:
	./scripts/generate-local-env.sh
	OTEL_EXPORTER_OTLP_ENDPOINT=http://local-collector:4317 \
	  docker compose --profile observability up --build

down:
	docker compose --profile observability down

# Fixture rows for a new environment, run once by hand against a stack that is
# up. Never part of a deploy: it would bring back every fixture you deleted.
# Seeded into the e2e test User from .env; `make seed CLERK_USER_ID=user_...`
# seeds them into someone else.
seed:
	clerk_user_id="$${CLERK_USER_ID:-$$(sed -n 's/^E2E_CLERK_USER_ID=//p' .env)}"; \
	  docker compose run --rm migrator --seed-fixtures "$${clerk_user_id:?no CLERK_USER_ID given and no E2E_CLERK_USER_ID in .env}"

test: check-dashboards test-api test-web test-stack test-e2e test-alerting

# Integration tests: the app in-process against a real Postgres in a throwaway
# container, exercised over real HTTP. Needs Docker, nothing else.
test-api:
	cd api && dotnet test

# The committed Grafana dashboards name datasources only by variable, so the
# same JSON loads locally and imports into Grafana Cloud.
check-dashboards:
	./scripts/check-dashboards.sh

# The web app's pure modules — matching, formatting and value handling.
test-web:
	cd web && npm ci && npm test

# Brings the full compose stack up and asserts its externally observable
# behaviour: health, the token gate, isolation, persistence, migration failure.
test-stack:
	./scripts/test-stack.sh

# The committed alert rules and contact point, applied to a throwaway Grafana
# through the API Grafana Cloud is applied with, against production-labelled
# data. Sends no email: the local Grafana has no SMTP.
test-alerting:
	./scripts/test-alerting.sh

# Drives the same stack through a browser, against seeded fixture data.
test-e2e:
	./scripts/test-e2e.sh

build-web:
	cd web && npm ci && npm run build
