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

## Amendment (ADR-0006, ADR-0008)

Introducing handlers that return `Result<T>` creates a seam below HTTP that did
not exist when this ADR was written: a handler can now be exercised without a
web host and without catching exceptions for control flow. The rule is amended
rather than superseded, because the reason for it is unchanged — coverage
should stay anchored to real behaviour against a real database.

**HTTP remains the primary seam.** Every endpoint keeps its integration test.
No existing test moves.

**A handler may be unit-tested with a faked repository only when it has two or
more branches.** Today exactly one qualifies: creating a Review branches on
whether the Project exists and on whether a Review already exists. Every other
handler is one repository call and a mapping, and a unit test would assert the
mapping against itself.

This cap is the whole amendment. Without it the second seam becomes the
default, fakes replace Postgres, and the coverage this ADR was written to
protect rots. Widening it needs its own ADR.

Two further seams are added by [#25](https://github.com/alexp327/ambrosia/issues/25)
and are outside the "application behaviour" category this ADR governs, in the
same way `scripts/test-stack.sh` already is: Playwright drives the deployed
compose stack through a browser, and Vitest covers the web app's pure
derivations — the frontend counterpart to ADR-0005's rule for `DisplayType`.

## Amendment ([#39](https://github.com/alexp327/ambrosia/issues/39))

Seeding fixtures moved out of the migrator into its own entrypoint,
`FixtureSeedEntrypoint.RunAsync`, run by hand rather than by a request. It is
in the startup category, not application behaviour: its tests call it directly,
exactly as the container does, and set up the rows it must leave alone with SQL,
because no request a user could make reaches it.

## Amendment ([#159](https://github.com/alexp327/ambrosia/issues/159), ADR-0007)

Every command now runs in a transaction that rolls back when it fails. Over
HTTP a real use case cannot be made to fail between its writes, so that
behaviour is tested by dispatching a test-only command, registered only in the
test host, against real Postgres. It covers the transaction and nothing else;
what a use case does is still tested over HTTP.

## Amendment (ADR-0017)

What a request leaves behind in telemetry is asserted over HTTP against
in-memory exporters the test host puts in place of OTLP. The request is still
driven through HTTP; only what leaves the process is read below it. ADR-0017
records the seam and its limits.
