import { describe, expect, it } from "vitest";
import { reduxQueue } from "./reduxQueue";

const review = (title: string, dateReviewed: string, needsReduxReview: boolean) => ({
  title,
  dateReviewed,
  needsReduxReview,
});

describe("reduxQueue", () => {
  it("holds only the Reviews flagged for a Redux Review", () => {
    const queue = reduxQueue([
      review("Illmatic", "2026-01-03", true),
      review("My Iron Lung", "2026-01-01", false),
    ]);

    expect(queue.map((r) => r.title)).toEqual(["Illmatic"]);
  });

  // What hasn't been heard for longest comes first.
  it("puts the longest-since-reviewed first", () => {
    const queue = reduxQueue([
      review("Acid Rap", "2026-01-02", true),
      review("Illmatic", "2026-03-01", true),
      review("Kid A", "2025-11-20", true),
    ]);

    expect(queue.map((r) => r.title)).toEqual(["Kid A", "Acid Rap", "Illmatic"]);
  });

  // The list arrives newest first; the queue must not reorder the cache's copy.
  it("leaves the list it was given in its own order", () => {
    const reviews = [review("Illmatic", "2026-03-01", true), review("Kid A", "2025-11-20", true)];
    reduxQueue(reviews);

    expect(reviews.map((r) => r.title)).toEqual(["Illmatic", "Kid A"]);
  });

  it("is empty when nothing is flagged", () => {
    expect(reduxQueue([review("Illmatic", "2026-01-03", false)])).toEqual([]);
  });
});
