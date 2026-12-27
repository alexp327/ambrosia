# Coding standards

How code in this repo is written. The *why* lives in `docs/adr/`; this document
is the day-to-day reference.

The driving principle is **navigability**. These patterns are here so that
finding code is a matter of pattern rather than search. That makes consistency
the whole point: a rule applied to four of five endpoints is worse than no rule
at all, because it teaches you to search anyway.

## Backend

### Layout

```
Ambrosia.Api/
├── Features/<Feature>/   one file per use case, plus one endpoint file
├── Models/               entities and pure domain derivations, no EF Core
├── Abstractions/         repository and outbound interfaces, the current User,
│                         Result, Error
├── Repositories/         concrete repositories, shared across slices
├── Listing/              filter, sort and paging machinery every list shares; a list
│                         declares its own fields in its use-case file
├── Catalog/              the outbound services, and the only files that know
│                         MusicBrainz exists
├── Validation/           shape rules for a field more than one feature takes;
│                         a feature's own rules stay in its use-case files
├── Data/                 DbContext, entity configurations, migrations, fixtures
├── Dispatch/             dispatcher and pipeline behaviours
├── Startup/
└── Configuration/
```

`Models/` and `Abstractions/` depend on nothing outward. Everything else may
depend on them.

### One file per use case

A use case's file is named for the use case — `CreateReview.cs`, not
`ReviewCommands.cs` — and holds its request record, its specification, its
handler, its response record and its validator. Everything the use case touches
is on one screen.

The feature's endpoint file maps its routes and is called explicitly from
`Program.cs`. Handlers are found by assembly scan; endpoints never are, because
the HTTP surface must be readable without running the app.

Two things sit beside the use cases rather than inside one, and nothing else
may: a **response record every use case of the feature returns**
(`ReviewResponse`, `ProjectResponse`), and the **errors more than one of them
returns** (`ReviewErrors`). Four copies of a response record are four places for
the contract to drift. A response record used by exactly one use case belongs in
that use case's file.

### Dispatch

Commands and queries both go through the dispatcher, with the same shape. There
is no "this one's simple enough to do inline" — that exception is the thing
these rules exist to prevent.

Pipeline behaviours are **validation, logging and the command's transaction,
and nothing else**. Unhandled
exceptions belong to ASP.NET's exception handler; do not add a behaviour that
also maps throws to responses.

### Outbound services

Everything outside this application is behind an interface in `Abstractions/`
and implemented in `Catalog/`, which — with its options in `Configuration/` — is
the only place that knows their addresses, their JSON or their status codes. The
MusicBrainz *identifier* is domain vocabulary and stays (ADR-0001); everything
else about MusicBrainz does not leave those files. Metadata and artwork are two
interfaces, never one: they fail independently and a caller has to be able to
tell which is down.

Outbound calls happen at search time only. Nothing that renders a page may make
one — that is what keeps reviews readable through an outage — and retries,
backoff and pacing are `DelegatingHandler`s on the client rather than something
an implementation calls, so none can forget them. ADR-0002, ADR-0009.

### Data access

Handlers never touch `AmbrosiaDbContext`. Reads and writes go through
`IReviewRepository` / `IProjectRepository`, built on `Ardalis.Specification`.

- Repositories return **entities**. Handlers map to response records in memory.
- **Projection specifications are forbidden.** No `ISpecification<T, TResult>`.
- Specifications are declared **in the use-case file** that uses them — one
  per use case, even where two would read alike. A specification shared across
  slices grows flags to serve them, and its query stops being on one screen.
- **Every command is one transaction.** Repository methods still commit on
  call, but inside a transaction the pipeline opens around the command and
  commits only on success, so a command with two writes keeps both or neither.
  See ADR-0007.
- A repository method beyond the Ardalis base set is a smell. Reach for a
  specification first.
- Code that runs outside dispatch — the request middleware that resolves the
  current User, and the migrate and seed entrypoints — uses `AmbrosiaDbContext`
  directly, as does the pipeline's `TransactionBehaviour`, which opens the
  command's transaction on it. Finding or making a User for a Clerk ID is `UserProvisioning`, and
  both sign-in and the seed go through it.

### Domain model

Entities are not property bags. Rules that must always hold live in the entity:
private setters, and a static factory returning `Result<T>` where construction
can fail. EF materialises through private setters, which it supports natively.

EF mapping lives in one `IEntityTypeConfiguration<T>` per entity under `Data/`.
Nothing in `Models/` references EF Core.

Pure derivations over domain data — `DisplayType`, for instance — belong in
`Models/`, not in the feature that happens to render them.

### Errors

Handlers return `Result<T>` and never reference HTTP types. Expected failure is
a returned `Error`; exceptions are for the unexpected.

`Error` carries a type, a code, a message and an optional payload. Use the
payload when the caller needs data to recover — the duplicate-review conflict
returns the existing Review's id so the reviewer can be taken there. One
extension method maps a failed result to ProblemDetails.

Validation splits by kind:

| Kind | Example | Where |
|---|---|---|
| Shape | Is a rating supplied? | FluentValidation, in the pipeline |
| Invariant | Is the rating 1–10? | The entity, in `Models/` |
| Requires I/O | Does the Project exist? | The handler |

**Async validators that hit the database are forbidden.** They are a second,
invisible handler, and they cannot return the data a recovery path needs.

### C# style

- File-scoped namespaces. `sealed` by default. Records for DTOs.
- `required` for data that is sourced rather than authored.
- `CancellationToken` on every async method, passed all the way down.
- Nullable reference types on. Warnings are errors.
- XML doc comments explain **why**, not what. The existing codebase does this
  well; match it. A comment restating the method name is noise, a comment
  explaining why `FirstReleaseDate` is a string is worth its lines.
