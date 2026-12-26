import type { CandidateBacklogEntry } from "../../lib/api";
import { shortDate, toIsoDate } from "../../lib/date";

/**
 * What a first Review's Recommender and Date Recommended start as: those noted
 * when the Project was backlogged, so they're carried into the Review rather
 * than remembered and typed again. Empty when the Project isn't in the Backlog
 * (no entry), or the entry has none. The entry is the one a search result
 * carries, or the one the Review was opened from: neither needs the whole
 * Backlog.
 *
 * Only a first Review: revising one starts from what it recorded, and never
 * from the Backlog.
 */
export function carriedFromBacklog(
  entry: CandidateBacklogEntry | null,
): { recommender: string; dateRecommended: string } {
  return { recommender: entry?.recommender ?? "", dateRecommended: entry?.dateRecommended ?? "" };
}

/**
 * Who said to listen and when, on one line of a row: "From Dad, 12 Sep 2026".
 * Whichever isn't known is left out, and neither says so. In two parts, so a
 * long name can be cut short without taking the date with it.
 */
export function recommendation({ recommender, dateRecommended }: CandidateBacklogEntry): [who: string, when: string] {
  const date = dateRecommended === null ? "" : shortDate(dateRecommended);
  if (recommender === "") return date === "" ? ["No recommender", ""] : ["Recommended", ` ${date}`];
  return [`From ${recommender}`, date === "" ? "" : `, ${date}`];
}

/**
 * The server stamps an instant; the reviewer reads the day it fell on in their
 * own calendar.
 */
export function addedOn(instant: string): string {
  return shortDate(toIsoDate(new Date(instant)));
}
