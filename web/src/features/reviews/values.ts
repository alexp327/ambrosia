import type { Review } from "../../lib/api";
import { localToday } from "../../lib/date";

/** Every field of a Review the user authors, as the form holds them. */
export type ReviewValues = {
  rating: number;
  notes: string;
  highlights: string;
  recommender: string;
  dateReviewed: string;
  ownedPhysically: boolean;
  needsReduxReview: boolean;
};

/** A new Review starts unrated-but-middling and reviewed today. */
export const emptyReview = (): ReviewValues => ({
  rating: 5,
  notes: "",
  highlights: "",
  recommender: "",
  dateReviewed: localToday(),
  ownedPhysically: false,
  needsReduxReview: false,
});

export function valuesOf(review: Review): ReviewValues {
  return {
    rating: review.rating,
    notes: review.notes,
    highlights: review.highlights,
    recommender: review.recommender,
    dateReviewed: review.dateReviewed,
    ownedPhysically: review.ownedPhysically,
    needsReduxReview: review.needsReduxReview,
  };
}
