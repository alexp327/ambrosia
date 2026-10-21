# Ambrosia — Domain Context

A personal music review app. Replaces a spreadsheet.

## Glossary

### User

A person signed in to Ambrosia. Owns their Reviews and their Backlog, and
nothing else: a User cannot see another User's Reviews or Backlog. Projects
are shared — every User reviews the same Project, not a copy of it.

Becoming a User is by invitation only.

_Avoid_: reviewer, account, member, person

### Project

A released body of recorded music: an album, EP, mixtape, or single. The unit a
User reviews.

Facts about a Project are **sourced**, never authored by a User: artist,
title, type, year, release date, genre. The system of record is MusicBrainz
(a Project corresponds to a MusicBrainz **release-group**).

Every Project has a MusicBrainz ID. A work MusicBrainz does not know about
cannot be a Project, and therefore cannot be reviewed. This is a deliberate
constraint: it keeps identity unambiguous and makes cover art and future
re-sourcing trivial.

A Project exists independently of whether anyone has reviewed it.

**Type** is stored as MusicBrainz supplies it — a primary type plus zero or
more secondary types — not as a single collapsed value. The single type a
User sees ("Mixtape") is derived from both.

- **Not** "Release". In MusicBrainz, a *release* is a specific edition of a
  release-group (the 2022 CD vs the 2023 vinyl repress). We review the work,
  not the pressing.
- **Not** a track or recording. Ambrosia has no track-level entity.

### Candidate

A release-group the **catalogue** offered in answer to a search, in this
application's own shape. Not yet a Project: it becomes one — a row this
application owns — at the moment a User saves a Review of it or adds it to
the Backlog, and its facts are copied across then and never re-fetched.

The **catalogue** is whatever answers searches. Today it is the MusicBrainz web
API; the word exists so that nothing outside one folder has to say so.

### Review

One User's recorded judgment of a Project. Authored entirely by that User:
rating, notes, highlights, date reviewed, and the flags below.

A Review belongs to exactly one Project and exactly one User. A User has at
most one Review per Project: revisiting a Project revises that Review rather
than adding another. Rating history is not retained.

- **Rating**: integer, 1-10 inclusive.
- **Highlights**: free text. Standout tracks, written prose-style. Not a
  structured relation to track entities.
- **Recommender**: free text — where the Project came from. Usually a person's
  name, but real values also include an occasion and "new release". Not a
  reference to a User or friend entity.
- **Date Recommended**: optionally, the day (no time) the Recommender
  suggested the Project, as on a Backlog Entry. It is not the date reviewed,
  though it can be the same day. It cannot be in the future.
- **Owned Physically**: whether the User owns the Project in any physical
  format. Yes or no; the format itself is not recorded.
  _Avoid_: owns vinyl, on vinyl

### Backlog

The Projects a User intends to listen to and review — new ones never reviewed,
and ones already reviewed that they want to revisit. One list; the two are not
told apart. A Project is either in a User's Backlog or not: at most one
Backlog Entry per User per Project.

Leaving the Backlog is always the User's choice. Saving a Review of a
backlogged Project — first or revised — asks, before saving, whether to remove
it. An entry is never removed silently.

_Avoid_: Crate, queue, Redux Queue, to-listen list

### Backlog Entry

One Project in one User's Backlog. Records when it was added and, optionally,
its Recommender — known at the time it is backlogged, often long before the
Review. Writing the first Review of a backlogged Project carries the
Recommender and the Date Recommended into it. Only the first: revising a
Review (a Redux Review) never takes either from the Backlog.

- **Priority**: yes or no, whether the User most wants to hear it. A priority
  entry is listed first in the Backlog's default order, "Priority first", then
  oldest added; no other order puts it anywhere in particular. It belongs to
  the entry alone: it is not carried into a Review, and an entry removed and
  added again starts not priority.
- **Date Recommended**: optionally, the day (no time) the Recommender
  suggested the Project. It is not **Date Added**, the moment the entry went
  into the Backlog, which Ambrosia sets and a User never does, though the two
  are often the same day; nothing orders one against the other. It cannot be
  in the future, and is never filled in unless the User gives it.

A backlogged Project need not have a Review.

### Redux Review

Revising an existing Review after relistening, prompted by the Project being
in the Backlog. Not a second Review, and not a flag: "marking for redux" means
adding an already-reviewed Project to the Backlog.

## Deliberately absent

Concepts that are **not** in the model, and the reason:

- **Track / Recording** — no track-level reviews. Highlights are prose.
- **Review history / rating over time** — a Review is revised in place. Past
  ratings are not kept.
- **Friend / Recommender entity** — Recommender is text. Users are isolated;
  social features are post-MVP and must not shape the current model.
- **Recommendation** — the second spreadsheet tab. Post-MVP, will become its
  own entity. Until then the `recommender` text field on Review carries it.
- **Format / Wishlist** — Owned Physically is one yes/no. Which format, and
  wanting a copy, are not tracked.
- **Tag / Playlist** — cut. Genre belongs to Project, sourced from MusicBrainz.
