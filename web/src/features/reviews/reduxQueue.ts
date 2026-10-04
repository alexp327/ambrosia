import type { Review } from "../../lib/api";

/**
 * The Reviews flagged for a Redux Review, longest-since-reviewed first. Derived
 * from the list the app already holds rather than stored or fetched, so it can
 * never disagree with it. Generic so a caller gets back the Reviews it passed.
 *
 * Dates are ISO calendar dates, so comparing them as strings orders them.
 */
export function reduxQueue<T extends Pick<Review, "dateReviewed" | "needsReduxReview">>(
  reviews: readonly T[],
): T[] {
  return reviews
    .filter((review) => review.needsReduxReview)
    .sort((a, b) => a.dateReviewed.localeCompare(b.dateReviewed));
}
