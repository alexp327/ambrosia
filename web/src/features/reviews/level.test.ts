import { describe, expect, it } from "vitest";
import { segmentColour } from "./level";

describe("segmentColour", () => {
  it("runs green through the low and middle of the bar", () => {
    for (const segment of [1, 2, 3, 4, 5, 6]) expect(segmentColour(segment)).toBe("green");
  });

  it("turns yellow as it nears the top", () => {
    expect(segmentColour(7)).toBe("yellow");
    expect(segmentColour(8)).toBe("yellow");
  });

  it("peaks red at the top", () => {
    expect(segmentColour(9)).toBe("red");
    expect(segmentColour(10)).toBe("red");
  });
});
