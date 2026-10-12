import { describe, expect, it } from "vitest";
import { pickAtRandom } from "./random";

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
