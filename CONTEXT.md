# Ambrosia — Domain Context

A personal music review app. Replaces a spreadsheet.

## Glossary

### Project

A released body of recorded music: an album, EP, mixtape, or single. The unit a
person reviews.

Facts about a Project are **sourced**, never authored by the user: artist,
title, type, year, release date, genre. The system of record is MusicBrainz
(a Project corresponds to a MusicBrainz **release-group**).

Every Project has a MusicBrainz ID. A work MusicBrainz does not know about
cannot be a Project, and therefore cannot be reviewed. This is a deliberate
constraint: it keeps identity unambiguous and makes cover art and future
re-sourcing trivial.

A Project exists independently of whether anyone has reviewed it.

**Type** is stored as MusicBrainz supplies it — a primary type plus zero or
more secondary types — not as a single collapsed value. The single type a
person sees ("Mixtape") is derived from both.

- **Not** "Release". In MusicBrainz, a *release* is a specific edition of a
  release-group (the 2022 CD vs the 2023 vinyl repress). We review the work,
  not the pressing.
- **Not** a track or recording. Ambrosia has no track-level entity.

### Candidate

A release-group the **catalogue** offered in answer to a search, in this
application's own shape. Not yet a Project: it becomes one — a row this
application owns — at the moment a reviewer saves a Review of it, and its
facts are copied across then and never re-fetched.

The **catalogue** is whatever answers searches. Today it is the MusicBrainz web
API; the word exists so that nothing outside one folder has to say so.

### Review

One person's recorded judgment of a Project. Authored entirely by the user:
rating, notes, highlights, date reviewed, and the flags below.

A Review belongs to exactly one Project and exactly one user. A user has at
most one Review per Project: revisiting a Project revises that Review rather
than adding another. Rating history is not retained.

- **Rating**: integer, 1-10 inclusive.
- **Highlights**: free text. Standout tracks, written prose-style. Not a
  structured relation to track entities.
- **Recommender**: free text — where the Project came from. Usually a person's
  name, but real values also include an occasion and "new release". Not a
  reference to a user or friend entity.
- **Owned Physically**: whether the user owns the Project in any physical
  format. Yes or no; the format itself is not recorded.
  _Avoid_: owns vinyl, on vinyl

### Redux Review

A flag on a Review marking that the user intends to revisit the Project later.
It is an intention to relisten, not a second Review — acting on it revises the
existing Review in place.

### Redux Queue

The set of a user's Reviews flagged for a Redux Review, longest-since-reviewed
first. Derived from the flag; not stored separately. Shown on screen as
"Crate". That is a label only, not a second term.

_Avoid_: Crate (in code and conversation), backlog, relisten list

## Deliberately absent

Concepts that are **not** in the model, and the reason:

- **Track / Recording** — no track-level reviews. Highlights are prose.
- **Review history / rating over time** — a Review is revised in place. Past
  ratings are not kept.
- **Friend / Recommender entity** — Recommender is text. Social features are
  post-MVP and must not shape the current model.
- **Recommendation** — the second spreadsheet tab. Post-MVP, will become its
  own entity. Until then the `recommender` text field on Review carries it.
- **Format / Wishlist** — Owned Physically is one yes/no. Which format, and
  wanting a copy, are not tracked.
- **Tag / Playlist** — cut. Genre belongs to Project, sourced from MusicBrainz.
