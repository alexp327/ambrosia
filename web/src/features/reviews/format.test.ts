import { describe, expect, it } from "vitest";
import { releaseYear } from "./format";

describe("releaseYear", () => {
  it("reads the year from a full date", () => {
    expect(releaseYear("1994-04-15")).toBe("1994");
  });

  // MusicBrainz release dates are partial by design, so every precision has to
  // give the same answer.
  it("reads the year from a year and month", () => {
    expect(releaseYear("1994-09")).toBe("1994");
  });

  it("reads the year from a year on its own", () => {
    expect(releaseYear("1994")).toBe("1994");
  });

  it("has nothing to show for a project with no release date", () => {
    expect(releaseYear(null)).toBeNull();
  });
});
