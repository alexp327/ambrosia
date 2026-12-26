import { describe, expect, it } from "vitest";
import { addedOn, carriedFromBacklog, recommendation } from "./backlog";

describe("recommendation", () => {
  it("names who and when", () => {
    expect(recommendation({ recommender: "Dad", dateRecommended: "2026-09-12" })).toEqual(["From Dad", ", 12 Sep 2026"]);
  });

  it("leaves out whichever isn't known", () => {
    expect(recommendation({ recommender: "Dad", dateRecommended: null })).toEqual(["From Dad", ""]);
    expect(recommendation({ recommender: "", dateRecommended: "2026-09-12" })).toEqual(["Recommended", " 12 Sep 2026"]);
  });

  it("says when nobody was noted", () => {
    expect(recommendation({ recommender: "", dateRecommended: null })).toEqual(["No recommender", ""]);
  });
});

describe("addedOn", () => {
  // The server stamps an instant; the reviewer reads the day it was on their
  // own calendar, which late in the evening west of Greenwich is not UTC's.
  it("reads an instant as the local day it fell on", () => {
    const evening = new Date(2026, 9, 3, 23, 30);

    expect(addedOn(evening.toISOString())).toBe("3 Oct 2026");
  });
});

describe("carriedFromBacklog", () => {
  // Known when it was backlogged, so a first Review needn't ask again.
  it("is the Recommender and Date Recommended of the entry", () => {
    expect(carriedFromBacklog({ recommender: "A friend", dateRecommended: "2025-12-25" })).toEqual({
      recommender: "A friend",
      dateRecommended: "2025-12-25",
    });
  });

  it("carries a Recommender without a day, as empty", () => {
    expect(carriedFromBacklog({ recommender: "Mom", dateRecommended: null })).toEqual({
      recommender: "Mom",
      dateRecommended: "",
    });
  });

  it("is empty for an entry with neither", () => {
    expect(carriedFromBacklog({ recommender: "", dateRecommended: null })).toEqual({
      recommender: "",
      dateRecommended: "",
    });
  });

  it("is empty for a Project not in the Backlog", () => {
    expect(carriedFromBacklog(null)).toEqual({ recommender: "", dateRecommended: "" });
  });
});
