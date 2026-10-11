import type { Review } from "../../lib/api";
import { backlogCount } from "../backlog/backlog";

/**
 * The footer's glance at the shelf. Takes only what it counts so the footer can
 * hand it the lists it already shares with every other screen. The Backlog's
 * size is left out while it is still loading, rather than shown as nothing.
 */
export function statsLine(reviews: readonly Pick<Review, "rating">[], backlogSize: number | undefined): string {
  const backlog = backlogSize === undefined ? [] : [backlogCount(backlogSize)];
  if (reviews.length === 0) return ["No Reviews yet", ...backlog].join(" · ");

  const average = reviews.reduce((sum, review) => sum + review.rating, 0) / reviews.length;
  const count = `${reviews.length} ${reviews.length === 1 ? "Review" : "Reviews"}`;
  return [count, `Average ${average.toFixed(1)}`, ...backlog].join(" · ");
}
