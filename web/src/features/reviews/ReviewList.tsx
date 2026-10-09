import { useNavigate, useSearchParams } from "react-router";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { FilterChips } from "./FilterChips";
import { useReviews } from "./queries";
import { ReviewRow } from "./ReviewRow";
import { SearchToggle } from "./SearchToggle";
import { SortControl } from "./SortControl";
import { activeChips, apiQuery, readView, rowDetail, writeView, type ListView } from "./view";

/**
 * Every Review on one page, narrowed by the chips and the search in the URL
 * and ordered by its sort, most recently reviewed first unless it says
 * otherwise. All of it is applied by the API (ADR-0011), and nothing is
 * filtered here; the URL is the only copy of the view, so reload, back and a
 * bookmark all keep it.
 */
export function ReviewList() {
  const [searchParams] = useSearchParams();
  const navigate = useNavigate();
  const view = readView(searchParams);
  const { data: reviews, error } = useReviews(apiQuery(view));
  // Unfiltered, for the total. The footer makes the same request, so it costs
  // nothing extra.
  const { data: everything } = useReviews();

  // A new history entry per change, so back steps through the views. Except
  // the search, which changes every time typing pauses: back steps past it.
  const changeView = (next: ListView, { replace = false } = {}) =>
    navigate({ search: writeView(next) }, { replace });
  const filtering = activeChips(view).length > 0;
  const narrowed = filtering || view.search !== undefined;

  if (error !== null) {
    return (
      <Alert variant="destructive">
        <AlertTitle>Could not load your reviews</AlertTitle>
        <AlertDescription>{error.message}</AlertDescription>
      </Alert>
    );
  }
  if (reviews === undefined) return <p className="m-0">Loading…</p>;

  return (
    <>
      {/* The marquee above says where this is; the heading is for the outline. */}
      <h1 className="sr-only">Reviews</h1>
      {everything?.length === 0 && (
        <p className="m-0 mb-3">The shelf is bare. Drop the needle on something.</p>
      )}
      {/* Search and sort on a line of their own, so a long row of chips scrolls without them. */}
      <div className="mb-3 flex flex-col gap-2">
        <FilterChips chips={view.chips} onChange={(chips) => changeView({ ...view, chips })} />
        <div className="flex items-center gap-2">
          <SearchToggle
            search={view.search ?? ""}
            onChange={(search) => changeView({ ...view, search }, { replace: true })}
          />
          <SortControl sort={view.sort} onChange={(sort) => changeView({ ...view, sort })} />
        </div>
      </div>
      {narrowed && everything !== undefined && (
        <p className="m-0 mb-1 text-sm text-muted-foreground" aria-live="polite">
          {reviews.length} of {everything.length} {everything.length === 1 ? "Review" : "Reviews"}
        </p>
      )}
      {everything !== undefined && everything.length > 0 && reviews.length === 0 && (
        <div className="my-8 flex flex-col items-center gap-3 text-center">
          <p className="m-0 font-display text-2xl tracking-wide">Nothing in the stacks fits that.</p>
          {filtering ? (
            <Button type="button" variant="outline" onClick={() => changeView({ ...view, chips: [] })}>
              Clear filters
            </Button>
          ) : (
            <p className="m-0 text-muted-foreground">Nothing on the shelf matches “{view.search}”.</p>
          )}
        </div>
      )}
      <ul className="divide-y divide-border">
        {reviews.map((review) => (
          <li key={review.id}>
            <ReviewRow review={review} detail={rowDetail(review, view.sort)} />
          </li>
        ))}
      </ul>
    </>
  );
}
