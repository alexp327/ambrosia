import { useMemo, useState } from "react";
import { Link } from "react-router";
import { fetchReviews, type Review } from "../api";
import { useLoaded } from "../useLoaded";
import { matchesText } from "./matches";
import { ReviewRow } from "./ReviewRow";

/**
 * Every Review on one page, most recently reviewed first. The API sends the
 * whole list in one response, so there is no pagination and no partially
 * populated page — and filtering can happen in the browser.
 */
export function ReviewList() {
  const { value: reviews, error } = useLoaded<Review[]>(fetchReviews);
  const [filter, setFilter] = useState("");

  const matching = useMemo(
    () => (reviews ?? []).filter((review) => matchesText(review.project, filter)),
    [reviews, filter],
  );

  if (error !== null) return <p role="alert">Could not load your reviews: {error}</p>;
  if (reviews === null) return <p>Loading…</p>;

  return (
    <>
      <h1>Ambrosia</h1>
      <Link className="new-review" to="/reviews/new">
        New review
      </Link>
      {reviews.length === 0 && <p>No reviews yet.</p>}
      {reviews.length > 0 && matching.length === 0 && <p>Nothing matches “{filter}”.</p>}
      <input
        className="filter-box"
        type="search"
        value={filter}
        onChange={(event) => setFilter(event.target.value)}
        placeholder="Filter by artist or title"
        aria-label="Filter by artist or title"
      />
      <ul className="review-list">
        {matching.map((review) => (
          <li key={review.id}>
            <Link className="review-link" to={`/reviews/${review.id}`}>
              <ReviewRow review={review} />
            </Link>
          </li>
        ))}
      </ul>
    </>
  );
}
