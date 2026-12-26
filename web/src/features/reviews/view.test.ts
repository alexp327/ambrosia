import { describe, expect, it } from "vitest";
import type { Review } from "../../lib/api";
import { lastPage, pageLinks, rangeLabel } from "../../listing/paging";
import {
  apiQuery,
  changeView,
  chipLabel,
  defaultSort,
  pageSize,
  readView,
  reviewMonths,
  rowDetail,
  sortBy,
  tileDetail,
  writeView,
  type Chip,
  type ListView,
  type RatingChip,
  type TextChip,
} from "./view";

const exactly = (...values: number[]): RatingChip => ({
  field: "rating",
  negated: false,
  condition: { kind: "values", values },
});
const between = (from: number | null, to: number | null, negated = false): RatingChip => ({
  field: "rating",
  negated,
  condition: { kind: "range", from, to },
});

const artist = (...values: string[]): TextChip => ({ field: "artist", negated: false, values });
const recommender = (...values: string[]): TextChip => ({ field: "recommender", negated: false, values });
const type = (...values: string[]): TextChip => ({ field: "type", negated: false, values });

const title = (text: string, negated = false): Chip => ({ field: "title", negated, text });
const released = (from: number | null, to: number | null): Chip => ({ field: "released", from, to });
const reviewed = (from: string | null, to: string | null): Chip => ({ field: "reviewed", from, to });
const recommended = (from: string | null, to: string | null): Chip => ({ field: "recommended", from, to });

const owned = (value: boolean): Chip => ({ field: "ownedPhysically", value });
const inBacklog = (value: boolean): Chip => ({ field: "inBacklog", value });

const viewWith = (chip: Chip): ListView => ({ chips: [chip], sort: defaultSort });

