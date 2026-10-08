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
 * Rating is written as exact values (`9,10`) or a range (`7..`, `..6`,
 * `4..6`), with a leading `!` for "is not". Artist, Recommender and Type are
 * exact values separated by commas, with the same `!`; a backslash escapes a
 * comma, a `!` or a backslash inside a name ("Tyler\, The Creator"), and an
 * empty Recommender is "none". A Type is the one a row shows ("Mixtape"). A
 * chip switched off keeps its place in the URL with a `~` before its field
 * (`~rating=9`), so a reload keeps it, but it is never sent to the API. The
 * sort is one key, ascending, or descending with a leading `-`
 * (`sort=-rating`); the default, newest reviewed first, is left out of the URL.
 */

export type RatingCondition =
  | { kind: "values"; values: number[] }
  /** An open end runs to the edge of the scale; at least one end is set. */
  | { kind: "range"; from: number | null; to: number | null };

export type TextField = "artist" | "recommender" | "type";

/** A chip switched off stays on screen, greyed, but doesn't filter the list. */
type Switchable = { off?: boolean };

export type RatingChip = Switchable & { field: "rating"; negated: boolean; condition: RatingCondition };

/** Matched exactly as stored. An empty Recommender is "none". */
export type TextChip = Switchable & { field: TextField; negated: boolean; values: string[] };

export type Chip = RatingChip | TextChip;

export type SortKey = "reviewed" | "rating" | "artist" | "recommender" | "type";

export type Sort = { key: SortKey; descending: boolean };

export type ListView = { chips: Chip[]; sort: Sort };

export const ratings = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10] as const;

/** A Recommender left blank, as the URL and the API write it. */
export const none = "";

/** How a chip names a Recommender left blank. */
export const noneLabel = "none";

const fieldLabels: Record<Chip["field"], string> = {
  rating: "Rating",
  artist: "Artist",
  recommender: "Recommender",
  type: "Type",
};

export const fieldLabel = (field: Chip["field"]) => fieldLabels[field];

/**
 * Every key the list can be sorted by, in the order the sort control offers
 * them, with each direction named the way a reviewer thinks of it. `detail`
 * is what a row adds when sorted by a key it doesn't already show, so the
 * order makes sense; a key without one, or a row it gives nothing for, already
 * shows it. A key starts at its top end — newest, highest — except names,
 * which start at A.
 */
export const sortKeys: readonly {
  key: SortKey;
  label: string;
  descending: string;
  ascending: string;
  startsAscending?: boolean;
  detail?: (review: Review) => string | undefined;
}[] = [
  {
    key: "reviewed",
    label: "Date reviewed",
    descending: "Newest first",
    ascending: "Oldest first",
    detail: (review) => linerNoteDate(review.dateReviewed),
  },
  { key: "rating", label: "Rating", descending: "Highest first", ascending: "Lowest first" },
  { key: "artist", label: "Artist", descending: "Z to A", ascending: "A to Z", startsAscending: true },
  {
    key: "recommender",
    label: "Recommender",
    descending: "Z to A",
    ascending: "A to Z",
    startsAscending: true,
    detail: (review) => (review.recommender === none ? "No recommender" : review.recommender),
  },
  {
    key: "type",
    label: "Type",
    descending: "Z to A",
    ascending: "A to Z",
    startsAscending: true,
    // The type's badge is on the row already; only its absence needs saying.
    detail: (review) => (review.project.type === null ? "No type" : undefined),
  },
];

export const defaultSort: Sort = { key: "reviewed", descending: true };

export function sortBy(key: SortKey): Sort {
  return { key, descending: !sortKeys.find((offered) => offered.key === key)!.startsAscending };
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

  for (const [param, value] of params) {
    const off = param.startsWith("~");
    const name = off ? param.slice(1) : param;
    // One chip per field, on or off: a repeat would only be refused by the API.
    if (chips.some((chip) => chip.field === name)) continue;
    const chip =
      name === "rating"
        ? readRating(value)
        : name === "artist" || name === "recommender" || name === "type"
          ? readText(name, value)
          : null;
    if (chip !== null) chips.push(off ? { ...chip, off } : chip);
  }

  const sort = params.get("sort");

  return { chips, sort: (sort !== null && readSort(sort)) || defaultSort };
}

/**
 * The view as a query string, without the `?`. Commas, dots and `!` are left
 * unescaped so the URL a reviewer bookmarks reads the way it was written — a
 * comma inside a name is backslash-escaped first, so it stays a comma too —
 * which is why it is navigated to as a string rather than handed to
 * `URLSearchParams`, which would escape them.
 */
export function writeView(view: ListView): string {
  const { sort } = view;
  const isDefault = sort.key === defaultSort.key && sort.descending === defaultSort.descending;

  return [
    ...view.chips.map((chip) => `${chip.off ? "~" : ""}${chip.field}=${encodeURIComponent(writeChip(chip)).replaceAll("%2C", ",")}`),
    ...(isDefault ? [] : [`sort=${sort.descending ? "-" : ""}${sort.key}`]),
  ].join("&");
}

/**
 * What the list asks the API for: the URL's query without the chips switched
 * off. Read back from the URL, so already parsed.
 */
export function apiQuery(view: ListView): string {
  return writeView({ ...view, chips: activeChips(view) });
}

/** The chips switched on: the ones that narrow the list. */
export function activeChips(view: ListView): Chip[] {
  return view.chips.filter((chip) => !chip.off);
}

/** The chip as a reviewer reads it: "Rating is not 4–6", "Recommender is Mom or none". */
export function chipLabel(chip: Chip): string {
  const described =
    chip.field === "rating"
      ? describe(chip.condition)
      : anyOf(chip.values.map((value) => (value === none ? noneLabel : value)));
  return `${fieldLabel(chip.field)} ${chip.negated ? "is not" : "is"} ${described}`;
}

function anyOf(values: readonly (string | number)[]): string {
  return values.length === 1 ? `${values[0]}` : `${values.slice(0, -1).join(", ")} or ${values.at(-1)}`;
}

function describe(condition: RatingCondition): string {
  if (condition.kind === "values") return anyOf(condition.values);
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

/**
 * The API's own rule: a backslash escapes only a comma, a `!` or itself, and
 * only a Recommender may be empty.
 */
function readText(field: TextField, value: string): Chip | null {
  const negated = value.startsWith("!");
  const values: string[] = [];
  let current = "";

  for (let i = negated ? 1 : 0; i < value.length; i++) {
    const char = value[i];
    if (char === "\\") {
      const escaped = value[i + 1];
      if (escaped !== "," && escaped !== "!" && escaped !== "\\") return null;
      current += escaped;
      i++;
    } else if (char === ",") {
      values.push(current);
      current = "";
    } else {
      current += char;
    }
  }
  values.push(current);

  if (field !== "recommender" && values.includes("")) return null;
  return { field, negated, values };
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

function writeChip(chip: Chip): string {
  if (chip.field !== "rating") {
    // Only the first name's leading `!` could be read as "is not", but
    // escaping every name's keeps the rule the same for each.
    const body = chip.values.map((value) => value.replace(/[\\,]/g, "\\$&").replace(/^!/, "\\!")).join(",");
    return `${chip.negated ? "!" : ""}${body}`;
  }
  const { condition } = chip;
  const body =
    condition.kind === "values"
      ? condition.values.join(",")
      : `${condition.from ?? ""}..${condition.to ?? ""}`;
  return `${chip.negated ? "!" : ""}${body}`;
}
