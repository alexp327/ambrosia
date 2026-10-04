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

  // "new" would otherwise read as a Review id.
  it("makes New review active on the New review screen", () => {
    expect(activeTab("/reviews/new")).toBe("new");
  });

  it("makes the Redux Queue active on its own screen", () => {
    expect(activeTab("/redux")).toBe("reduxQueue");
  });

  // A Review opened from the Redux Queue is still part of it.
  it("keeps the Redux Queue active on a Review opened from it", () => {
    expect(activeTab(reviewPath, { from: "reduxQueue" })).toBe("reduxQueue");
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
    expect(activeTab("/", { from: "reduxQueue" })).toBe("reviews");
    expect(activeTab("/reviews/new", { from: "reduxQueue" })).toBe("new");
  });

  // nginx serves the app for any path, so an unknown one still needs a tab.
  it("falls back to Reviews for an address it doesn't know", () => {
    expect(activeTab("/nowhere")).toBe("reviews");
  });
});
