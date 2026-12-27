import { describe, expect, it } from "vitest";
import { chipLabel, readView } from "../reviews/view";
import {
  decadeChip,
  decadeNote,
  monthChip,
  nameChip,
  oneDecimal,
  periodLabel,
  rankingNote,
  ratingChip,
  readStatsView,
  reviewsBehind,
  writeStatsView,
} from "./view";

const read = (query: string) => readStatsView(new URLSearchParams(query));

describe("the page's own URL", () => {
  it("is all time, most reviewed first, when it says nothing", () => {
    expect(read("")).toEqual({ year: null, order: "reviews" });
    expect(writeStatsView({ year: null, order: "reviews" })).toBe("");
  });

  it("reads back what it writes", () => {
    const view = { year: 2026, order: "average" } as const;
    expect(writeStatsView(view)).toBe("year=2026&order=average");
    expect(read(writeStatsView(view))).toEqual(view);
  });

  it.each(["year=26", "year=latest", "year=", "year=20260", "order=worst"])("drops %s, which it can't read", (query) => {
    expect(read(query)).toEqual({ year: null, order: "reviews" });
  });
});

describe("the Reviews behind a number", () => {
  it("is one filter for all time", () => {
    expect(reviewsBehind(ratingChip(9), null)).toBe("rating=9");
    expect(reviewsBehind(decadeChip(1990), null)).toBe("released=1990..1999");
  });

  it("carries the year picked", () => {
    expect(reviewsBehind(ratingChip(9), 2026)).toBe("rating=9&reviewed=2026-01-01..2026-12-31");
  });

  it.each([
    [2026, 1, "2026-01-01..2026-01-31"],
    [2026, 2, "2026-02-01..2026-02-28"],
    [2024, 2, "2024-02-01..2024-02-29"],
    [2026, 12, "2026-12-01..2026-12-31"],
  ])("runs a month from its first day to its last: %i-%i", (year, month, range) => {
    expect(reviewsBehind(monthChip(year, month), null)).toBe(`reviewed=${range}`);
  });

  // The list has to read back the one name that was tapped.
  it.each(["Tyler, The Creator", "!!!", "AC\\DC", "Simon & Garfunkel", "100% = #1?", "Bob "])(
    "names %s as the list reads it",
    (name) => {
      const { chips } = readView(reviewsBehind(nameChip("artist", name), 2026));
      expect(chips[0]).toEqual({ field: "artist", negated: false, values: [name] });
      expect(chips.map(chipLabel)).toEqual([`Artist is ${name}`, "Date reviewed is 1 Jan 2026–31 Dec 2026"]);
    },
  );
});

describe("columns", () => {
  it("names a year and a month in full, and labels them short", () => {
    expect(periodLabel({ year: 2019, month: null, reviews: 1 })).toEqual({ label: "’19", name: "2019: 1 review" });
    expect(periodLabel({ year: 2026, month: 9, reviews: 0 })).toEqual({
      label: "S",
      name: "September 2026: 0 reviews",
    });
  });

  it("keeps an average's decimal", () => {
    expect(oneDecimal(8)).toBe("8.0");
    expect(oneDecimal(8.3)).toBe("8.3");
  });
});

describe("what stands under a ranking", () => {
  const standings = [{ name: "Sam", reviews: 3, averageRating: 8 }];

  it("states the minimum in use, then how many had none", () => {
    expect(rankingNote("artist", { minimum: 2, standings }, 0, null)).toBe("With 2 or more reviews.");
    expect(rankingNote("recommender", { minimum: 3, standings }, 16, null)).toBe(
      "With 3 or more reviews. 16 reviews had none.",
    );
    expect(rankingNote("recommender", { minimum: 1, standings }, 1, 2026)).toBe("1 review had none.");
    expect(rankingNote("recommender", { minimum: 1, standings }, 0, 2026)).toBe("");
  });

  it("says why there is nobody in it", () => {
    expect(rankingNote("artist", { minimum: 2, standings: [] }, 0, 2026)).toBe("No artist with 2 reviews in 2026.");
    expect(rankingNote("artist", { minimum: 3, standings: [] }, 0, null)).toBe("No artist with 3 reviews.");
    expect(rankingNote("recommender", { minimum: 2, standings: [] }, 4, 2026)).toBe(
      "No recommender with 2 reviews in 2026. 4 reviews had none.",
    );
    expect(rankingNote("recommender", { minimum: 1, standings: [] }, 4, 2026)).toBe(
      "No review in 2026 has a recommender.",
    );
  });

  it("does the same for decades", () => {
    expect(decadeNote(3, 2, null)).toBe("2 reviews had none.");
    expect(decadeNote(3, 0, null)).toBe("");
    expect(decadeNote(0, 2, 2026)).toBe("No review in 2026 has a release date.");
  });
});
