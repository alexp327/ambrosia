import { describe, expect, it } from "vitest";
import { statsLine } from "./stats";

const rated = (...ratings: number[]) => ratings.map((rating) => ({ rating }));

describe("statsLine", () => {
  it("counts the Reviews, averages their ratings and counts the Backlog", () => {
    expect(statsLine(rated(10, 7, 6), 2)).toBe("3 Reviews · Average 7.7 · 2 in the Backlog");
  });

  // A whole-number average still shows its decimal, so the line doesn't change
  // width as Reviews come and go.
  it("keeps one decimal place for a whole-number average", () => {
    expect(statsLine(rated(8, 6), 0)).toBe("2 Reviews · Average 7.0 · 0 in the Backlog");
  });

  it("says Review, not Reviews, for one", () => {
    expect(statsLine(rated(9), 1)).toBe("1 Review · Average 9.0 · 1 in the Backlog");
  });

  // No Reviews has no average: dividing by zero would print NaN. A Backlog can
  // fill up before anything is reviewed, so it is still counted.
  it("has no average to give when there are no Reviews", () => {
    expect(statsLine([], 4)).toBe("No Reviews yet · 4 in the Backlog");
  });

  // The Backlog is a second request, and the line shouldn't wait on it.
  it("leaves the Backlog out until it has loaded", () => {
    expect(statsLine(rated(8), undefined)).toBe("1 Review · Average 8.0");
  });
});
