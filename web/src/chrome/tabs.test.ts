import { describe, expect, it } from "vitest";
import { activeTab } from "./tabs";

describe("activeTab", () => {
  it("makes Reviews active on the list", () => {
    expect(activeTab("/")).toBe("reviews");
  });

  it("makes Reviews active on a Review", () => {
    expect(activeTab("/reviews/0b8f3a52-5c1e-4f7e-9d0a-3f4b2c1d0e9f")).toBe("reviews");
  });

  // "new" would otherwise read as a Review id.
  it("makes New review active on the New review screen", () => {
    expect(activeTab("/reviews/new")).toBe("new");
  });

  it("makes the Redux Queue active on its own screen", () => {
    expect(activeTab("/redux")).toBe("reduxQueue");
  });

  // nginx serves the app for any path, so an unknown one still needs a tab.
  it("falls back to Reviews for an address it doesn't know", () => {
    expect(activeTab("/nowhere")).toBe("reviews");
  });
});
