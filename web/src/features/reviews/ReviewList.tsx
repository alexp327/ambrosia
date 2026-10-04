import { useMemo, useState } from "react";
import { Link } from "react-router";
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
      <h1 className="my-2 font-script text-5xl font-normal text-primary [text-shadow:0_0_16px_--alpha(var(--color-primary)/50%)]">
        Ambrosia
      </h1>
      <Link className="mb-3 inline-block text-primary underline-offset-4" to="/reviews/new">
        New review
      </Link>
      {reviews.length === 0 && (
        <p className="m-0 mb-3">The shelf is bare. Drop the needle on something.</p>
      )}
      {reviews.length > 0 && matching.length === 0 && (
        <p className="m-0 mb-3">Nothing on the shelf matches “{filter}”.</p>
      )}
      {/* 16px at every width keeps iOS from zooming the page on focus. */}
      <Input
        className="mb-3 h-11 text-base"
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
