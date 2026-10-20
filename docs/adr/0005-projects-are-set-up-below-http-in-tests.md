# ADR-0005: Projects are set up below HTTP in tests, and pure derivations are tested directly

## Status

Accepted.

## Context

ADR-0004 says application behaviour is tested only through HTTP, and names the
counter-example directly: "a test that reaches into a repository to set up
review data is still a violation".

The Review CRUD spec creates two situations that rule does not cover.

**A Project cannot be created over HTTP.** Every Project needs a MusicBrainz
identifier (ADR-0001) and the catalogue that supplies one is a later spec, so
the API deliberately has no endpoint that creates one. A test that needs a
Project to review has no HTTP path to make one.

**Type derivation is a pure function.** The single word a reviewer sees is
derived from a primary type plus zero or more secondary types. Its input
combinations are cheap to enumerate as a function call and awkward to enumerate
through HTTP, where each case costs a Project, a Review, and a request.

## Decision

**A Project is a fixture, not behaviour.** Tests may insert Projects with SQL,
through `ProjectSeed`, exactly as staging fixtures do. This is the same category
as the existing schema carve-out: a fact about the database a test sets up, not
behaviour it drives.

**Reviews are still only ever written over HTTP.** Nothing sets up a Review by
reaching past the API. Where a test needs a Review that belongs to somebody
else, it signs a second client in as that User on the same host
(`CreateClientFor`) and posts through it, rather than inserting the row.

**A pure derivation over stored values may be tested directly**, where it has no
dependencies and its behaviour is also observable through HTTP. `DisplayType` is
covered both ways: directly for the combinations, and through the API for the
three the spec names.

## Consequences

- The moment the catalogue spec adds a real creation path, `ProjectSeed` should
  go, and tests should create Projects the way the application does.
- The carve-out is about *setup*, not assertions: a test that asserts on
  application behaviour by reading rows instead of responses is still a
  violation.
- "Pure derivation" is a narrow licence. A function that touches the database,
  the clock, or configuration does not qualify, and reaching for one is a sign
  the behaviour belongs behind HTTP.

## Amendment (ADR-0009)

The catalogue spec added the creation path this ADR was waiting for: a Project
comes into existence when a Review of a candidate is saved. `ProjectSeed` is
gone and tests create Projects the way the application does, exactly as the
first consequence above said they should. The rule for pure derivations is
unchanged.
