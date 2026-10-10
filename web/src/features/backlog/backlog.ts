import type { BacklogEntry } from "../../lib/api";
import { shortDate, toIsoDate } from "../../lib/date";

/**
 * How big the Backlog is, in the words the footer and the bar both use, so
 * the two never disagree.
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
 * The server stamps an instant; the reviewer reads the day it fell on in their
 * own calendar.
 */
export function dateAdded(instant: string): string {
  return shortDate(toIsoDate(new Date(instant)));
}
