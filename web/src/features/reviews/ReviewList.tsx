import { useMemo, useState } from "react";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Input } from "@/components/ui/input";
import { matchesText } from "../../lib/matches";
import { useReviews } from "./queries";
import { ReviewRow } from "./ReviewRow";

/**
 * Every Review on one page, most recently reviewed first. The API sends the
 * whole list in one response, so there is no pagination and no partially
 * populated page — and filtering can happen in the browser.
 */
export function ReviewList() {
  const { data: reviews, error } = useReviews();
  const [filter, setFilter] = useState("");

  const matching = useMemo(
    () => (reviews ?? []).filter((review) => matchesText(review.project, filter)),
    [reviews, filter],
  );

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
      {reviews.length === 0 && (
        <p className="m-0 mb-3">The shelf is bare. Drop the needle on something.</p>
      )}
      {reviews.length > 0 && matching.length === 0 && (
        <p className="m-0 mb-3">Nothing on the shelf matches “{filter}”.</p>
      )}
      <Input
        className="mb-3"
        type="search"
        value={filter}
        onChange={(event) => setFilter(event.target.value)}
        placeholder="Filter by artist or title"
        aria-label="Filter by artist or title"
      />
      <ul className="divide-y divide-border">
        {matching.map((review) => (
          <li key={review.id}>
            <ReviewRow review={review} />
          </li>
        ))}
      </ul>
    </>
  );
}
