import { describe, expect, it } from "vitest";
import { pickAtRandom, roll } from "./random";

const entry = (id: string) => ({ project: { id } });

describe("pickAtRandom", () => {
  const entries = [entry("a"), entry("b"), entry("c"), entry("d")];

  // A random source that lands in each quarter of [0, 1) picks each of the four.
  it("is uniform over the entries", () => {
    expect(pickAtRandom(entries, undefined, () => 0)).toBe("a");
    expect(pickAtRandom(entries, undefined, () => 0.26)).toBe("b");
    expect(pickAtRandom(entries, undefined, () => 0.5)).toBe("c");
    expect(pickAtRandom(entries, undefined, () => 0.999)).toBe("d");
  });

  // Roll again: the three left share the odds, and the one on screen has none.
  it("never picks the entry it excludes", () => {
    expect(pickAtRandom(entries, "b", () => 0)).toBe("a");
    expect(pickAtRandom(entries, "b", () => 0.34)).toBe("c");
    expect(pickAtRandom(entries, "b", () => 0.999)).toBe("d");
  });

  it("picks nothing from nothing", () => {
    expect(pickAtRandom([], undefined, () => 0)).toBeUndefined();
  });

  it("picks the only entry there is", () => {
    expect(pickAtRandom([entry("a")], undefined, () => 0.999)).toBe("a");
  });

  // Rolling again on the only entry in the filter has nowhere else to go.
  it("picks nothing when the only entry is excluded", () => {
    expect(pickAtRandom([entry("a")], "a", () => 0)).toBeUndefined();
  });
});

describe("roll", () => {
  const entries = [entry("a"), entry("b")];

  // Onto the picked entry's page, keeping the query so Roll again picks from
  // the same filters.
  it("goes to the picked entry, carrying the query it was picked from", () => {
    expect(roll(entries, "type=Album&sort=title", undefined, () => 0.5)).toBe(
      "/backlog/b?roll=type%3DAlbum%26sort%3Dtitle",
    );
  });

  it("never goes to the entry it excludes", () => {
    expect(roll(entries, "", "a", () => 0)).toBe("/backlog/b?roll=");
  });

  // The list hasn't loaded, or nothing else is left in it.
  it("goes nowhere with nothing to pick", () => {
    expect(roll(undefined, "", undefined, () => 0)).toBeUndefined();
    expect(roll([entry("a")], "", "a", () => 0)).toBeUndefined();
  });
});
