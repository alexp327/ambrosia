# ADR-0002: Source MusicBrainz over the web API, behind an interface, not the database dump

Project metadata is fetched from the MusicBrainz web service API at the moment
a Review is created, and then **denormalised onto our own `projects` table**.
The app reads MusicBrainz at search time only; rendering any page never touches
it.

The alternative was importing the MusicBrainz database dump locally with a
weekly refresh job. We measured it: `mbdump.tar.bz2` is ~7 GB compressed
(2026-08-29) and expands well past 60 GB in Postgres, of which we need a
handful of tables — for an app that stores a few hundred rows. That is a
download, an ETL pipeline, a scheduled updater, and a Postgres instance orders
of magnitude larger than the actual data, all before shipping.

All MusicBrainz vocabulary is confined behind `IProjectCatalog`, which returns
our own `ProjectCandidate` shape. Swapping in a `LocalDumpCatalog` later is a
DI registration change and no schema migration. Cover art lives behind a
separate `ICoverArtSource` because the Cover Art Archive is a different service
with different failure modes.

## Consequences

- The MusicBrainz search endpoint is genuinely flaky (~1 in 4 requests
  returned HTTP 503 during evaluation). The API implementation must retry and
  cache responses. Search may occasionally fail; **review reading
  and editing must never depend on MusicBrainz being up**, which the
  denormalised copy guarantees.
- Requests must send a contact-bearing User-Agent and stay at ~1 req/sec.

## Amendment ([#182](https://github.com/alexp327/ambrosia/issues/182))

Measured again on 2026-12-25, 30 of 60 requests failed. The failures were 503s
that came back in about half a second asking for a retry after one second, in
runs of at most three. Three attempts in a row would have failed about 15% of
the time. Runs of four turned up later the same day: of 12 searches through the
finished client, all 12 answered, 4 of them only on the fifth attempt. These are
small samples.

- **A search answers or fails within 8 seconds**, counting every attempt and
  every wait. That is about as long as somebody watches "Searching…" before
  assuming it is stuck. Five failures fit with time to spare; a slow answer to
  the fifth attempt (the slowest seen took 2.4 seconds) may not, and is given up.
- **Up to five attempts, a steady second apart**, not exponential backoff: short
  runs reward another try soon, and a wait that doubles spends the limit on
  fewer of them. Pacing already provides the gap, so requests stay at one per
  second or slower.
- **Only the API retries.** The browser used to repeat the whole thing twice
  more, which put the worst case past 30 seconds. Now it shows the failure and
  offers "Try again".

The Cover Art Archive keeps its own three attempts with exponential backoff.
