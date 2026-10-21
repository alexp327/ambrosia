# ADR-0007: Data access goes through repositories built on Ardalis.Specification

## Status

Accepted and applied, in
[#25](https://github.com/alexp327/ambrosia/issues/25).
Amended in [#159](https://github.com/alexp327/ambrosia/issues/159): every
command is one transaction.

## Context

Handlers could inject `AmbrosiaDbContext` directly. `DbContext` is already a
unit of work and `DbSet<T>` is already a repository, so a repository layer here
is an abstraction over an abstraction, and the engineering case against it is
real.

It is adopted anyway, for the same reason as ADR-0006: uniform, recognisable
data access is the point. "Reads go through a repository" is a rule with no
exceptions to remember.

## Decision

One repository per aggregate — Reviews and Projects — built on
`Ardalis.Specification`. Repositories are **shared infrastructure** in
`Repositories/`, not slice-owned: the Reviews slice needs Project data on day
one, so slice-private repositories would force either cross-slice reaching or a
distortion of the code to avoid it.

The `Ardalis.Specification` package carries no EF Core dependency, so
repository interfaces sit on the domain side of the dependency rule while the
EF-backed `RepositoryBase<T>` sits in infrastructure.

**Repositories return entities.** Handlers map entities to response records in
memory. Ardalis's projection specifications (`ISpecification<T, TResult>`) are
forbidden: at Ambrosia's row counts projection optimises nothing, and a
repository that returns projections is not a boundary that can be faked.

**Specifications are declared in the use-case file that uses them**, not beside
the repository. A specification is the query, and the query belongs with its
handler.

Ardalis's `AddAsync`, `UpdateAsync` and `DeleteAsync` call `SaveChangesAsync`
themselves. This is accepted rather than suppressed.

## Considered options

Returning `IQueryable<T>` would preserve projection and composition, but leaks
EF through the abstraction and leaves nothing worth faking. A repository taking
a projection expression per call preserves projection honestly, at the cost of
a signature nobody enjoys reading. Both were rejected in favour of the version
where the boundary is real.

Reads bypassing the repository entirely — `DbContext` for queries, repositories
for writes — is the most honest engineering answer and was rejected because it
gives "where does this endpoint's data access live?" two possible answers.

A **unit-of-work pipeline behaviour**, committing once after a command handler
returns success, was considered and rejected for ceremony.

## Consequences

- **Commands must perform a single write.** EF's change tracker is scoped to
  the request, so a save inside `UpdateAsync` flushes every tracked
  modification, not just that entity, and each repository write is its own
  transaction. A command with two writes has no rollback between them. This is
  a known limit, accepted at current scale; the day it stops being acceptable,
  the unit-of-work behaviour above is the fix.
- The transaction boundary is invisible at the call site. Anyone reading a
  handler must know this ADR to know when the commit happened.
- Method-name sprawl is the failure mode — `GetReviewsByUserOrderedByDate...`.
  Specifications exist to prevent it. Any repository method beyond the Ardalis
  base set should be treated as a smell and justified.

## Amendment ([#159](https://github.com/alexp327/ambrosia/issues/159))

The day came. Saving a Review can now also take its Project out of the Backlog,
when the reviewer says to before saving, and a Review saved with the entry left
behind is not what they asked for. So the unit-of-work behaviour rejected above
is adopted, in its lighter form: `TransactionBehaviour` opens a transaction
around every command, commits it when the handler returns success, and rolls it
back on a returned failure or a throw. Queries are left alone.

Repository writes still call `SaveChangesAsync` themselves; they now do it
inside the transaction. Nothing about repositories or specifications changes.

- "Commands must perform a single write" no longer holds. A command may write
  more than once, and its writes commit or roll back together.
- "The transaction boundary is invisible at the call site" now has a simple
  answer: it is the command.
- Pipeline behaviours are validation, logging and this transaction (ADR-0006).
- The behaviour is tested by dispatching a test-only command that writes and
  then fails, against real Postgres: no real use case can be made to fail
  between its writes over HTTP (ADR-0004).
