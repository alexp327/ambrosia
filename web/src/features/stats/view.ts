import type { components } from "../../lib/api-types";
import { monthAndYear, toIsoDate } from "../../lib/date";
import { defaultSort, writeView, type Chip } from "../reviews/view";

/**
 * What the Stats page is showing, and where each of its numbers leads. The URL
 * is the only copy of the view, as a list's is, so back and reload restore it.
 */

type Period = components["schemas"]["PeriodCount"];
export type NameRanking = components["schemas"]["NameRanking"];

/** What the Artist and Recommender rankings are ordered by: how many, or how good. */
export type Order = "reviews" | "average";

/** `year` is the one the page is for, null being all time. */
export type StatsView = { year: number | null; order: Order };

/**
 * A year that isn't one is dropped, as a list drops a stale chip, so a
 * hand-edited address opens the page rather than being refused by the API.
 */
export function readStatsView(params: URLSearchParams): StatsView {
  const year = params.get("year") ?? "";
  return {
    year: /^\d{4}$/.test(year) ? Number(year) : null,
    order: params.get("order") === "average" ? "average" : "reviews",
  };
}

/** The view as a query string, without the `?`, leaving out all time and the usual order. */
export function writeStatsView({ year, order }: StatsView): string {
  return [
    ...(year === null ? [] : [`year=${fourDigits(year)}`]),
    ...(order === "average" ? ["order=average"] : []),
  ].join("&");
}

/** The API takes a year only as four digits, the first century's included. */
export function fourDigits(year: number): string {
  return String(year).padStart(4, "0");
}

/**
 * The Reviews behind a number, as the list's own query string: written by the
 * list, so a name with a comma or a leading `!` is escaped as it reads them.
 * The year picked comes too, because the number was counted within it.
 */
export function reviewsBehind(chip: Chip, year: number | null): string {
  const within: Chip[] =
    year === null ? [] : [{ field: "reviewed", from: `${fourDigits(year)}-01-01`, to: `${fourDigits(year)}-12-31` }];
  return writeView({ chips: [chip, ...within], sort: defaultSort });
}

export function ratingChip(rating: number): Chip {
  return { field: "rating", negated: false, condition: { kind: "values", values: [rating] } };
}

export function nameChip(field: "artist" | "recommender", name: string): Chip {
  return { field, negated: false, values: [name] };
}

export function decadeChip(decade: number): Chip {
  return { field: "released", from: decade, to: decade + 9 };
}

/** The first day of the month to its last. */
export function monthChip(year: number, month: number): Chip {
  const start = `${fourDigits(year)}-${String(month).padStart(2, "0")}`;
  const days = Number(toIsoDate(new Date(year, month, 0)).slice(-2));
  return { field: "reviewed", from: `${start}-01`, to: `${start}-${days}` };
}

export function reviewCount(count: number): string {
  return `${count} ${count === 1 ? "review" : "reviews"}`;
}

/** Already rounded by the API; this only keeps the ".0". */
export function oneDecimal(average: number): string {
  return average.toFixed(1);
}

/**
 * A period's column: what is written under it, and what it is called aloud. A
 * month is its first letter, a year its last two digits, so twelve or more fit
 * across a phone.
 */
export function periodLabel({ year, month, reviews }: Period): { label: string; name: string } {
  if (month === null) {
    return { label: `’${fourDigits(year).slice(-2)}`, name: `${year}: ${reviewCount(reviews)}` };
  }
  const named = monthAndYear(`${fourDigits(year)}-${month}-1`);
  return { label: named[0], name: `${named}: ${reviewCount(reviews)}` };
}

/**
 * What stands under a ranking of names, or in place of one with nobody in it:
 * the fewest Reviews that count, where that is more than one, and how many
 * Reviews had no name to rank.
 */
export function rankingNote(
  kind: "artist" | "recommender",
  { minimum, standings }: NameRanking,
  unnamed: number,
  year: number | null,
): string {
  const within = year === null ? "" : ` in ${year}`;
  const left = unnamed === 0 ? [] : [`${reviewCount(unnamed)} had none.`];

  if (standings.length > 0) {
    return [...(minimum > 1 ? [`With ${minimum} or more reviews.`] : []), ...left].join(" ");
  }
  // Nobody at all: every Review went without, so counting them adds nothing.
  if (minimum === 1) return `No review${within} has a ${kind}.`;
  return [`No ${kind} with ${minimum} reviews${within}.`, ...left].join(" ");
}

/** What stands under the decades, or in place of them. */
export function decadeNote(decades: number, undated: number, year: number | null): string {
  if (decades === 0) return `No review${year === null ? "" : ` in ${year}`} has a release date.`;
  return undated === 0 ? "" : `${reviewCount(undated)} had none.`;
}
