import { useEffect, useMemo, useState } from "react";
import { Link } from "react-router";
import { fetchReviews, type Review } from "../api";
import { ReviewRow } from "./ReviewRow";

/**
 * Every Review on one page, most recently reviewed first. The API sends the
 * whole list in one response, so there is no pagination and no partially
 * populated page — and filtering can happen in the browser.
 */
export function ReviewList() {
  const [reviews, setReviews] = useState<Review[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [filter, setFilter] = useState("");

  useEffect(() => {
    const controller = new AbortController();
    fetchReviews(controller.signal)
      .then(setReviews)
      .catch((cause: unknown) => {
        if (controller.signal.aborted) return;
        setError(cause instanceof Error ? cause.message : String(cause));
      });
    return () => controller.abort();
  }, []);

  const matching = useMemo(() => matches(reviews ?? [], filter), [reviews, filter]);

  if (error !== null) return <p role="alert">Could not load your reviews: {error}</p>;
  if (reviews === null) return <p>Loading…</p>;

  return (
    <>
      <h1>Ambrosia</h1>
      <Link className="new-review" to="/reviews/new">
        New review
      </Link>
      {reviews.length === 0 && <p>No reviews yet.</p>}
      <input
        className="filter-box"
        type="search"
        value={filter}
        onChange={(event) => setFilter(event.target.value)}
        placeholder="Filter by artist or title"
        aria-label="Filter by artist or title"
      />
      {matching.length === 0 && <p>Nothing matches “{filter}”.</p>}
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

/**
 * Case-insensitive substring across artist and title, over the Reviews already
 * in memory: no request, no page load, and nothing to debounce.
 */
function matches(reviews: Review[], filter: string): Review[] {
  const needle = filter.trim().toLowerCase();
  if (needle === "") return reviews;

  return reviews.filter(({ project }) =>
    `${project.artistCredit} ${project.title}`.toLowerCase().includes(needle),
  );
}
