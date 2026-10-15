import { describe, expect, it } from "vitest";
import type { BacklogEntry } from "../../lib/api";
import { sortLabel } from "../../listing/view";
import {
  apiQuery,
  backlogList,
  chipLabel,
  defaultSort,
  readView,
  rowDetail,
  sortBy,
  textOptions,
  writeView,
  type ListView,
} from "./view";

describe("readView", () => {
  it("reads nothing from an empty query, sorted priority first", () => {
    expect(readView("")).toEqual({ chips: [], sort: { key: "priority", descending: true } });
  });

  it("reads each of the Backlog's fields", () => {
    expect(
      readView(
        "artist=Nas&title=!lung&type=Album,EP&released=1990..1999&genre=hip hop&recommender=Mom,&added=2026-01-01..&reviewed=no&priority=yes&recommended=..2025-12-31",
      ).chips,
    ).toEqual([
      { field: "artist", negated: false, values: ["Nas"] },
      { field: "title", negated: true, text: "lung" },
      { field: "type", negated: false, values: ["Album", "EP"] },
      { field: "released", from: 1990, to: 1999 },
      { field: "genre", negated: false, values: ["hip hop"] },
      { field: "recommender", negated: false, values: ["Mom", ""] },
      { field: "added", from: "2026-01-01", to: null },
      { field: "reviewed", value: false },
      { field: "priority", value: true },
      { field: "recommended", from: null, to: "2025-12-31" },
    ]);
  });

  it("reads the search", () => {
    expect(readView("q=nas%20illmatic").q).toBe("nas illmatic");
  });

  it("reads every sort", () => {
    for (const key of [
      "priority",
      "added",
      "artist",
      "title",
      "type",
      "released",
      "genre",
      "recommender",
      "recommended",
    ]) {
      expect(readView(`sort=-${key}`).sort).toEqual({ key, descending: true });
      expect(readView(`sort=${key}`).sort).toEqual({ key, descending: false });
    }
  });

  it.each([
    "rating=9",
    "reviewed=maybe",
    "reviewed=",
    "priority=maybe",
    "added=2026-02-30..",
    "added=2026",
    "recommended=2026-02-30..",
    "recommended=2026",
    "genre=",
    "type=",
    "released=99..",
    "artist=bad\\escape",
    "q=",
    "q=%20%20",
  ])("drops what it can't parse, keeping the rest: %s", (query) => {
    expect(readView(`${query}&artist=Nas`)).toEqual({
      chips: [{ field: "artist", negated: false, values: ["Nas"] }],
      sort: defaultSort,
    });
  });

  it("falls back to the default for a sort the Backlog doesn't have", () => {
    expect(readView("sort=rating").sort).toEqual(defaultSort);
  });
});

describe("writeView", () => {
  it("leaves the default out", () => {
    expect(writeView({ chips: [], sort: defaultSort })).toBe("");
  });

  it("writes priority last, and oldest added, since neither is the default any more", () => {
    expect(writeView({ chips: [], sort: { key: "priority", descending: false } })).toBe("sort=priority");
    expect(writeView({ chips: [], sort: { key: "added", descending: false } })).toBe("sort=added");
  });

  it("round-trips every field, the search and a sort", () => {
    const view: ListView = {
      chips: [
        { field: "artist", negated: true, values: ["Tyler, The Creator", "Nas"] },
        { field: "genre", negated: false, values: ["hip hop"] },
        { field: "added", from: null, to: "2026-03-31" },
        { field: "reviewed", value: true, off: true },
      ],
      q: "50% off, !",
      sort: { key: "genre", descending: true },
    };

    expect(readView(writeView(view))).toEqual(view);
  });

  it("leaves a search of nothing but space out", () => {
    expect(writeView({ chips: [], q: "  ", sort: defaultSort })).toBe("");
  });
});

describe("apiQuery", () => {
  it("sends the search and the chips that are on", () => {
    const view = readView("~artist=Nas&reviewed=no&q=mom&sort=-added");

    expect(apiQuery(view)).toBe("reviewed=no&q=mom&sort=-added");
  });
});

describe("sortBy", () => {
  it("starts priority at priority first", () => {
    expect(sortBy("priority")).toEqual({ key: "priority", descending: true });
  });

  it("starts date added at the longest-waiting, as the Backlog does", () => {
    expect(sortBy("added")).toEqual({ key: "added", descending: false });
  });

  it("starts date recommended at the newest", () => {
    expect(sortBy("recommended")).toEqual({ key: "recommended", descending: true });
  });
});

describe("rowDetail", () => {
  const entry = { recommender: "Mom", dateRecommended: "2026-01-03" } as BacklogEntry;

  it("shows the date recommended when sorting by it, either way", () => {
    expect(rowDetail(entry, { key: "recommended", descending: true })).toBe("Sat · 3 Jan 2026");
    expect(rowDetail(entry, { key: "recommended", descending: false })).toBe("Sat · 3 Jan 2026");
  });

  it("says when there is no date recommended", () => {
    expect(rowDetail({ ...entry, dateRecommended: null }, { key: "recommended", descending: true })).toBe(
      "No date recommended",
    );
  });

  it("adds nothing for date recommended under another sort", () => {
    expect(rowDetail(entry, defaultSort)).toBeUndefined();
  });
});

describe("sortLabel", () => {
  it("says which end priority is at, since that is the whole of the sort", () => {
    expect(sortLabel(backlogList, defaultSort)).toBe("Priority first");
    expect(sortLabel(backlogList, { key: "priority", descending: false })).toBe("Priority last");
  });

  it("names every other sort by its key", () => {
    expect(sortLabel(backlogList, { key: "added", descending: true })).toBe("Date added");
  });
});

describe("chipLabel", () => {
  it("names the Backlog's own fields", () => {
    expect(chipLabel({ field: "reviewed", value: false })).toBe("Reviewed is no");
    expect(chipLabel({ field: "priority", value: true })).toBe("Priority is yes");
    expect(chipLabel({ field: "genre", negated: true, values: ["hip hop", "jazz"] })).toBe(
      "Genre is not hip hop or jazz",
    );
    expect(chipLabel({ field: "added", from: "2026-01-01", to: "2026-01-31" })).toMatch(/^Date added is /);
    expect(chipLabel({ field: "recommended", from: "2026-01-01", to: null })).toMatch(/^Date recommended is /);
  });
});

describe("textOptions", () => {
  const entry = (
    artist: string,
    type: string | null,
    genres: string[],
    recommender: string,
  ): Pick<BacklogEntry, "recommender"> & { project: Pick<BacklogEntry["project"], "artist" | "type" | "genres"> } => ({
    recommender,
    project: { artist, type, genres },
  });

  it("offers each value once, in the order the list sorts them, and no blank", () => {
    expect(
      textOptions([
        entry("Nas", "Album", ["hip hop", "east coast hip hop"], "bob"),
        entry("dvsn", null, [], ""),
        entry("Nas", "EP", ["hip hop"], "Bob"),
        entry("Burial", "Album", ["Dubstep"], "Mom"),
      ]),
    ).toEqual({
      artist: ["Burial", "dvsn", "Nas"],
      type: ["Album", "EP"],
      genre: ["Dubstep", "east coast hip hop", "hip hop"],
      recommender: ["Bob", "bob", "Mom"],
    });
  });
});
