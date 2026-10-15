import type { BacklogEntry } from "../../lib/api";
import { shortDate, toIsoDate } from "../../lib/date";

/**
 * How big the Backlog is, in the footer's words.
 */
export function backlogCount(size: number): string {
  return `${size} in the Backlog`;
}

/**
 * Which search results are already in the Backlog, by MusicBrainz identifier:
 * the one thing a candidate and a Project share (ADR-0001). Read off the
 * Backlog the client already holds, so a search costs no second request.
 */
export function backloggedIds(
  entries: readonly { project: Pick<BacklogEntry["project"], "musicBrainzId"> }[],
): ReadonlySet<string> {
  return new Set(entries.map((entry) => entry.project.musicBrainzId));
}

/**
 * What a first Review's Recommender and Date Recommended start as: those noted
 * when the Project was backlogged, so they're carried into the Review rather
 * than remembered and typed again. Empty when the Project isn't in the Backlog,
 * or the entry has none. Matched on the MusicBrainz identifier, so a search
 * result and a stored Project both find it.
 *
 * Only a first Review: revising one starts from what it recorded, and never
 * from the Backlog.
 */
export function carriedFromBacklog(
  entries: readonly (Pick<BacklogEntry, "recommender" | "dateRecommended"> & {
    project: Pick<BacklogEntry["project"], "musicBrainzId">;
  })[],
  musicBrainzId: string,
): { recommender: string; dateRecommended: string } {
  const entry = entries.find((candidate) => candidate.project.musicBrainzId === musicBrainzId);
  return { recommender: entry?.recommender ?? "", dateRecommended: entry?.dateRecommended ?? "" };
}

/**
 * The server stamps an instant; the reviewer reads the day it fell on in their
 * own calendar.
 */
export function addedOn(instant: string): string {
  return shortDate(toIsoDate(new Date(instant)));
}
