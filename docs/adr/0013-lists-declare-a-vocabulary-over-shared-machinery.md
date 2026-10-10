# ADR-0013: Lists declare a vocabulary over shared filter and sort machinery

## Status

Accepted and applied, in
[#108](https://github.com/alexp327/ambrosia/issues/108). Qualifies ADR-0007's
"the query belongs with its handler" for list queries.

## Context

The Reviews list filters and sorts on the server, with one query vocabulary
shared by the browser's URL and the API (ADR-0011). The Backlog (#101) needs
the same: stacked chips per field, a sort on every field, stale bookmarks that
still load, unknown parameters refused.

All of that was written for Reviews only, on both sides: the API's parsing,
validation and query in `ListReviews.cs`, and the browser's chips, editors,
sort control and URL handling in `features/reviews/`. A second list could
copy it or share it.

## Decision

Share it. Each list **declares a vocabulary**, its fields and sort keys, and
nothing else. The machinery that reads, refuses, applies and describes
the parameters is written once and knows no list.

- **API:** `Listing/` holds `ListVocabulary<T>`, filter kinds over a field
  selector (`ListFilters.Exact`, `Containing`, `Years`, `Dates`, `YesNo`), and
  the OpenAPI parameters, which it generates from the vocabulary. A filter that
  fits no kind, like Rating, is declared inline as a parse function.
- **Browser:** `listing/` holds the URL view, the chips, the editors for each
  field kind (`scale`, `text`, `contains`, `years`, `dates`, `flag`) and the
  sort control. A list's text fields get their options from a query hook the
  list supplies.
- A list's vocabulary sits in one place on each side: in the use-case file on
  the API (`ReviewList.Vocabulary` in `ListReviews.cs`), and in the feature's
  `view.ts` in the browser.

The specification stays in the use-case file, as ADR-0007 requires. It scopes
to the user, applies the vocabulary's narrowing and sort, and includes what
the rows need. The individual `Where`s and `OrderBy`s now live in the
vocabulary declaration beside it, not in the specification body. This is the
qualification of ADR-0007: for a list, the query is the specification plus
its vocabulary, and both are in the same file.

## Considered options

Copying the Reviews code for the Backlog would keep each list's query on one
screen. It was rejected because the two copies would drift: a wire-format fix
or a validation message would have to be made twice, and ADR-0011's single
vocabulary would become two vocabularies that happen to agree.

A specification shared across lists, growing flags per list, is what
`docs/standards.md` forbids, and was not considered further.

## Consequences

- A new list is a declaration: field kinds, labels, sort keys and messages.
  Neither side needs new parsing or chip code unless a field needs a new kind.
- A new kind is added to the shared machinery, on both sides, and serves
  every list.
- The wire format of each kind is defined once per side, and
  `features/reviews/view.test.ts` and the Reviews list HTTP tests cover it
  through Reviews. There is no separate test seam for the machinery (ADR-0004).
- Rating is a generic `scale` kind in the browser but an inline filter on the
  API. A second list with a scale would add a `ListFilters` kind for it then.
