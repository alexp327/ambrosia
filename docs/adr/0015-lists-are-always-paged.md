# ADR-0015: Lists are always paged

## Status

Accepted, in [#146](https://github.com/alexp327/ambrosia/issues/146). Applied
to the Reviews list in [#151](https://github.com/alexp327/ambrosia/issues/151)
and to the Backlog in [#152](https://github.com/alexp327/ambrosia/issues/152).
Reverses ADR-0011's "no paging", and the Backlog's "unpaged" rationale.
Amended in [#187](https://github.com/alexp327/ambrosia/issues/187): there is a
stats endpoint, for the Stats page.

## Context

The Reviews list and the Backlog each came back whole, every match in one
response, and the browser rendered every row. Past a few hundred Reviews, and
with the Backlog grown by the spreadsheet import, that is a large payload and
a slow render on every visit and every filter change, and a long scroll with no
sense of where you are.

ADR-0011 put filtering and sorting on the server so paging could be added
without moving the rules again. But several screens leaned on the whole-list
response, so it could not simply be cut into pages:

- the footer counted and averaged every Review and counted the Backlog;
- Search marked backlogged results against the whole Backlog;
- writing a Review looked its Project up in the whole Backlog for the
  Recommender;
- the Backlog's chips took their options from the rows it held;
- Random picked from whatever rows the browser held;
- the Reviews search box filtered in the browser.

## Decision

**Paging is mandatory.** A list request names `page` (a whole number from 1)
and `size` (25, 100 or 500). Missing or invalid values are a validation error
(ADR-0008), keyed by the parameter. There is no unpaged form.

Opt-in paging was rejected. An unpaged form is the one every caller reaches for
first, and each such caller is another screen that silently grows with the
data. Making it impossible keeps whole-list reads from creeping back.

**One envelope.** Every list returns `{ items, total }`. `total` counts every
match of the filters and search, whatever the page. A page past the end is
empty, with the real `total`, so a caller can work out the last page.

**A fixed size set.** 25, 100 and 500 are the sizes the browser offers, so they
are the only ones the API takes. A free size would be one more thing to
validate and cache for no reader's benefit.

**Shared machinery** (ADR-0013). The API's `ListVocabulary` reads, refuses and
applies `page` and `size`, describes them in the contract, and ends every sort
with the row's id, so the order is total and no row repeats or goes missing
between pages. One specification gives both the page and the total, because
counting ignores the page. The browser's URL view reads and writes `page` and
`size`, and `ListPager` renders the pages, the size picker and the range label.
Every list is paged; there is no flag to declare it. In the browser each list
names only where it remembers its size.

**One vocabulary** (ADR-0011). The URL and the API use the same names. The URL
leaves out page 1 and size 100, but the API is always sent both. The size is the
URL's, else the list's remembered size in localStorage, else 100. Changing the
filters, search, sort or size goes back to page 1. A page or size the URL can't
parse is dropped, as a stale chip is.

**Callers moved off whole-list reads.**

- The Reviews search box searches on the server, as `q`.
- Search results carry their own Backlog Entry, which marks them and pre-fills
  the Review form.
- The Backlog's chips read a picker-values endpoint, as the Reviews list's do.
- Random picks on the server, from the whole filtered Backlog.
- The footer's stats line is gone, with no stats endpoint in its place.

Offset paging over a total order is enough at this scale. Cursors were not
considered further.

## Consequences

- Nothing outside the two list pages reads a list. A new screen that needs a
  fact about a list gets an endpoint for that fact.
- The list pages show the filtered total only ("42 Reviews"). There is no
  unfiltered "x of y", since that would be a second request for every view.
- Each list's order ends with its id. A sort that already ends with something
  unique pays for one more comparison.
- Each list remembers its own page size, under its own localStorage key, so
  the Reviews list and the Backlog can be read at different sizes.

## Amendment ([#187](https://github.com/alexp327/ambrosia/issues/187))

"With no stats endpoint in its place" no longer holds. The footer's line has
not come back, but the Stats page needs facts about the whole Reviews list, so
by this ADR's own rule it gets an endpoint for them: `GET /api/stats`, for all
time or one `year`, in one response.

It reads the User's Reviews through the repository and adds them up in memory,
as the picker values do, so ADR-0007 stands: no projection specification and no
new repository method. That is a whole-list read on the server, which is not
what this ADR rules out. What crosses the wire is the sums, and it grows with
the number of names ranked rather than with the Reviews.

Almost every number on the page opens the Reviews list filtered to it, so the
endpoint counts as the list's filters match: names exactly as stored, a year or
month as its first to last day, a decade as its years. A test holds the two to
the same totals.
