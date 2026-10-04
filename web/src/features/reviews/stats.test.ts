import { describe, expect, it } from "vitest";
import { statsLine } from "./stats";

const review = (rating: number, needsReduxReview = false) => ({
  rating,
  dateReviewed: "2026-01-01",
  needsReduxReview,
});
const rated = (...ratings: number[]) => ratings.map((rating) => review(rating));

describe("statsLine", () => {
  it("counts the Reviews and averages their ratings", () => {
    expect(statsLine(rated(10, 7, 6))).toBe("3 Reviews · Average 7.7 · 0 in the Crate");
  });

  // A whole-number average still shows its decimal, so the line doesn't change
  // width as Reviews come and go.
  it("keeps one decimal place for a whole-number average", () => {
    expect(statsLine(rated(8, 6))).toBe("2 Reviews · Average 7.0 · 0 in the Crate");
  });

  it("says Review, not Reviews, for one", () => {
    expect(statsLine(rated(9))).toBe("1 Review · Average 9.0 · 0 in the Crate");
  });

  it("counts the Redux Queue", () => {
    expect(statsLine([review(8), review(6, true), review(7, true)])).toBe(
      "3 Reviews · Average 7.0 · 2 in the Crate",
    );
  });

  // No Reviews has no average: dividing by zero would print NaN.
  it("has no average to give when there are no Reviews", () => {
    expect(statsLine([])).toBe("No Reviews yet");
  });
});
