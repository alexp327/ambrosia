import { describe, expect, it } from "vitest";
import { statsLine } from "./stats";

const rated = (...ratings: number[]) => ratings.map((rating) => ({ rating }));

describe("statsLine", () => {
  it("counts the Reviews and averages their ratings", () => {
    expect(statsLine(rated(10, 7, 6))).toBe("3 Reviews · Average 7.7");
  });

  // A whole-number average still shows its decimal, so the line doesn't change
  // width as Reviews come and go.
  it("keeps one decimal place for a whole-number average", () => {
    expect(statsLine(rated(8, 6))).toBe("2 Reviews · Average 7.0");
  });

  it("says Review, not Reviews, for one", () => {
    expect(statsLine(rated(9))).toBe("1 Review · Average 9.0");
  });

  // No Reviews has no average: dividing by zero would print NaN.
  it("has no average to give when there are no Reviews", () => {
    expect(statsLine([])).toBe("No Reviews yet");
  });
});