- Shared settings live in `Directory.Build.props`; style lives in
  `.editorconfig`. Both are checked in.

### API contract

Endpoints declare their success schema with `.Produces<T>()`. Errors are
uniform ProblemDetails and are not declared per endpoint.

`api/Ambrosia.Api/openapi.json` is generated at build and committed. The app
writes it itself, from the routes it mapped, under `--write-openapi`. CI fails
if it is stale — a contract that is not diffable is a contract that drifts.

## Frontend

### Layout

```
web/src/
├── features/<feature>/   components, hooks and pure helpers for one feature
├── chrome/               what every screen shares: the navigation, header, footer,
│                         page title and save bar, and the sign-in session
│                         around them
├── listing/              search, filter chips, sort, pager and URL view every list shares; a
│                         list declares its own fields in its feature
├── components/           controls more than one feature uses
├── components/ui/        shadcn components, added by its CLI and then owned
│                         here: edit them to fit the theme rather than wrapping
├── lib/                  API client, generated types, shared utilities
└── main.tsx, App.tsx
```

The `features/` segment mirrors the API's `Features/`, so both halves of a
change are found the same way.

### Data fetching

TanStack Query, all of it. Every read is a `useQuery`; every write is a
`useMutation` that invalidates the queries it affects. Query keys are defined
in a per-feature factory object, never assembled inline at a call site.

There is no hand-rolled fetching hook. Optimistic updates are deliberately not
used — a rollback path is not worth maintaining for an app whose Users each
edit only their own library.

### Types

Response types are **generated** from `openapi.json` into `src/lib/api-types.ts`
by `npm run generate:types`, and committed. Do not hand-write a type that
mirrors a C# record; a renamed property should break the build, not surface as
`undefined` at runtime. CI fails if the generated file is stale.

The ProblemDetails error shape is the exception: written by hand exactly once,
because it is identical for every endpoint.

### Styling

Tailwind v4 and shadcn (Radix primitives), nothing else. No hand-written
stylesheet rules beyond the theme tokens. If a shadcn component exists for a
control, use it instead of a native element or a bespoke one.

After `shadcn add`, change the component's `import { cn } from "cn"` to
`@/lib/utils` and drop the `cn` dependency the CLI adds to `package.json`. The
registry ships it that way and the CLI doesn't rewrite it; lint fails until you
do.

Design tokens live once, as CSS variables in the Tailwind theme. There is one
theme, and it is dark: no `.dark` variant, no toggle (ADR-0010). Orange
(`primary`) is for the main action, what is current or switched on, ratings,
the marks "Already reviewed", "In Backlog" and "Priority", and focus; a chart
is grey (`chart`), but for the ratings that are orange everywhere, 9 and 10;
`destructive` is for deleting and for errors. Everything else is a grey, so the
album art is the colour on the page.

Phone first. Desktop is supported, but it comes second.

Anything to press is at least 44px each way, drawn or not: a smaller control
grows its tap area with a pseudo-element. The one exception is a chart's
columns, which may be narrower because they are tall: ten ratings or twelve
months don't fit across a phone otherwise. Keyboard focus has one ring, set in
`index.css`; a component only restates it to move it, and a text field turns
its own border instead.

Something docked to the edge of the screen covers nothing: `App` leaves room
for the navigation and for a form's `SaveBar`, and the two are never docked to
the same edge at once.

Every animation has a `prefers-reduced-motion` fallback, a fade or nothing.
Text and controls meet WCAG AA contrast.

Copy: plain, in normal case. Buttons and form labels most of all ("Save",
"Delete", "Rating"), because those are what a reader scans and what tests
select by. An empty state says what is missing and what to do about it. On a
Review's page a field with nothing in it is left out rather than shown as empty.

## Testing

The rules and their reasoning are in ADR-0004 (as amended), ADR-0005 and ADR-0017. In
short, by seam:

| Seam | What it covers |
|---|---|
| HTTP, in-process, real Postgres | **Primary.** Every endpoint's behaviour. |
| Handler with faked repository | Only handlers with ≥2 branches. |
| Playwright vs. compose stack | Full journeys through Caddy, signed in with Clerk. |
| Vitest on pure modules | Frontend derivations only. |
| Dispatcher with a test-only command, real Postgres | The command transaction only. ADR-0004. |
| Stubbed `HttpMessageHandler` | Only outbound behaviour (retry, pacing, identification, caching), which tags count as genres, the order of search results, and query escaping. ADR-0009. |
| In-memory OTel exporters, via HTTP | What leaves the process in spans, logs and metrics. ADR-0017. |
| Stubbed `HttpMessageHandler` under a real `SocketsHttpHandler` (`InMemoryWire`) | Telemetry tests only: the catalogue call traced inside a request. ADR-0017. |

A good test asserts externally observable behaviour: a status code, a response
body, what a reviewer sees. It does not assert that a handler was called, that
a specification was constructed, or that a repository method ran.

The handler seam's two-branch cap is a rule, not a guideline. Without it, fakes
replace Postgres and real coverage rots.

No component tests. Assertions about markup change whenever the UI does, and
Playwright already proves the screen works.

The catalogue and cover art are replaced with fakes in every API test and with
the fixture implementations in every stack, so nothing in CI can contact
MusicBrainz. A suite that depends on a service failing one call in four is a
suite that fails at random.

Playwright specs run against seeded fixture data and must not assume an empty
database. Deploys never seed, so each script seeds its stack with
`--seed-fixtures` once it is up. `scripts/test-stack.sh` runs them against the
stack it already has up, before the assertions that deliberately break it, so CI
boots the compose stack once. Image publishing is gated on that job.
`scripts/test-e2e.sh` can also boot a stack of its own, for running the journeys
alone.
