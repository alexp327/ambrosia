import { describe, expect, it } from "vitest";
import type { ProjectCandidate } from "../../lib/api";
import { candidateFacts, pickedCandidate, withBacklogEntry } from "./candidate";

const dummy: ProjectCandidate = {
  musicBrainzId: "1a2b3c4d-5e6f-4a7b-8c9d-0e1f2a3b4c5d",
  artist: "Portishead",
  title: "Dummy",
  type: "Album",
  primaryType: "Album",
  secondaryTypes: [],
  firstReleaseDate: "1994-08-22",
  genres: ["trip hop"],
  coverArtUrl: null,
  existingReviewId: null,
  backlogEntry: null,
};

describe("pickedCandidate", () => {
  it("keeps everything the API stores", () => {
    expect(pickedCandidate(dummy)).toEqual({
      musicBrainzId: dummy.musicBrainzId,
      artist: "Portishead",
      title: "Dummy",
      primaryType: "Album",
      secondaryTypes: [],
      firstReleaseDate: "1994-08-22",
      genres: ["trip hop"],
    });
  });

  it("drops what the API derives or answers for itself", () => {
    const posted = pickedCandidate(dummy) as Record<string, unknown>;

    expect(posted).not.toHaveProperty("type");
    expect(posted).not.toHaveProperty("existingReviewId");
    expect(posted).not.toHaveProperty("backlogEntry");
  });
});

describe("candidateFacts", () => {
  it("reads as artist, type and year", () => {
    expect(candidateFacts(dummy)).toBe("Portishead · Album · 1994");
  });

  it("leaves out what the catalogue did not supply", () => {
    expect(candidateFacts({ ...dummy, type: null, firstReleaseDate: null })).toBe("Portishead");
  });
});

describe("withBacklogEntry", () => {
  const third: ProjectCandidate = { ...dummy, musicBrainzId: "9f8e7d6c-5b4a-4f3e-8d2c-1b0a9f8e7d6c", title: "Third" };

  // Marked as soon as it's added, without asking the catalogue again.
  it("marks the result the entry was added for, and only that one", () => {
    const marked = withBacklogEntry([dummy, third], {
      project: { musicBrainzId: dummy.musicBrainzId },
      recommender: "A friend",
      dateRecommended: "2025-12-25",
    });

    expect(marked[0]?.backlogEntry).toEqual({ recommender: "A friend", dateRecommended: "2025-12-25" });
    expect(marked[1]?.backlogEntry).toBeNull();
  });

  it("leaves results without that Project as they were", () => {
    expect(
      withBacklogEntry([third], {
        project: { musicBrainzId: dummy.musicBrainzId },
        recommender: "",
        dateRecommended: null,
      }),
    ).toEqual([third]);
  });
});
