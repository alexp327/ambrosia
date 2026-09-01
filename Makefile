.PHONY: up down test test-api test-stack build-web

# One command, no setup ritual: generates local credentials if absent, then
# brings the whole stack up.
up:
	./scripts/generate-local-env.sh
	docker compose up --build

down:
	docker compose down

test: test-api test-stack

# Integration tests: the app in-process against a real Postgres in a throwaway
# container, exercised over real HTTP. Needs Docker, nothing else.
test-api:
	cd api && dotnet test

# Brings the full compose stack up and asserts its externally observable
# behaviour: health, basic auth, isolation, persistence, migration failure.
test-stack:
	./scripts/test-stack.sh

build-web:
	cd web && npm ci && npm run build
