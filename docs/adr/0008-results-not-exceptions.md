# ADR-0008: Handlers return Result, and never throw for expected failure

## Status

Accepted and applied, in
[#25](https://github.com/alexp327/ambrosia/issues/25).

## Context

Endpoints currently return `Results.NotFound()`, `Results.Conflict(...)` and
`Results.ValidationProblem(...)` inline. Moving that logic into handlers
(ADR-0006) requires deciding how a handler reports failure, because a handler
that references `IResult` knows about HTTP and cannot be tested without a web
host.

## Decision

Handlers return `Result<T>`. A failure carries an `Error` record: a type
(not-found, validation, conflict, unexpected), a code, a message, and an
**optional payload**. One extension method maps a failed result to an RFC 7807
ProblemDetails response. Handlers never reference HTTP types.

Expected failure is a returned value. Exceptions are for the unexpected, and
ASP.NET's exception handler owns them.

Validation splits three ways by kind, not by convenience: **shape** validation
(is a rating supplied at all) runs as a FluentValidation validator in the
pipeline; **invariants** (a rating is 1–10) live in `Models/`, enforced by the
entity itself; **rules requiring I/O** (does the Project exist, has this user
already reviewed it) live in the handler. Async validators that touch the
database are forbidden — they are a second, invisible handler.

## Considered options

**Domain exceptions mapped by middleware** is less machinery and was rejected
because of one concrete case: reviewing a Project twice returns the existing
Review's id, so the reviewer is taken to their Review rather than a dead end.
That is a failure carrying data, and an exception hierarchy rich enough to
carry it is no simpler than `Result<T>`. It is also control flow, and throwing
for control flow makes handler tests catch rather than assert.

**Handlers returning `IResult`** is the least ceremony and abandons the
layering that ADR-0006 exists to establish.

**A closed hierarchy of error records** matched by pattern is more type-safe
than one record with a type discriminator, and was rejected as ceremony for
four error kinds.

## Consequences

- The rating 1–10 rule stops being written three times. It moves into `Review`
  and the endpoint guard is deleted. The database check constraint stays, as
  the backstop for anything that writes the table outside the app.
- Every endpoint gains a mapping call at the end. The mapping is mechanical and
  identical everywhere, so it is a decision once rather than per endpoint.
- Because errors are uniform ProblemDetails, the generated TypeScript client
  needs the error shape written by hand exactly once rather than generated per
  endpoint.
