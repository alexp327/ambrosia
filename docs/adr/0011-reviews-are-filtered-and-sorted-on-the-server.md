# ADR-0011: Reviews are filtered and sorted on the server

## Status

Accepted. Reverses the "filtered in the browser" note on `ListReviews`.
Amended by ADR-0015: lists are always paged.

## Context

The Reviews list is getting stacked filters (one per field, is / is not) and a
sort on every field. The list endpoint already sends every Review unpaged, and
at a few hundred Reviews the browser could filter that list without trouble.

## Decision

The list endpoint takes filters and a sort in its query string and applies them
in the query. With no parameters it still returns every Review, so the footer
goes on using it unchanged. There is still no paging: every match comes back.

The query string has one vocabulary. The browser's URL and the API request use
the same parameters, so a bookmark of the list is a request to the API.

The filtering rules live in one place, and the query planner does the work, so
paging can be added later without moving them again. Keeping them in the
browser would mean rewriting every rule in C# on the day paging arrives.

## Consequences

- Display type is derived, not stored (see `DisplayType`). Filtering and sorting
  on it repeat the Mixtape rule as a query expression. That expression and
  `DisplayType.For` must agree.
- The Artist, Recommender and Type pickers can no longer read their options off
  a list the browser holds. A separate endpoint returns the distinct values
  across all of the user's Reviews.
- A filter that is toggled off is shown and kept in the URL, but it is never
  sent to the API.
- Free-text search (`q`) is one more parameter. Nothing is filtered in the
  browser.
- An API request with a parameter it doesn't understand gets a validation
  error (ADR-0008). The browser drops chips it can't parse before sending, so a
  stale bookmark doesn't break the page.

## Amendment ([#101](https://github.com/alexp327/ambrosia/issues/101), ADR-0012)

As first written, the Crate count and the Redux Queue also read the unfiltered
Reviews list. Both read a Review flag that no longer exists: marking for redux
is a Backlog Entry, and the count beside the Reviews total is the Backlog's,
read from the Backlog list. The Backlog list follows this decision too: one
query vocabulary, applied on the server.

## Amendment ([#146](https://github.com/alexp327/ambrosia/issues/146), ADR-0015)

"With no parameters it still returns every Review" and "there is still no
paging" no longer hold. Every list request names a page and a size, and the
response is one page plus the total of every match. Nothing reads the whole
list any more, the footer included: its stats line is gone. The one vocabulary
stands, and `page` and `size` are part of it. ADR-0015 records why.
