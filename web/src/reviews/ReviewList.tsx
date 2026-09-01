import { useEffect, useState } from "react";
import { fetchReviews, type Review } from "../api";

/**
 * Every Review on one page, most recently reviewed first. The API sends the
 * whole list in one response, so there is no pagination and no partially
 * populated page.
 */
export function ReviewList() {
  const [reviews, setReviews] = useState<Review[] | null>(null);
  const [error, setError] = useState<string | null>(null);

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

  if (error !== null) return <p role="alert">Could not load your reviews: {error}</p>;
  if (reviews === null) return <p>Loading…</p>;
  if (reviews.length === 0) return <p>No reviews yet.</p>;

  return (
    <ul className="review-list">
      {reviews.map((review) => (
        <li key={review.id}>
          {review.project.artistCredit} — {review.project.title} ({review.rating}/10)
        </li>
      ))}
    </ul>
  );
}
