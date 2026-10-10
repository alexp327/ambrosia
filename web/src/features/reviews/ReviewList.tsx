import { useMemo, useState } from "react";
import { useNavigate, useSearchParams } from "react-router";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { matchesText } from "../../lib/matches";
import { FilterChips } from "../../listing/FilterChips";
import { SortControl } from "../../listing/SortControl";
import { activeChips } from "../../listing/view";
import { usePickerValues, useReviews } from "./queries";
import { ReviewRow } from "./ReviewRow";
import { apiQuery, readView, reviewList, rowDetail, writeView, type ListView } from "./view";

/**
 * The values the Artist, Recommender and Type chips offer, keyed by their
 * fields, from every Review.
 */
function useTextOptions() {
  const { data, error } = usePickerValues();
  return {
    data: data && { artist: data.artists, recommender: data.recommenders, type: data.types },
    error,
  };
}

const filterable = { ...reviewList, useTextOptions };

/**
 * Every Review on one page, narrowed by the chips in the URL and ordered by
 * its sort, most recently reviewed first unless it says otherwise. Both are
 * applied by the API (ADR-0011); the URL is the only copy of them, so reload,
 * back and a bookmark all keep the view.
 *
 * The artist/title box still filters whatever the API returned, in the
 * browser, until search moves to the server too.
 */
export function ReviewList() {
  const [searchParams] = useSearchParams();
  const navigate = useNavigate();
  const view = readView(searchParams);
  const { data: reviews, error } = useReviews(apiQuery(view));
  // Unfiltered, for the total. The footer makes the same request, so it costs
  // nothing extra.
  const { data: everything } = useReviews();
  const [filter, setFilter] = useState("");

  const matching = useMemo(
    () => (reviews ?? []).filter((review) => matchesText(review.project, filter)),
    [reviews, filter],
  );

  // A new history entry per change, so back steps through the views.
  const changeView = (next: ListView) => navigate({ search: writeView(next) });
  const filtering = activeChips(view).length > 0;
  const narrowed = filtering || filter !== "";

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
      <Input
        className="mb-3"
        type="search"
        value={filter}
        onChange={(event) => setFilter(event.target.value)}
        placeholder="Filter by artist or title"
        aria-label="Filter by artist or title"
      />
      {/* The sort on a line of its own, so a long row of chips scrolls without it. */}
      <div className="mb-3 flex flex-col gap-2">
        <FilterChips list={filterable} chips={view.chips} onChange={(chips) => changeView({ ...view, chips })} />
        <div>
          <SortControl list={reviewList} sort={view.sort} onChange={(sort) => changeView({ ...view, sort })} />
        </div>
      </div>
      {narrowed && everything !== undefined && (
        <p className="m-0 mb-1 text-sm text-muted-foreground" aria-live="polite">
          {matching.length} of {everything.length} {everything.length === 1 ? "Review" : "Reviews"}
        </p>
      )}
      {everything !== undefined && everything.length > 0 && matching.length === 0 && (
        <div className="my-8 flex flex-col items-center gap-3 text-center">
          <p className="m-0 font-display text-2xl tracking-wide">Nothing in the stacks fits that.</p>
          {filtering ? (
            <Button type="button" variant="outline" onClick={() => changeView({ ...view, chips: [] })}>
              Clear filters
            </Button>
          ) : (
            <p className="m-0 text-muted-foreground">Nothing on the shelf matches “{filter}”.</p>
          )}
        </div>
      )}
      <ul className="divide-y divide-border">
        {matching.map((review) => (
          <li key={review.id}>
            <ReviewRow review={review} detail={rowDetail(review, view.sort)} />
          </li>
        ))}
      </ul>
    </>
  );
}
