# ADR-0012: Redux is a Backlog Entry, not a Review flag

## Status

Accepted. Replaces the `needs_redux_review` flag on Review and the Redux Queue
("Crate") derived from it.

## Context

The app needs a Backlog: Projects to listen to and review, found through search
and added before anyone has reviewed them. Marking a reviewed Project for a
Redux Review was a boolean on Review, and the Redux Queue was the Reviews
with it set, ordered by date reviewed.

Holding never-reviewed Projects too gave three options: keep the flag and union
it with a new to-listen table, let a Review exist without a rating to stand
for "queued", or move both into one table of Backlog Entries.

## Decision

One `backlog_entries` table: user, Project, date added, optional Recommender,
unique per user per Project. Marking a reviewed Project for redux adds a
Backlog Entry. The flag column is dropped and Review knows nothing about the
Backlog.

Adding a search result to the Backlog copies the Candidate into a Project row
right then, so a Project no longer needs a Review to exist.

## Consequences

- The Backlog is filtered, sorted and randomised over one table, with one
  query vocabulary (ADR-0011), instead of two shapes stitched together.
- "Date added" is a real value. The Redux Queue used date reviewed as a
  stand-in.
- A Review is always a judgment. No rating-less Reviews.
- A Project can exist with no Review and no Backlog Entry (an entry removed
  before being reviewed). These rows are kept and reused if the Project is
  added again.
- "In Backlog" on the Reviews list is a join, not a column.
- Existing flags are not migrated.
