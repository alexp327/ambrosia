# ADR-0004: HTTP is the only seam for application behaviour

## Status

Accepted.

## Context

The plumbing spec establishes one test seam: tests boot the real application
in-process against a real Postgres in a throwaway container and exercise it over
real HTTP, with no repository-level or database-level seam.

Two things in that spec cannot be asserted through HTTP, because they are about
what happens before the application serves a request:

- migrations apply cleanly to an empty database, and the migrator exits non-zero
  when they fail;
- the API refuses to start when migrations are pending.

Asserting the first through HTTP is impossible: a successful migration produces
no HTTP-observable change beyond endpoints that would work anyway. Asserting the
second means asserting that no HTTP is served at all.

## Decision

**Application behaviour** — anything a user could cause by making a request — is
tested only through HTTP. There is no repository, service, or database seam for
it, and adding one needs its own ADR.

**Startup and schema** are tested through the entrypoints production uses:
`MigratorEntrypoint.RunAsync` is called directly, exactly as the migrator
container calls it, and the API's refusal to start is observed by building the
in-process host and expecting the failure. Assertions about schema shape read
the database with SQL, because the schema is what is under test.

`scripts/test-stack.sh` sits outside both categories: it asserts the deployed
system's externally observable behaviour, and talks to `psql` and the Docker API
because those are the surfaces a stack exposes.

## Consequences

- The rule stays honest. The earlier phrasing — "nothing below HTTP is reached
  into" — was already contradicted by the migration tests it shipped with.
- The carve-out is narrow and named. A test that reaches into a repository to
  set up review data is still a violation; a test that runs the migrator is not.
- Adding a second migration makes "migrations apply on top of the deployed
  schema" testable in the same category, as the plumbing spec anticipated.
