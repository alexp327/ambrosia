import type { Review } from "../../lib/api";
import { reduxQueue } from "./reduxQueue";

/**
 * The footer's glance at the shelf. Takes only what it counts so the footer can
 * hand it the list it already shares with every other screen.
 */
export function statsLine(
  reviews: readonly Pick<Review, "rating" | "dateReviewed" | "needsReduxReview">[],
): string {
  if (reviews.length === 0) return "No Reviews yet";

  const average = reviews.reduce((sum, review) => sum + review.rating, 0) / reviews.length;
  const count = `${reviews.length} ${reviews.length === 1 ? "Review" : "Reviews"}`;
  const reduxQueueSize = reduxQueue(reviews).length;
  return `${count} · Average ${average.toFixed(1)} · ${reduxQueueSize} in the Crate`;
}
