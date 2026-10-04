import type { Review } from "../../lib/api";

/**
 * The footer's glance at the shelf. Takes only the ratings so the footer can
 * hand it the list it already shares with every other screen.
 */
export function statsLine(reviews: readonly Pick<Review, "rating">[]): string {
  if (reviews.length === 0) return "No Reviews yet";

  const average = reviews.reduce((sum, review) => sum + review.rating, 0) / reviews.length;
  const count = `${reviews.length} ${reviews.length === 1 ? "Review" : "Reviews"}`;
  return `${count} · Average ${average.toFixed(1)}`;
}
