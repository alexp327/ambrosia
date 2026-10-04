import { describe, expect, it } from "vitest";
import { NEEDLE_SWEEP, needleAngle } from "./needle";

describe("needleAngle", () => {
  it("pins the needle hard left at 1 and hard right at 10", () => {
    expect(needleAngle(1)).toBe(-NEEDLE_SWEEP);
    expect(needleAngle(10)).toBe(NEEDLE_SWEEP);
  });

  it("stands the needle upright halfway between 1 and 10", () => {
    expect(needleAngle(5.5)).toBe(0);
  });

  it("moves the same distance for every step of the rating", () => {
    const step = needleAngle(2) - needleAngle(1);
    expect(needleAngle(8) - needleAngle(7)).toBeCloseTo(step);
  });

  // The meter is presentational: it never shows a rating the API would refuse,
  // but it must not fly off the dial if handed one.
  it("stops at the ends of the dial", () => {
    expect(needleAngle(0)).toBe(-NEEDLE_SWEEP);
    expect(needleAngle(11)).toBe(NEEDLE_SWEEP);
  });
});
