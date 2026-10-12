import { describe, expect, it } from "vitest";
import { addedOn, backlogCount, backloggedIds, backlogRecommender } from "./backlog";

describe("backlogCount", () => {
  it("counts what's in the Backlog", () => {
    expect(backlogCount(3)).toBe("3 in the Backlog");
  });

  // The same words for one as for many: "1 in the Backlog" reads fine.
  it("reads the same for one", () => {
    expect(backlogCount(1)).toBe("1 in the Backlog");
  });

  it("says so when the Backlog is empty", () => {
    expect(backlogCount(0)).toBe("0 in the Backlog");
  });
});

describe("backloggedIds", () => {
  it("collects the MusicBrainz identifier of every entry's Project", () => {
    const ids = backloggedIds([
      { project: { musicBrainzId: "a" } },
      { project: { musicBrainzId: "b" } },
    ]);

    expect(ids.has("a")).toBe(true);
    expect(ids.has("b")).toBe(true);
    expect(ids.has("c")).toBe(false);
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

describe("backlogRecommender", () => {
  const entries = [
    { project: { musicBrainzId: "a" }, recommender: "A friend" },
    { project: { musicBrainzId: "b" }, recommender: "" },
  ];

  // Known when it was backlogged, so a new Review needn't ask again.
  it("is the Recommender of the entry for that Project", () => {
    expect(backlogRecommender(entries, "a")).toBe("A friend");
  });

  it("is empty for an entry with none", () => {
    expect(backlogRecommender(entries, "b")).toBe("");
  });

  it("is empty for a Project not in the Backlog", () => {
    expect(backlogRecommender(entries, "c")).toBe("");
  });
});
