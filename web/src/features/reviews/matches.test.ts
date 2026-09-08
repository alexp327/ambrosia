import { describe, expect, it } from "vitest";
import type { Project } from "../../lib/api";
import { matchesText } from "./matches";

const illmatic = {
  id: "1",
  musicBrainzId: "2",
  artist: "Nas",
  title: "Illmatic",
  type: "Album",
  primaryType: "Album",
  secondaryTypes: [],
  firstReleaseDate: "1994-04-15",
  genres: [],
  coverArtUrl: null,
} satisfies Project;

describe("matchesText", () => {
  it("keeps everything when nothing has been typed", () => {
    expect(matchesText(illmatic, "")).toBe(true);
  });

  it("keeps everything when only whitespace has been typed", () => {
    expect(matchesText(illmatic, "   ")).toBe(true);
  });

  it("matches part of the title", () => {
    expect(matchesText(illmatic, "matic")).toBe(true);
  });

  it("matches part of the artist", () => {
    expect(matchesText(illmatic, "na")).toBe(true);
  });

  it("ignores case", () => {
    expect(matchesText(illmatic, "ILLMATIC")).toBe(true);
  });

  it("ignores the spaces around what was typed", () => {
    expect(matchesText(illmatic, "  Nas  ")).toBe(true);
  });

  it("does not match something in neither artist nor title", () => {
    expect(matchesText(illmatic, "radiohead")).toBe(false);
  });

  // Artist and title are searched as one string, so a needle spanning the two
  // is a match — worth pinning down, because it is not obvious either way.
  it("matches across the artist and the title", () => {
    expect(matchesText(illmatic, "Nas Ill")).toBe(true);
  });
});
