# ADR-0006: Vertical slices dispatched through a hand-rolled mediator

## Status

Accepted and applied, in
[#25](https://github.com/alexp327/ambrosia/issues/25).

## Context

The API's five endpoints are inline lambdas in two static classes. Each one
parses its request, validates it, queries `AmbrosiaDbContext`, mutates
entities, saves, and builds an HTTP response in a single closure. Nothing is
broken; the problem is that there is no rule saying where the next piece of
behaviour goes, so every feature is a fresh design decision. The MusicBrainz
catalogue spec will roughly double the surface, and would double the ambiguity
with it.

The driver for this decision is navigability, not architectural purity: the
patterns chosen are the ones this codebase's author already thinks in, so that
finding code is a matter of pattern rather than search.

## Decision

Behaviour is organised as **vertical slices**, one file per use case, under
`Features/<Feature>/`. That file holds the use case's request record, its
specification, its handler, its response record and its validator — everything
the use case touches on one screen. Concepts shared across features live in
sibling folders: `Models/` for the domain, `Abstractions/` for contracts,
`Repositories/`, `Data/`, `Dispatch/`.

Use cases are invoked through a **hand-rolled dispatcher**. Commands and
queries are distinguished by marker interfaces but flow through the same
pipeline and have the same shape, so reads and writes need only one mental
model. Pipeline behaviours are validation, logging and (since ADR-0007's
amendment) the transaction every command runs in, and nothing else.

Handlers are registered by **assembly scan**; endpoints are registered
**explicitly**, one call per feature from `Program.cs`.

Clean Architecture supplies the dependency rule — `Models/` and `Abstractions/`
depend on nothing outward — but not the physical shape. Where slice locality
and layered purity disagree, locality wins.

## Considered options

**MediatR** is the default choice for this pattern and was rejected on two
counts: it went commercially licensed in late 2024, and its value here is a
pipeline we can write in well under a hundred lines. **Wolverine** and
**FastEndpoints** are both credible but bring opinions well beyond dispatch.
A **hand-rolled dispatcher** costs a little code and no dependency, and the
pattern is the point rather than the package.

**Four projects** (`Domain`, `Application`, `Infrastructure`, `Api`) is the
textbook Clean Architecture shape and was rejected as ceremony for five
endpoints. **Two projects**, splitting out a dependency-free domain, was the
closer call; one project with an enforced folder discipline was chosen because
the boundary that matters is the dependency direction, and a project reference
is not the only way to keep it honest.

## Consequences

- Asymmetry is the failure mode to watch for. A slice that skips the
  dispatcher, or an endpoint whose logic sits in the endpoint file, is worse
  than not having the pattern: the value is entirely in there being one answer
  to "where does this live?".
- Assembly scanning hides nothing that matters. A missing handler fails loudly
  on first dispatch. Scanning *endpoints* was rejected for the opposite
  reason — it would make the HTTP surface unanswerable without running the app.
- Unhandled exceptions stay with ASP.NET's exception handler. A pipeline
  behaviour that also mapped throws to responses would mean two places doing
  the same job.
