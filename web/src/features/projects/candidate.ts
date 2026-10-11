import type { ProjectCandidate, PickedCandidate } from "../../lib/api";
import { releaseYear } from "../reviews/format";

/**
 * What can be reviewed: a search result, or a Project already stored — a
 * Backlog entry's, say. Everything a candidate says about the work, and
 * nothing about whether it has been reviewed, which a stored Project's
 * response doesn't carry.
 */
export type Reviewable = Omit<ProjectCandidate, "existingReviewId">;

/**
 * The candidate, stripped to what the API stores. A search result carries two
 * things a Project does not — the word a reviewer reads, and whether they have
 * already written about it — and posting those back would be inventing fields
 * the contract does not have.
 */
export function pickedCandidate(candidate: Reviewable): PickedCandidate {
  return {
    musicBrainzId: candidate.musicBrainzId,
    artist: candidate.artist,
    title: candidate.title,
    primaryType: candidate.primaryType,
    secondaryTypes: candidate.secondaryTypes,
    firstReleaseDate: candidate.firstReleaseDate,
    genres: candidate.genres,
  };
}

/**
 * What tells two similarly named releases apart on one line: artist, type and
 * year, in the order a person scans them.
 */
export function candidateFacts(candidate: Reviewable): string {
  return [candidate.artist, candidate.type, releaseYear(candidate.firstReleaseDate)]
    .filter(Boolean)
    .join(" · ");
}
