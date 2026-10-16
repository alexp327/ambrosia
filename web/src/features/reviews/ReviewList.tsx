import { useNavigate, useSearchParams } from "react-router";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { FilterChips } from "../../listing/FilterChips";
import { ListPager } from "../../listing/ListPager";
import { rememberedSize } from "../../listing/rememberedSize";
import { SortControl } from "../../listing/SortControl";
import { activeChips } from "../../listing/view";
import { usePickerValues, useReviews } from "./queries";
import { ReviewRow } from "./ReviewRow";
import { apiQuery, changeView, pageSize, readView, reviewList, rowDetail, writeView, type ListView } from "./view";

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
 * The Reviews, a page at a time, narrowed by the chips and the search in the
 * URL and ordered by its sort, most recently reviewed first unless it says
 * otherwise. All of it is applied by the API (ADR-0011, ADR-0015); the URL is
 * the only copy, so reload, back and a bookmark all keep the view.
 */
export function ReviewList() {
  const [searchParams] = useSearchParams();
  const navigate = useNavigate();
  const view = readView(searchParams);
  const size = pageSize(view, rememberedSize(reviewList));
  const { data: page, error, isPlaceholderData } = useReviews(apiQuery({ ...view, size }));

  // A new history entry per change, so back steps through the views. Typing
  // in the search replaces it instead, so back isn't a letter at a time.
  const go = (next: ListView, replace = false) => navigate({ search: writeView(next) }, { replace });
  const filtering = activeChips(view).length > 0;
  const narrowed = filtering || view.q !== undefined;

  if (error !== null) {
    return (
      <Alert variant="destructive">
        <AlertTitle>Could not load your reviews</AlertTitle>
        <AlertDescription>{error.message}</AlertDescription>
      </Alert>
    );
  }
  if (page === undefined) return <p className="m-0">Loading…</p>;

  const { items: reviews, total } = page;

  return (
    <>
      {/* The marquee above says where this is; the heading is for the outline. */}
      <h1 className="sr-only">Reviews</h1>
      {total === 0 && !narrowed && <p className="m-0 mb-3">The shelf is bare. Drop the needle on something.</p>}
      <Input
        className="mb-3"
        type="search"
        value={view.q ?? ""}
        onChange={(event) => go(changeView(view, { q: event.target.value }), true)}
        placeholder="Search artist, title or recommender"
        aria-label="Search Reviews"
      />
      {/* The sort on a line of its own, so a long row of chips scrolls without it. */}
      <div className="mb-3 flex flex-col gap-2">
        <FilterChips list={filterable} chips={view.chips} onChange={(chips) => go(changeView(view, { chips }))} />
        <div>
          <SortControl list={reviewList} sort={view.sort} onChange={(sort) => go(changeView(view, { sort }))} />
        </div>
      </div>
      {narrowed && (
        <p className="m-0 mb-1 text-sm text-muted-foreground" aria-live="polite">
          {total} {total === 1 ? "Review" : "Reviews"}
        </p>
      )}
      {narrowed && total === 0 && (
        <div className="my-8 flex flex-col items-center gap-3 text-center">
          <p className="m-0 font-display text-2xl tracking-wide">Nothing in the stacks fits that.</p>
          {filtering ? (
            <Button type="button" variant="outline" onClick={() => go(changeView(view, { chips: [] }))}>
              Clear filters
            </Button>
          ) : (
            <p className="m-0 text-muted-foreground">Nothing on the shelf matches “{view.q}”.</p>
          )}
        </div>
      )}
      <ul className="divide-y divide-border" aria-label="Reviews">
        {reviews.map((review) => (
          <li key={review.id}>
            <ReviewRow review={review} detail={rowDetail(review, view.sort)} />
          </li>
        ))}
      </ul>
      {total > 0 && (
        <ListPager
          list={reviewList}
          view={view}
          size={size}
          total={total}
          settled={!isPlaceholderData}
          onChange={go}
        />
      )}
    </>
  );
}
