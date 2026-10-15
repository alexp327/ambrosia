import { describe, expect, it } from "vitest";
import type { Review } from "../../lib/api";
import { emptyReview, valuesOf } from "./values";

const review = {
  id: "1",
  rating: 9,
  notes: "Notes",
  highlights: "The one with the bassline",
  recommender: "new release",
  dateReviewed: "2026-01-03",
  ownedPhysically: true,
  dateRecommended: "2025-12-25",
  inBacklog: true,
  project: {
    id: "2",
    musicBrainzId: "3",
    artist: "Nas",
    title: "Illmatic",
    type: "Album",
    primaryType: "Album",
    secondaryTypes: [],
    firstReleaseDate: "1994-04-15",
    genres: [],
    coverArtUrl: null,
  },
} satisfies Review;

describe("valuesOf", () => {
  it("carries every authored field into the form", () => {
    expect(valuesOf(review)).toEqual({
      rating: 9,
      notes: "Notes",
      highlights: "The one with the bassline",
      recommender: "new release",
      dateReviewed: "2026-01-03",
      ownedPhysically: true,
      dateRecommended: "2025-12-25",
    });
  });

  // The form's picker holds none as empty, as it holds no Recommender.
  it("reads no date recommended as empty", () => {
    expect(valuesOf({ ...review, dateRecommended: null }).dateRecommended).toBe("");
  });

  // The Project is not the reviewer's to edit, so it must not reach the form.
  it("leaves the project out", () => {
    expect(valuesOf(review)).not.toHaveProperty("project");
  });

  // Being in the Backlog is not part of the Review (ADR-0012): the form has no
  // control for it, and saving must not send one.
  it("leaves the Backlog out", () => {
    expect(valuesOf(review)).not.toHaveProperty("inBacklog");
  });
});

describe("emptyReview", () => {
  it("starts unrated-but-middling, with nothing written", () => {
    const values = emptyReview();

    expect(values.rating).toBe(5);
    expect(values.notes).toBe("");
    expect(values.highlights).toBe("");
    expect(values.recommender).toBe("");
    expect(values.dateRecommended).toBe("");
    expect(values.ownedPhysically).toBe(false);
  });

  // A date input only accepts yyyy-mm-dd, so anything else renders blank.
  it("is reviewed today, in the format the date input reads", () => {
    expect(emptyReview().dateReviewed).toMatch(/^\d{4}-\d{2}-\d{2}$/);
  });
});
