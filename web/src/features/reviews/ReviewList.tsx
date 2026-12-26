import { useState } from "react";
import { DiscAlbumIcon, LayoutGridIcon, ListIcon, SearchXIcon } from "lucide-react";
import { Link } from "react-router";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Skeleton } from "@/components/ui/skeleton";
import { ToggleGroup, ToggleGroupItem } from "@/components/ui/toggle-group";
import { PageTitle } from "../../chrome/PageTitle";
import { EmptyState } from "../../components/EmptyState";
import type { Review } from "../../lib/api";
import { useIsDesktop } from "../../lib/useIsDesktop";
import { ListPager } from "../../listing/ListPager";
import { ListToolbar } from "../../listing/ListToolbar";
import { useListing } from "../../listing/useListing";
import { activeChips } from "../../listing/view";
import { RowsSkeleton } from "../projects/ProjectRow";
import { layoutOf, rememberLayout, storedLayout, type Layout } from "./layout";
import { usePickerValues, useReviews } from "./queries";
import { ReviewRow } from "./ReviewRow";
import { ReviewTile } from "./ReviewTile";
import { changeView, reviewList, reviewMonths, rowDetail, tileDetail, type Sort } from "./view";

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
 * the only copy, so reload, back and a bookmark all keep the view. Rows or
 * covers is this device's own choice, and changes nothing but how they look.
 */
export function ReviewList() {
  const { view, page, error, showView, pager } = useListing(reviewList, useReviews);
  const { layout, pickLayout } = useLayout();
  const filtering = activeChips(view).length > 0;
  const narrowed = filtering || view.q !== undefined;
  const nothing = page?.total === 0 && !narrowed;
  // Zero from the last view, a search that matched nothing, says nothing yet
  // about this one.
  const waiting = page === undefined || (nothing && !pager.settled);
  // A library with nothing in it has nothing to narrow or arrange.
  const bare = nothing && !waiting && view.chips.length === 0;

  return (
    <>
      <PageTitle>Reviews</PageTitle>
      {!bare && (
        <ListToolbar
          list={filterable}
          view={view}
          onChange={showView}
          searchLabel="Search Reviews"
          placeholder="Search your reviews"
        >
          <LayoutSwitch layout={layout} onChange={pickLayout} />
        </ListToolbar>
      )}

      {error !== null ? (
        <Alert variant="destructive">
          <AlertTitle>Could not load your reviews</AlertTitle>
          <AlertDescription>{error.message}</AlertDescription>
        </Alert>
      ) : waiting ? (
        <div role="status">
          <span className="sr-only">Loading…</span>
          {layout === "covers" ? <CoversSkeleton /> : <RowsSkeleton />}
        </div>
      ) : (
        <>
          {narrowed && (
            <p className="mb-2 text-sm text-muted-foreground" aria-live="polite">
              {page.total} {page.total === 1 ? "Review" : "Reviews"}
            </p>
          )}
          {page.total > 0 ? (
            <>
              <Reviews reviews={page.items} sort={view.sort} layout={layout} />
              <ListPager {...pager} total={page.total} />
            </>
          ) : narrowed ? (
            <EmptyState Icon={SearchXIcon} title="Nothing in the stacks fits that.">
              {filtering ? (
                <Button
                  type="button"
                  variant="secondary"
                  className="mt-3"
                  onClick={() => showView(changeView(view, { chips: [] }))}
                >
                  Clear filters
                </Button>
              ) : (
                <p>No review matches “{view.q}”.</p>
              )}
            </EmptyState>
          ) : (
            <EmptyState Icon={DiscAlbumIcon} title="No reviews yet">
              <p>Find something you have been listening to and write your first.</p>
              <Button asChild className="mt-3">
                <Link to="/search">Search for an album</Link>
              </Button>
            </EmptyState>
          )}
        </>
      )}
    </>
  );
}

function useLayout() {
  const desktop = useIsDesktop();
  const [stored, setStored] = useState(storedLayout);

  return {
    layout: layoutOf(stored, desktop),
    pickLayout: (layout: Layout) => {
      rememberLayout(layout);
      setStored(layout);
    },
  };
}

function LayoutSwitch({ layout, onChange }: { layout: Layout; onChange: (layout: Layout) => void }) {
  return (
    <ToggleGroup
      type="single"
      variant="segmented"
      size="icon"
      aria-label="Layout"
      value={layout}
      // Tapping the chosen one again would clear it; the list is always laid out some way.
      onValueChange={(value) => value !== "" && onChange(value as Layout)}
    >
      <ToggleGroupItem value="list" aria-label="List">
        <ListIcon aria-hidden="true" className="size-5" />
      </ToggleGroupItem>
      <ToggleGroupItem value="covers" aria-label="Covers">
        <LayoutGridIcon aria-hidden="true" className="size-5" />
      </ToggleGroupItem>
    </ToggleGroup>
  );
}

const gridClass =
  "grid grid-cols-2 gap-x-3.5 gap-y-5 md:grid-cols-[repeat(auto-fill,minmax(180px,1fr))] md:gap-x-5.5 md:gap-y-7.5";

/** Rows sorted by when they were reviewed come under the month they were reviewed in. */
function Reviews({ reviews, sort, layout }: { reviews: Review[]; sort: Sort; layout: Layout }) {
  if (layout === "covers") {
    return (
      <ul className={gridClass} aria-label="Reviews">
        {reviews.map((review) => (
          <li key={review.id}>
            <ReviewTile review={review} detail={tileDetail(review, sort)} />
          </li>
        ))}
      </ul>
    );
  }

  const months = sort.key === "reviewed" ? reviewMonths(reviews) : undefined;
  if (months !== undefined) {
    return months.map(({ month, reviews }) => (
      <section key={month} className="mt-5 first-of-type:mt-2 md:first-of-type:mt-0">
        <h2 className="mb-1 text-sm font-semibold text-muted-foreground">{month}</h2>
        <Rows label={`Reviews, ${month}`} reviews={reviews} sort={sort} heading="h3" />
      </section>
    ));
  }

  return <Rows label="Reviews" reviews={reviews} sort={sort} heading="h2" />;
}

function Rows({
  label,
  reviews,
  sort,
  heading,
}: {
  label: string;
  reviews: Review[];
  sort: Sort;
  heading: "h2" | "h3";
}) {
  return (
    <ul aria-label={label}>
      {reviews.map((review) => (
        <li key={review.id}>
          <ReviewRow review={review} detail={rowDetail(review, sort)} heading={heading} />
        </li>
      ))}
    </ul>
  );
}

function CoversSkeleton() {
  return (
    <div aria-hidden="true" className={gridClass}>
      {[0, 1, 2, 3, 4, 5, 6, 7].map((tile) => (
        <div key={tile} className="flex flex-col gap-2.5">
          <Skeleton className="aspect-square rounded-xl" />
          <Skeleton className="h-4 w-3/5" />
        </div>
      ))}
    </div>
  );
}
