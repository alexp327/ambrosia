# ADR-0009: The catalogue and cover art are separate seams, faked in every test

## Status

Accepted.

## Context

ADR-0002 decided that Project metadata is sourced from the MusicBrainz web API
behind an interface, and that cover art lives behind a second one. Building it
raised three questions that ADR could not settle on paper.

**Where the seam is tested.** ADR-0004 says application behaviour is tested only
through HTTP. Two things here are not application behaviour in that sense:
retrying and pacing are about requests the application *makes*, not ones it
answers, and neither is observable from outside.

**What the suite may talk to.** The search endpoint failed roughly one request
in four during evaluation. A suite that inherits that fails at random, and a
randomly failing suite destroys exactly the trust that makes unattended,
agent-authored changes safe to merge.

**How a Project comes into existence.** ADR-0005 anticipated this: "the moment
the catalogue spec adds a real creation path, `ProjectSeed` should go, and tests
should create Projects the way the application does."

## Decision

**Two interfaces, never one.** `IProjectCatalog` answers searches and lookups;
`ICoverArtSource` answers artwork. They are different services with different
failure modes, and a caller must be able to tell which one is down. Both return
`Result<T>`: an outage is frequent enough here to be part of the contract rather
than an exception, and the failures each may return are declared beside the
interface, so no caller needs to know which implementation it holds.

**Artwork failure is never a request failure.** Every caller of
`ICoverArtSource` treats a failure as "no art". A Project's artwork URL is
resolved once, when the Project is first saved, so no read ever waits on the
archive and a list renders from this application's own rows.

**Both are replaced in every test.** `AmbrosiaApiFactory` substitutes fakes
unconditionally, so a run cannot contact MusicBrainz even by accident. The
compose stack does the same by configuration — `Ambrosia__Catalog__Source` set
to `fixture` — which is what the browser journeys and the stack test run
against. Production is the only place the real implementations run.

**Outbound behaviour is tested against a stubbed transport.** A third seam,
below HTTP, narrow and named: the real `MusicBrainzCatalog` over an
`HttpMessageHandler` that never leaves the process. It covers what this
application does with requests it *makes* — retrying, pacing, identifying
itself, reusing a cached search — and the one judgment its implementation makes
about an answer, which is deciding that a tag several people voted for is a
genre and that "winter" is not. What is asserted is what a caller sees — a result, a
documented failure, a repeated search that costs no request — not which URL was
built or how the answer was parsed.

**`ProjectSeed` is gone.** A Project is created the way the application creates
one: by posting a Review of a candidate. Nothing inserts a Project with SQL any
more, and ADR-0005's carve-out for it has expired as it said it would.

## Consequences

- The seam is real or it is not, and the test of that is close to mechanical: no
  file outside `Catalog/` knows a MusicBrainz address, response field or status
  code.
  The identifier on a Project stays everywhere, because that is domain
  vocabulary and not an implementation detail (ADR-0001). Swapping in a local
  database dump later is a registration change, as ADR-0002 promised.
- The suite proves what this application does with an answer, and nothing about
  what MusicBrainz answers. That is the right split — the second is not ours to
  test — but it means a change in MusicBrainz's response shape is caught by
  running the app, not by CI.
- The fixture catalogue is a third implementation to keep working. It is worth
  it: it is what lets the browser journeys cover the full new-review flow,
  including the case where saving creates a Project that did not exist.
- Widening the stubbed-transport seam beyond outbound behaviour and that one
  judgment needs its own ADR, for the reason ADR-0004's amendment gives: without a cap, the cheap seam
  becomes the default and real coverage rots.

## Amendment (ADR-0017)

The stubbed transport is widened for telemetry tests only. A test that needs
the catalogue's call traced keeps the real catalogue client and its real socket
handler, whose connections are in-memory pipes to a `StubTransport`. Nothing is
dialled, so no test can contact MusicBrainz. What the catalogue does with an
answer is still tested only in its own tests.

## Amendment ([#182](https://github.com/alexp327/ambrosia/issues/182))

The catalogue now makes a second judgment about an answer: which candidate comes
first. MusicBrainz ranks tributes and namesakes as highly as the album somebody
meant, so its results are re-ordered here, and what was typed is escaped into a
query that has syntax of its own. Neither can be seen through HTTP, where the
catalogue is a fake. The stubbed-transport seam is widened to cover two things:

- **Search ranking**, asserted as the order of the results for a canned answer.
- **Query escaping and the fallback to a title search**, the one place a test
  may assert on what was sent. A mistake there is an error or an empty answer
  from MusicBrainz, which a stub can't produce.

The rest of the URL, and how an answer is parsed, are still not asserted. How
well the real service ranks is checked by hand, because its data changes.