describe("readView", () => {
  it("reads the search", () => {
    expect(readView("q=nas%20illmatic").q).toBe("nas illmatic");
  });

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

  it("reads artists and recommenders, exactly as written", () => {
    expect(readView("artist=Nas,Radiohead").chips).toEqual([artist("Nas", "Radiohead")]);
    expect(readView("recommender=!A%20friend").chips).toEqual([{ ...recommender("A friend"), negated: true }]);
    expect(readView("artist=dvsn").chips).toEqual([artist("dvsn")]);
  });

  it("reads an escaped comma, ! or backslash as part of a name", () => {
    expect(readView("artist=Tyler%5C,%20The%20Creator,%5C!!!").chips).toEqual([
      artist("Tyler, The Creator", "!!!"),
    ]);
    expect(readView("artist=!%5C!!!").chips).toEqual([{ ...artist("!!!"), negated: true }]);
    expect(readView("artist=AC%5C%5CDC").chips).toEqual([artist("AC\\DC")]);
  });

  it("reads an empty recommender as none", () => {
    expect(readView("recommender=").chips).toEqual([recommender("")]);
    expect(readView("recommender=!").chips).toEqual([{ ...recommender(""), negated: true }]);
    expect(readView("recommender=Mom,").chips).toEqual([recommender("Mom", "")]);
  });

  it("keeps a chip per field, in the URL's order", () => {
    expect(readView("recommender=Mom&artist=Nas&rating=9").chips).toEqual([
      recommender("Mom"),
      artist("Nas"),
      exactly(9),
    ]);
  });

  it("reads types as a row shows them", () => {
    expect(readView("type=Mixtape,EP").chips).toEqual([type("Mixtape", "EP")]);
    expect(readView("type=!Single").chips).toEqual([{ ...type("Single"), negated: true }]);
  });

  it.each([
    "artist=",
    "artist=!",
    "artist=Nas,",
    "artist=Nas%5C",
    "artist=N%5Cas",
    "recommender=Mom%5C",
    "type=",
    "type=!",
    "type=Album,",
  ])(
    "drops a text chip it can't parse: %s",
    (query) => {
      expect(readView(query).chips).toEqual([]);
    },
  );

  it("reads a title as the part of it to match", () => {
    expect(readView("title=good%20kid").chips).toEqual([title("good kid")]);
    expect(readView("title=!ill").chips).toEqual([title("ill", true)]);
    expect(readView("title=kid%5C,%20m").chips).toEqual([title("kid, m")]);
    expect(readView("title=%5C!!!").chips).toEqual([title("!!!")]);
  });

  it.each(["title=", "title=!", "title=kid,m", "title=ill%5C"])("drops a title chip it can't parse: %s", (query) => {
    expect(readView(query).chips).toEqual([]);
  });

  it("reads release years and dates reviewed as ranges", () => {
    expect(readView("released=1990..").chips).toEqual([released(1990, null)]);
    expect(readView("released=..1999").chips).toEqual([released(null, 1999)]);
    expect(readView("released=1990..1999").chips).toEqual([released(1990, 1999)]);
    expect(readView("reviewed=2026-01-01..").chips).toEqual([reviewed("2026-01-01", null)]);
    expect(readView("reviewed=..2026-03-31").chips).toEqual([reviewed(null, "2026-03-31")]);
    expect(readView("reviewed=2026-01-01..2026-03-31").chips).toEqual([reviewed("2026-01-01", "2026-03-31")]);
  });

  // Named as on the Backlog, where it is the same field (ADR-0013).
  it("reads dates recommended as a range", () => {
    expect(readView("recommended=2025-12-01..").chips).toEqual([recommended("2025-12-01", null)]);
    expect(readView("recommended=..2025-12-31").chips).toEqual([recommended(null, "2025-12-31")]);
    expect(readView("recommended=2025-12-01..2025-12-31").chips).toEqual([recommended("2025-12-01", "2025-12-31")]);
  });

  it.each(["recommended=2026", "recommended=2026-02-30..", "recommended=.."])(
    "drops a date recommended chip it can't parse: %s",
    (query) => {
      expect(readView(query).chips).toEqual([]);
    },
  );

  it("reads a sort by date recommended in either direction", () => {
    expect(readView("sort=recommended").sort).toEqual({ key: "recommended", descending: false });
    expect(readView("sort=-recommended").sort).toEqual({ key: "recommended", descending: true });
  });

  it.each([
    "released=1995",
    "released=..",
    "released=95..",
    "released=1999..1990",
    "released=!1990..",
    "released=1990-01-01..",
    "released=1990..1995..2000",
    "reviewed=2026-01-01",
    "reviewed=..",
    "reviewed=2026-13-01..",
    "reviewed=2026-02-30..",
    "reviewed=..2026-1-1",
    "reviewed=2026-03-01..2026-02-01",
    "reviewed=!2026-01-01..",
    "reviewed=2026..",
  ])("drops a range chip it can't parse: %s", (query) => {
    expect(readView(query).chips).toEqual([]);
  });

  it("reads Owned Physically and In Backlog as yes or no", () => {
    expect(readView("ownedPhysically=yes").chips).toEqual([owned(true)]);
    expect(readView("ownedPhysically=no").chips).toEqual([owned(false)]);
    expect(readView("inBacklog=yes&~ownedPhysically=no").chips).toEqual([inBacklog(true), { ...owned(false), off: true }]);
  });

  it.each(["ownedPhysically=", "ownedPhysically=true", "ownedPhysically=Yes", "ownedPhysically=!yes", "inBacklog=yes,no", "redux=yes"])(
    "drops a yes or no chip it can't parse: %s",
    (query) => {
      expect(readView(query).chips).toEqual([]);
    },
  );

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

  it("reads a ~ before the field as a chip switched off", () => {
    expect(readView("~rating=9,10").chips).toEqual([{ ...exactly(9, 10), off: true }]);
    expect(readView("~artist=!Nas").chips).toEqual([{ ...artist("Nas"), negated: true, off: true }]);
    expect(readView("%7Erecommender=").chips).toEqual([{ ...recommender(""), off: true }]);
  });

  it("keeps only the first chip for a field, whether on or off", () => {
    expect(readView("~rating=9&rating=4").chips).toEqual([{ ...exactly(9), off: true }]);
    expect(readView("rating=9&~rating=4").chips).toEqual([exactly(9)]);
  });

  it.each(["~rating=11", "~genre=rap", "~~rating=9", "~=9", "~sort=rating"])(
    "drops a switched-off chip it can't parse: %s",
    (query) => {
      expect(readView(query).chips).toEqual([]);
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

  it("escapes what would otherwise read as a separator or a not", () => {
    expect(writeView(viewWith(artist("Tyler, The Creator", "!!!", "AC\\DC")))).toBe(
      "artist=Tyler%5C,%20The%20Creator,%5C!!!,AC%5C%5CDC",
    );
    expect(writeView(viewWith({ ...artist("!!!"), negated: true }))).toBe("artist=!%5C!!!");
  });

  it("writes none as an empty recommender", () => {
    expect(writeView(viewWith(recommender("Mom", "")))).toBe("recommender=Mom,");
    expect(writeView(viewWith({ ...recommender(""), negated: true }))).toBe("recommender=!");
  });

  it("writes nothing for no chips and the default sort", () => {
    expect(writeView({ chips: [], sort: defaultSort })).toBe("");
  });

  it("round-trips the search as it was typed", () => {
    const view: ListView = { chips: [exactly(9)], q: "50% off, !", sort: defaultSort };

    expect(readView(writeView(view))).toEqual(view);
  });

  it("leaves a search of nothing but space out", () => {
    expect(writeView({ chips: [], q: "  ", sort: defaultSort })).toBe("");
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
    "artist=Nas,Tyler%5C,%20The%20Creator",
    "artist=!%5C!!!",
    "recommender=",
    "recommender=!A%20friend,",
    "sort=artist",
    "sort=-recommender",
    "recommender=Mom&artist=Nas&sort=-artist",
    "type=Mixtape,Album",
    "type=!Single&sort=type",
    "~type=EP&sort=-type",
    "~rating=9,10",
    "~artist=!Nas&rating=4..6",
    "rating=9&~recommender=&sort=rating",
    "title=good%20kid&sort=title",
    "title=!kid%5C,%20m",
    "title=%5C!!!",
    "released=1990..&sort=-released",
    "~released=..1999",
    "released=1990..1999&reviewed=2026-01-01..2026-03-31",
    "~reviewed=..2026-03-31&sort=released",
    "ownedPhysically=yes&inBacklog=no&sort=-ownedPhysically",
    "~inBacklog=yes&sort=inBacklog",
    "q=nas%20illmatic",
    "rating=9&q=50%25%20off%2C%20!&sort=-rating",
  ])(
    "round-trips %s",
    (query) => {
      expect(writeView(readView(query))).toBe(query);
    },
  );
});

describe("apiQuery", () => {
  const firstPage = "page=1&size=100";

  it("is the URL's own query, less what couldn't be parsed", () => {
    expect(apiQuery(readView("genre=rap&rating=9,10"))).toBe(`rating=9,10&${firstPage}`);
  });

  it("carries the sort, and drops one it couldn't parse", () => {
    expect(apiQuery(readView("sort=-rating"))).toBe(`sort=-rating&${firstPage}`);
    expect(apiQuery(readView("rating=9&sort=genre"))).toBe(`rating=9&${firstPage}`);
  });

  it("sends the search with the chips that are on", () => {
    expect(apiQuery(readView("~artist=Nas&rating=9&q=friend&sort=-rating"))).toBe(
      `rating=9&q=friend&sort=-rating&${firstPage}`,
    );
  });

  it("drops a search of nothing but space", () => {
    expect(apiQuery(readView("q=%20%20"))).toBe(firstPage);
  });

  it("leaves out chips switched off", () => {
    expect(apiQuery(readView("~rating=9,10"))).toBe(firstPage);
    expect(apiQuery(readView("~artist=Nas&rating=9&~recommender=Mom&sort=-rating"))).toBe(
      `rating=9&sort=-rating&${firstPage}`,
    );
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
    [artist("Nas"), "Artist is Nas"],
    [{ ...artist("Nas", "Radiohead"), negated: true }, "Artist is not Nas or Radiohead"],
    [recommender("Mom", "Dad", ""), "Recommender is Mom, Dad or none"],
    [{ ...recommender(""), negated: true }, "Recommender is not none"],
    [type("Album", "EP"), "Type is Album or EP"],
    [{ ...type("Single"), negated: true }, "Type is not Single"],
    [title("kid"), "Title contains kid"],
    [title("kid", true), "Title does not contain kid"],
    [released(1990, null), "Release year is ≥ 1990"],
    [released(null, 1999), "Release year is ≤ 1999"],
    [released(1990, 1999), "Release year is 1990–1999"],
    [released(2004, 2004), "Release year is 2004"],
    [reviewed("2026-01-03", null), "Date reviewed is ≥ 3 Jan 2026"],
    [reviewed(null, "2026-03-31"), "Date reviewed is ≤ 31 Mar 2026"],
    [reviewed("2026-01-03", "2026-03-31"), "Date reviewed is 3 Jan 2026–31 Mar 2026"],
    [reviewed("2026-01-03", "2026-01-03"), "Date reviewed is 3 Jan 2026"],
    [recommended("2025-12-01", null), "Date recommended is ≥ 1 Dec 2025"],
    [owned(true), "Owned physically is yes"],
    [owned(false), "Owned physically is no"],
    [inBacklog(true), "In Backlog is yes"],
    [inBacklog(false), "In Backlog is no"],
  ])("names %j as %s", (chip, label) => {
    expect(chipLabel(chip)).toBe(label);
  });
});

describe("sortBy", () => {
  it("starts each key at its top end", () => {
    expect(sortBy("rating")).toEqual({ key: "rating", descending: true });
    expect(sortBy("reviewed")).toEqual({ key: "reviewed", descending: true });
  });

  it("starts names at A", () => {
    expect(sortBy("artist")).toEqual({ key: "artist", descending: false });
    expect(sortBy("recommender")).toEqual({ key: "recommender", descending: false });
    expect(sortBy("type")).toEqual({ key: "type", descending: false });
    expect(sortBy("title")).toEqual({ key: "title", descending: false });
  });

  it("starts release dates at the newest", () => {
    expect(sortBy("released")).toEqual({ key: "released", descending: true });
  });

  it("starts dates recommended at the newest", () => {
    expect(sortBy("recommended")).toEqual({ key: "recommended", descending: true });
  });

  it("starts yes or no keys at yes", () => {
    expect(sortBy("ownedPhysically")).toEqual({ key: "ownedPhysically", descending: true });
    expect(sortBy("inBacklog")).toEqual({ key: "inBacklog", descending: true });
  });
});

describe("rowDetail", () => {
  const review = { rating: 9, dateReviewed: "2026-01-03", recommender: "A friend" } as Review;

  it("shows the date reviewed when sorting by it, either way", () => {
    expect(rowDetail(review, defaultSort)).toBe("Sat · 3 Jan 2026");
    expect(rowDetail(review, { key: "reviewed", descending: false })).toBe("Sat · 3 Jan 2026");
  });

  it("adds nothing for the rating or artist, which every row already shows", () => {
    expect(rowDetail(review, { key: "rating", descending: true })).toBeUndefined();
    expect(rowDetail(review, { key: "artist", descending: false })).toBeUndefined();
  });

  it("shows the recommender when sorting by it, or that there wasn't one", () => {
    expect(rowDetail(review, { key: "recommender", descending: false })).toBe("A friend");
    expect(rowDetail({ ...review, recommender: "" }, { key: "recommender", descending: false })).toBe(
      "No recommender",
    );
  });

  it("adds nothing for a type the row already shows, and says when there is none", () => {
    const typed = { ...review, project: { type: "Mixtape" } } as Review;
    expect(rowDetail(typed, { key: "type", descending: false })).toBeUndefined();
    expect(rowDetail({ ...typed, project: { type: null } } as Review, { key: "type", descending: true })).toBe(
      "No type",
    );
  });

  it("adds nothing for the title, which every row already shows", () => {
    expect(rowDetail(review, { key: "title", descending: false })).toBeUndefined();
  });

  it("adds nothing for Owned Physically or In Backlog, which every row marks", () => {
    expect(rowDetail(review, { key: "ownedPhysically", descending: true })).toBeUndefined();
    expect(rowDetail(review, { key: "inBacklog", descending: false })).toBeUndefined();
  });

  it("shows the date recommended when sorting by it, either way, or that there wasn't one", () => {
    const dated = { ...review, dateRecommended: "2025-12-25" };
    expect(rowDetail(dated, { key: "recommended", descending: true })).toBe("Thu · 25 Dec 2025");
    expect(rowDetail(dated, { key: "recommended", descending: false })).toBe("Thu · 25 Dec 2025");
    expect(rowDetail({ ...review, dateRecommended: null }, { key: "recommended", descending: true })).toBe(
      "No date recommended",
    );
    expect(rowDetail(dated, { key: "rating", descending: true })).toBeUndefined();
  });

  it("shows a release date more precise than the row's year, or that there isn't one", () => {
    const dated = (firstReleaseDate: string | null) => ({ ...review, project: { firstReleaseDate } }) as Review;
    const byRelease = { key: "released", descending: true } as const;
    expect(rowDetail(dated("1994-09-13"), byRelease)).toBe("13 Sep 1994");
    expect(rowDetail(dated("1994-09"), byRelease)).toBe("Sep 1994");
    expect(rowDetail(dated("1994"), byRelease)).toBeUndefined();
    expect(rowDetail(dated(null), byRelease)).toBe("No release date");
  });
});

describe("tileDetail", () => {
  const review = {
    dateReviewed: "2026-01-03",
    project: { type: "Mixtape", firstReleaseDate: "2013" },
  } as Review;

  it("shows what a row does when sorting by something neither shows", () => {
    expect(tileDetail(review, defaultSort)).toBe("Sat · 3 Jan 2026");
    expect(tileDetail(review, { key: "rating", descending: true })).toBeUndefined();
  });

  it("shows the type and year when sorting by them, which only a row already shows", () => {
    expect(tileDetail(review, { key: "type", descending: false })).toBe("Mixtape");
    expect(tileDetail(review, { key: "released", descending: true })).toBe("2013");
  });

  it("says so when there is no type or release date", () => {
    const bare = { ...review, project: { type: null, firstReleaseDate: null } } as Review;
    expect(tileDetail(bare, { key: "type", descending: false })).toBe("No type");
    expect(tileDetail(bare, { key: "released", descending: true })).toBe("No release date");
  });
});

describe("reviewMonths", () => {
  const on = (dateReviewed: string) => ({ dateReviewed }) as Review;

  it("groups neighbours reviewed in the same month, in the order given", () => {
    const [a, b, c] = [on("2026-12-20"), on("2026-12-01"), on("2026-11-30")];
    expect(reviewMonths([a, b, c])).toEqual([
      { month: "December 2026", reviews: [a, b] },
      { month: "November 2026", reviews: [c] },
    ]);
  });

  it("tells the same month of two years apart", () => {
    expect(reviewMonths([on("2026-01-05"), on("2025-01-05")])?.map(({ month }) => month)).toEqual([
      "January 2026",
      "January 2025",
    ]);
  });

  it("has no groups for Reviews in another order, where a month would come up twice", () => {
    expect(reviewMonths([on("2026-12-20"), on("2026-11-30"), on("2026-12-01")])).toBeUndefined();
  });

  it("has no groups for no Reviews", () => {
    expect(reviewMonths([])).toEqual([]);
  });
});

describe("paging", () => {
  it("reads the page and size from the URL", () => {
    expect(readView("page=3&size=25")).toEqual({ chips: [], sort: defaultSort, page: 3, size: 25 });
  });

  it("drops a page or size it couldn't parse, as it does a stale chip", () => {
    for (const query of ["page=0", "page=-1", "page=x", "page=1.5", "page=", "page=99999999", "size=50", "size=all"]) {
      expect(readView(query)).toEqual({ chips: [], sort: defaultSort });
    }
  });

  it("leaves page 1 and size 100 out of the URL", () => {
    expect(writeView({ chips: [], sort: defaultSort, page: 1, size: 100 })).toBe("");
  });

  it("writes any other page and size, and reads them back", () => {
    const view: ListView = { chips: [exactly(9)], sort: sortBy("rating"), q: "nas", page: 3, size: 25 };
    expect(writeView(view)).toBe("rating=9&q=nas&sort=-rating&page=3&size=25");
    expect(readView(writeView(view))).toEqual(view);
  });

  it("always sends a page and size to the API, whatever the URL leaves out", () => {
    expect(apiQuery(readView(""))).toBe("page=1&size=100");
    expect(apiQuery(readView("rating=9&page=2&size=500"))).toBe("rating=9&page=2&size=500");
    expect(apiQuery({ ...readView("page=4"), size: 25 })).toBe("page=4&size=25");
  });

  it("goes back to page 1 when the filters, search, sort or size change", () => {
    const onPage3 = readView("page=3&size=25");
    expect(changeView(onPage3, { chips: [exactly(9)] })).toEqual({ chips: [exactly(9)], sort: defaultSort, size: 25 });
    expect(changeView(onPage3, { q: "nas" }).page).toBeUndefined();
    expect(changeView(onPage3, { sort: sortBy("rating") }).page).toBeUndefined();
    expect(changeView(onPage3, { size: 500 })).toEqual({ chips: [], sort: defaultSort, size: 500 });
  });

  it("takes the size from the URL, then the remembered size, then 100", () => {
    expect(pageSize(readView("size=25"), "500")).toBe(25);
    expect(pageSize(readView(""), "500")).toBe(500);
    expect(pageSize(readView(""), null)).toBe(100);
    expect(pageSize(readView(""), "50")).toBe(100);
  });

  it("names the rows on screen and how many there are", () => {
    expect(rangeLabel(2, 100, 342)).toBe("101–200 of 342");
    expect(rangeLabel(4, 100, 342)).toBe("301–342 of 342");
    expect(rangeLabel(1, 25, 1)).toBe("1 of 1");
  });

  it("finds the last page, which an empty list still has", () => {
    expect(lastPage(342, 100)).toBe(4);
    expect(lastPage(300, 100)).toBe(3);
    expect(lastPage(0, 100)).toBe(1);
  });

  it("shortens a long run of pages with ellipses around the current one", () => {
    expect(pageLinks(1, 3)).toEqual([1, 2, 3]);
    expect(pageLinks(1, 10)).toEqual([1, 2, "…", 10]);
    expect(pageLinks(5, 10)).toEqual([1, "…", 4, 5, 6, "…", 10]);
    expect(pageLinks(10, 10)).toEqual([1, "…", 9, 10]);
    expect(pageLinks(3, 10)).toEqual([1, 2, 3, 4, "…", 10]);
  });
});
