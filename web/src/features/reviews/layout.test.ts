import { describe, expect, it } from "vitest";
import { layoutOf } from "./layout";

describe("layoutOf", () => {
  it("is the list on a phone and covers on a desktop until one is picked", () => {
    expect(layoutOf(null, false)).toBe("list");
    expect(layoutOf(null, true)).toBe("covers");
  });

  it("is the one picked, on either", () => {
    expect(layoutOf("covers", false)).toBe("covers");
    expect(layoutOf("list", true)).toBe("list");
  });

  // Storage holds whatever was last put there, so it can't be trusted to be ours.
  it("ignores a stored value it doesn't know", () => {
    expect(layoutOf("mosaic", false)).toBe("list");
  });
});
