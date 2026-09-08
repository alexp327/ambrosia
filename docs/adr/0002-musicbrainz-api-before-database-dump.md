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
  returned HTTP 503 during evaluation). The API implementation must retry with
  backoff and cache responses. Search may occasionally fail; **review reading
  and editing must never depend on MusicBrainz being up**, which the
  denormalised copy guarantees.
- Requests must send a contact-bearing User-Agent and stay at ~1 req/sec.
