import { describe, expect, it } from "vitest";
import { apiQuery, chipLabel, readView, writeView, type Chip } from "./view";

const exactly = (...values: number[]): Chip => ({
  field: "rating",
  negated: false,
  condition: { kind: "values", values },
});
const between = (from: number | null, to: number | null, negated = false): Chip => ({
  field: "rating",
  negated,
  condition: { kind: "range", from, to },
});

describe("readView", () => {
  it("reads nothing from an empty query", () => {
    expect(readView("")).toEqual({ chips: [] });
  });

  it("reads exact ratings", () => {
    expect(readView("rating=9,10")).toEqual({ chips: [exactly(9, 10)] });
  });

  it("reads each kind of range", () => {
    expect(readView("rating=7..").chips).toEqual([between(7, null)]);
    expect(readView("rating=..6").chips).toEqual([between(null, 6)]);
    expect(readView("rating=4..6").chips).toEqual([between(4, 6)]);
  });

  it("reads is not", () => {
    expect(readView("rating=!4..6").chips).toEqual([between(4, 6, true)]);
  });

  it("reads a query that was percent-encoded", () => {
    expect(readView("rating=%219%2C10").chips).toEqual([{ ...exactly(9, 10), negated: true }]);
  });

  it.each([
    "rating=",
    "rating=nine",
    "rating=9,",
    "rating=11",
    "rating=0..5",
    "rating=..",
    "rating=9..6",
    "rating=1..2..3",
    "rating=!",
    "rating= 9",
  ])("drops a chip it can't parse: %s", (query) => {
    expect(readView(query)).toEqual({ chips: [] });
  });

  it("drops a parameter it doesn't know, keeping the rest", () => {
    expect(readView("genre=rap&rating=9")).toEqual({ chips: [exactly(9)] });
  });

  it("keeps only the first chip for a field", () => {
    expect(readView("rating=9&rating=4").chips).toEqual([exactly(9)]);
  });
});

describe("writeView", () => {
  it("writes the URL's vocabulary, readably", () => {
    expect(writeView({ chips: [{ ...exactly(9, 10), negated: true }] })).toBe("rating=!9,10");
    expect(writeView({ chips: [between(7, null)] })).toBe("rating=7..");
    expect(writeView({ chips: [between(null, 6)] })).toBe("rating=..6");
  });

  it("writes nothing for no chips", () => {
    expect(writeView({ chips: [] })).toBe("");
  });

  it.each(["rating=9,10", "rating=!7..", "rating=..6", "rating=4..6", "rating=!3"])(
    "round-trips %s",
    (query) => {
      expect(writeView(readView(query))).toBe(query);
    },
  );
});

describe("apiQuery", () => {
  it("is the URL's own query, less what couldn't be parsed", () => {
    expect(apiQuery(readView("genre=rap&rating=9,10"))).toBe("rating=9,10");
  });
});

describe("chipLabel", () => {
  it.each([
    [exactly(9, 10), "Rating is 9 or 10"],
    [exactly(1, 5, 9), "Rating is 1, 5 or 9"],
    [{ ...exactly(3), negated: true }, "Rating is not 3"],
    [between(7, null), "Rating is ≥ 7"],
    [between(null, 6, true), "Rating is not ≤ 6"],
    [between(4, 6), "Rating is 4–6"],
  ])("names %j as %s", (chip, label) => {
    expect(chipLabel(chip)).toBe(label);
  });
});
