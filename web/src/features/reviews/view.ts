import type { Review } from "../../lib/api";
import { linerNoteDate } from "./date";

/**
 * The Reviews list's view — its filter chips and its sort — read from and
 * written to the URL. The URL is the only store: a bookmark, a reload and the
 * back button all see the same view because there is no other copy of it.
 *
 * The URL and the API share one vocabulary (ADR-0011), so the API request is
 * the URL's own query, less anything that could not be parsed. A stale or
 * hand-edited bookmark therefore opens the page with that chip dropped, rather
 * than the API refusing the whole request.
 *
 * Rating, the one field so far, is written as exact values (`9,10`) or a range
 * (`7..`, `..6`, `4..6`), with a leading `!` for "is not". The sort is one key,
 * ascending, or descending with a leading `-` (`sort=-rating`); the default,
 * newest reviewed first, is left out of the URL.
 */

export type RatingCondition =
  | { kind: "values"; values: number[] }
  /** An open end runs to the edge of the scale; at least one end is set. */
  | { kind: "range"; from: number | null; to: number | null };

export type Chip = { field: "rating"; negated: boolean; condition: RatingCondition };

export type SortKey = "reviewed" | "rating";

export type Sort = { key: SortKey; descending: boolean };

export type ListView = { chips: Chip[]; sort: Sort };

export const ratings = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10] as const;

/**
 * Every key the list can be sorted by, in the order the sort control offers
 * them, with each direction named the way a reviewer thinks of it. `detail`
 * is what a row adds when sorted by a key it doesn't already show, so the
 * order makes sense; a key without one is already on every row.
 */
export const sortKeys: readonly {
  key: SortKey;
  label: string;
  descending: string;
  ascending: string;
  detail?: (review: Review) => string;
}[] = [
  {
    key: "reviewed",
    label: "Date reviewed",
    descending: "Newest first",
    ascending: "Oldest first",
    detail: (review) => linerNoteDate(review.dateReviewed),
  },
  { key: "rating", label: "Rating", descending: "Highest first", ascending: "Lowest first" },
];

export const defaultSort: Sort = { key: "reviewed", descending: true };

/** A newly picked key starts at its top end: newest, highest. */
export function sortBy(key: SortKey): Sort {
  return { key, descending: true };
}

export function sortKeyOf(sort: Sort): (typeof sortKeys)[number] {
  return sortKeys.find(({ key }) => key === sort.key)!;
}

/** What a row shows for the sort, beyond what it always shows. */
export function rowDetail(review: Review, sort: Sort): string | undefined {
  return sortKeyOf(sort).detail?.(review);
}

export function readView(query: string | URLSearchParams): ListView {
  const params = new URLSearchParams(query);
  const chips: Chip[] = [];

  for (const [name, value] of params) {
    // One chip per field: a repeat would only be refused by the API.
    if (name !== "rating" || chips.some((chip) => chip.field === name)) continue;
    const chip = readRating(value);
    if (chip !== null) chips.push(chip);
  }

  const sort = params.get("sort");

  return { chips, sort: (sort !== null && readSort(sort)) || defaultSort };
}

/**
 * The view as a query string, without the `?`. Commas, dots and `!` are left
 * unescaped so the URL a reviewer bookmarks reads the way it was written,
 * which is why it is navigated to as a string rather than handed to
 * `URLSearchParams`, which would escape them.
 */
export function writeView(view: ListView): string {
  const { sort } = view;
  const isDefault = sort.key === defaultSort.key && sort.descending === defaultSort.descending;

  return [
    ...view.chips.map((chip) => `${chip.field}=${encodeURIComponent(writeRating(chip)).replaceAll("%2C", ",")}`),
    ...(isDefault ? [] : [`sort=${sort.descending ? "-" : ""}${sort.key}`]),
  ].join("&");
}

/** What the list asks the API for. Read back from the URL, so already parsed. */
export function apiQuery(view: ListView): string {
  return writeView(view);
}

/** The chip as a reviewer reads it: "Rating is not 4–6". */
export function chipLabel(chip: Chip): string {
  return `Rating ${chip.negated ? "is not" : "is"} ${describe(chip.condition)}`;
}

function describe(condition: RatingCondition): string {
  if (condition.kind === "values") {
    const { values } = condition;
    return values.length === 1 ? `${values[0]}` : `${values.slice(0, -1).join(", ")} or ${values.at(-1)}`;
  }
  const { from, to } = condition;
  if (to === null) return `≥ ${from}`;
  if (from === null) return `≤ ${to}`;
  return `${from}–${to}`;
}

function readRating(value: string): Chip | null {
  const negated = value.startsWith("!");
  const body = negated ? value.slice(1) : value;
  const bounds = body.split("..");

  let condition: RatingCondition | null = null;
  if (bounds.length === 1) {
    const values = body.split(",").map(readOne);
    if (values.every((rating) => rating !== null)) condition = { kind: "values", values };
  } else if (bounds.length === 2) {
    const [fromText, toText] = bounds;
    const from = fromText === "" ? null : readOne(fromText);
    const to = toText === "" ? null : readOne(toText);
    const malformed =
      (fromText !== "" && from === null) ||
      (toText !== "" && to === null) ||
      (from === null && to === null) ||
      (from !== null && to !== null && from > to);
    if (!malformed) condition = { kind: "range", from, to };
  }

  return condition === null ? null : { field: "rating", negated, condition };
}

function readSort(value: string): Sort | null {
  const descending = value.startsWith("-");
  const name = descending ? value.slice(1) : value;
  const key = sortKeys.find((offered) => offered.key === name)?.key;
  return key === undefined ? null : { key, descending };
}

/** Digits only, on the scale: the same rule the API applies. */
function readOne(text: string): number | null {
  if (!/^\d+$/.test(text)) return null;
  const rating = Number(text);
  return (ratings as readonly number[]).includes(rating) ? rating : null;
}

function writeRating(chip: Chip): string {
  const { condition } = chip;
  const body =
    condition.kind === "values"
      ? condition.values.join(",")
      : `${condition.from ?? ""}..${condition.to ?? ""}`;
  return `${chip.negated ? "!" : ""}${body}`;
}
