import { expect, test } from "vitest";

// Throwaway: proves a red check blocks a merge (#16). Never merge.
test("deliberately fails", () => {
  expect(true).toBe(false);
});
