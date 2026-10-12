import { describe, expect, it } from "vitest";
import { activeTab } from "./tabs";

const reviewPath = "/reviews/0b8f3a52-5c1e-4f7e-9d0a-3f4b2c1d0e9f";

describe("activeTab", () => {
  it("makes Reviews active on the list", () => {
    expect(activeTab("/")).toBe("reviews");
  });

  it("makes Reviews active on a Review", () => {
    expect(activeTab(reviewPath)).toBe("reviews");
  });

  it("makes Search active on the Search screen", () => {
    expect(activeTab("/search")).toBe("search");
  });

  it("makes the Backlog active on its own screen", () => {
    expect(activeTab("/backlog")).toBe("backlog");
  });

  it("makes the Backlog active on one of its entries", () => {
    expect(activeTab("/backlog/0b8f3a52-5c1e-4f7e-9d0a-3f4b2c1d0e9f")).toBe("backlog");
  });

  // Revising a Review from its Backlog entry is still working through the Backlog.
  it("keeps the Backlog active on a Review opened from it", () => {
    expect(activeTab(reviewPath, { from: "backlog" })).toBe("backlog");
  });

  // Marking for redux is the Backlog now, so the old queue's address is no
  // tab's, and an old origin of it is not one this app names.
  it("has no tab for the old Redux Queue", () => {
    expect(activeTab("/redux")).toBe("reviews");
    expect(activeTab(reviewPath, { from: "reduxQueue" })).toBe("reviews");
  });

  // A direct link carries no origin.
  it("falls back to Reviews on a Review with no origin", () => {
    expect(activeTab(reviewPath, null)).toBe("reviews");
  });

  // Router state is whatever history holds, so it can't be trusted to be ours.
  it("ignores an origin it doesn't recognise", () => {
    expect(activeTab(reviewPath, { from: "nowhere" })).toBe("reviews");
  });

  // The origin says which tab a Review belongs to; a tab's own screen is that tab.
  it("ignores the origin away from a Review", () => {
    expect(activeTab("/", { from: "backlog" })).toBe("reviews");
    expect(activeTab("/search", { from: "backlog" })).toBe("search");
    expect(activeTab("/backlog", { from: "search" })).toBe("backlog");
  });

  // nginx serves the app for any path, so an unknown one still needs a tab.
  it("falls back to Reviews for an address it doesn't know", () => {
    expect(activeTab("/nowhere")).toBe("reviews");
  });
});
