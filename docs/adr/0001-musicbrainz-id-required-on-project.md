# ADR-0001: Every Project must have a MusicBrainz ID

A Project's identity is its MusicBrainz release-group MBID: the column is
non-nullable and uniquely indexed. Music MusicBrainz does not know about
cannot be reviewed in Ambrosia at all.

We considered making the MBID nullable so that unmatched or not-yet-catalogued
music could still be reviewed with hand-typed metadata. We rejected it: a
nullable identity means two code paths everywhere (sourced vs. authored
Projects), duplicate Projects for the same work, and a manual-entry UI — all
before the app has shipped once. Requiring the MBID buys unambiguous identity,
trivial Cover Art Archive lookups (CAA is keyed by MBID), and a future
re-sourcing job that is a simple join.

## Consequences

- The spreadsheet importer will fail to match some rows. Those reviews are
  dropped and inserted by hand later. This is accepted.
- Reviewing something on release day may not be possible until MusicBrainz
  catalogues it.
- Relaxing this later is cheap (drop a NOT NULL); tightening it later would
  not have been. We chose the direction that stays reversible.
