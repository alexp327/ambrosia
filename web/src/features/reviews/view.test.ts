import { describe, expect, it } from "vitest";
import type { Review } from "../../lib/api";
import {
  apiQuery,
  chipLabel,
  defaultSort,
  readView,
  rowDetail,
  sortBy,
  writeView,
  type Chip,
  type ListView,
} from "./view";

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

const viewWith = (chip: Chip): ListView => ({ chips: [chip], sort: defaultSort });

describe("readView", () => {
  it("reads nothing from an empty query", () => {
    expect(readView("")).toEqual({ chips: [], sort: defaultSort });
  });

  it("reads exact ratings", () => {
    expect(readView("rating=9,10").chips).toEqual([exactly(9, 10)]);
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
    expect(readView(query).chips).toEqual([]);
  });

  it("drops a parameter it doesn't know, keeping the rest", () => {
    expect(readView("genre=rap&rating=9").chips).toEqual([exactly(9)]);
  });

  it("keeps only the first chip for a field", () => {
    expect(readView("rating=9&rating=4").chips).toEqual([exactly(9)]);
  });

  it("reads a sort in either direction", () => {
    expect(readView("sort=rating").sort).toEqual({ key: "rating", descending: false });
    expect(readView("sort=-rating").sort).toEqual({ key: "rating", descending: true });
    expect(readView("sort=reviewed").sort).toEqual({ key: "reviewed", descending: false });
  });

  it("sorts newest reviewed first when the URL doesn't say", () => {
    expect(defaultSort).toEqual({ key: "reviewed", descending: true });
    expect(readView("rating=9").sort).toEqual(defaultSort);
  });

  it.each(["sort=genre", "sort=", "sort=-", "sort=Rating", "sort=--rating"])(
    "falls back to the default sort for one it can't parse: %s",
    (query) => {
      expect(readView(query).sort).toEqual(defaultSort);
    },
  );

  it("keeps only the first sort", () => {
    expect(readView("sort=rating&sort=-reviewed").sort).toEqual({ key: "rating", descending: false });
  });
});

describe("writeView", () => {
  it("writes the URL's vocabulary, readably", () => {
    expect(writeView(viewWith({ ...exactly(9, 10), negated: true }))).toBe("rating=!9,10");
    expect(writeView(viewWith(between(7, null)))).toBe("rating=7..");
    expect(writeView(viewWith(between(null, 6)))).toBe("rating=..6");
  });

  it("writes nothing for no chips and the default sort", () => {
    expect(writeView({ chips: [], sort: defaultSort })).toBe("");
  });

  it("writes a sort other than the default after the chips", () => {
    expect(writeView({ chips: [exactly(9)], sort: { key: "rating", descending: true } })).toBe(
      "rating=9&sort=-rating",
    );
    expect(writeView({ chips: [], sort: { key: "reviewed", descending: false } })).toBe("sort=reviewed");
  });

  it.each([
    "rating=9,10",
    "rating=!7..",
    "rating=..6",
    "rating=4..6",
    "rating=!3",
    "sort=rating",
    "sort=-rating",
    "sort=reviewed",
    "rating=9&sort=rating",
  ])(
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

  it("carries the sort, and drops one it couldn't parse", () => {
    expect(apiQuery(readView("sort=-rating"))).toBe("sort=-rating");
    expect(apiQuery(readView("rating=9&sort=genre"))).toBe("rating=9");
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

describe("sortBy", () => {
  it("starts each key at its top end", () => {
    expect(sortBy("rating")).toEqual({ key: "rating", descending: true });
    expect(sortBy("reviewed")).toEqual({ key: "reviewed", descending: true });
  });
});

describe("rowDetail", () => {
  const review = { rating: 9, dateReviewed: "2026-01-03" } as Review;

  it("shows the date reviewed when sorting by it, either way", () => {
    expect(rowDetail(review, defaultSort)).toBe("Sat · 3 Jan 2026");
    expect(rowDetail(review, { key: "reviewed", descending: false })).toBe("Sat · 3 Jan 2026");
  });

  it("adds nothing for the rating, which every row already shows", () => {
    expect(rowDetail(review, { key: "rating", descending: true })).toBeUndefined();
  });
});
