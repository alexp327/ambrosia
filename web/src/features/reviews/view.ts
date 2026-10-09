import type { Review } from "../../lib/api";
import { fromIsoDate, linerNoteDate, shortDate, toIsoDate } from "./date";
import { releaseDate } from "./format";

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
 * empty Recommender is "none". A Type is the one a row shows ("Mixtape").
 * Title is one piece of text to find in the title, escaped the same way.
 * Release year and date reviewed are ranges, with no `!`: `1990..`,
 * `..1999` and `1990..1999` for years, and the same with `YYYY-MM-DD` dates
 * for the date reviewed. Owned Physically and the Redux flag are `yes` or
 * `no` (`ownedPhysically=yes`, `redux=no`), with no `!`, since "is not yes" is
 * "no". A chip switched off keeps its place in the URL with a `~` before its field
 * (`~rating=9`), so a reload keeps it, but it is never sent to the API. The
 * search is `q`, part of the artist or the title, taken as typed: it is never
 * a list and has no "is not", so it has nothing to escape. The sort is one
 * key, ascending, or descending with a leading `-` (`sort=-rating`); the
 * default, newest reviewed first, is left out of the URL.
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

/** Part of the title, ignoring case. */
export type TitleChip = Switchable & { field: "title"; negated: boolean; text: string };

/** Whole years; an open end runs on forever, and at least one end is set. */
export type ReleasedChip = Switchable & { field: "released"; from: number | null; to: number | null };

/** Whole days, as `YYYY-MM-DD`; an open end runs on forever, and at least one end is set. */
export type ReviewedChip = Switchable & { field: "reviewed"; from: string | null; to: string | null };

/** Yes or no; there is no "is not", because "is not yes" is "no". */
export type FlagChip = Switchable & { field: FlagField; value: boolean };

const flagFields = ["ownedPhysically", "redux"] as const;

export type FlagField = (typeof flagFields)[number];

const isFlagField = (name: string): name is FlagField => (flagFields as readonly string[]).includes(name);

export type Chip = RatingChip | TextChip | TitleChip | ReleasedChip | ReviewedChip | FlagChip;

/**
 * Narrows by field, which a plain comparison can't: both flags share one chip
 * type, so ruling out one field leaves the type in play.
 */
export function isFlag(chip: Chip): chip is FlagChip {
  return isFlagField(chip.field);
}

export type SortKey =
  | "reviewed"
  | "rating"
  | "artist"
  | "recommender"
  | "type"
  | "title"
  | "released"
  | "ownedPhysically"
  | "redux";

export type Sort = { key: SortKey; descending: boolean };

/** No search is no `search`, never an empty one. */
export type ListView = { chips: Chip[]; sort: Sort; search?: string };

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
  title: "Title",
  released: "Release year",
  reviewed: "Date reviewed",
  ownedPhysically: "Owned physically",
  redux: "In the Crate",
};

export const fieldLabel = (field: Chip["field"]) => fieldLabels[field];

/**
 * Every key the list can be sorted by, in the order the sort control offers
 * them, with each direction named the way a reviewer thinks of it. `detail`
 * is what a row adds when sorted by a key it doesn't already show, so the
 * order makes sense; a key without one, or a row it gives nothing for, already
 * shows it. A key starts at its top end — newest, highest, yes — except
 * names, which start at A.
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
  { key: "title", label: "Title", descending: "Z to A", ascending: "A to Z", startsAscending: true },
  {
    key: "released",
    label: "Release date",
    descending: "Newest first",
    ascending: "Oldest first",
    // The row shows the year; only a more precise date, or none, adds anything.
    detail: (review) =>
      review.project.firstReleaseDate === null ? "No release date" : releaseDate(review.project.firstReleaseDate),
  },
  // Every row marks both with an icon already.
  { key: "ownedPhysically", label: "Owned physically", descending: "Yes first", ascending: "No first" },
  { key: "redux", label: "In the Crate", descending: "Yes first", ascending: "No first" },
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
          : name === "title"
            ? readTitle(value)
            : name === "released"
              ? readRange(name, value, readYear)
              : name === "reviewed"
                ? readRange(name, value, readDate)
                : isFlagField(name)
                  ? readFlag(name, value)
                  : null;
    if (chip !== null) chips.push(off ? { ...chip, off } : chip);
  }

  const sort = params.get("sort");
  // Spaces either side are never what was meant, and only whitespace is no search.
  const search = params.get("q")?.trim();

  return {
    chips,
    sort: (sort !== null && readSort(sort)) || defaultSort,
    ...(search ? { search } : {}),
  };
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
    ...view.chips.map((chip) => `${chip.off ? "~" : ""}${chip.field}=${encodeKeepingCommas(writeChip(chip))}`),
    ...(view.search ? [`q=${encodeKeepingCommas(view.search)}`] : []),
    ...(isDefault ? [] : [`sort=${sort.descending ? "-" : ""}${sort.key}`]),
  ].join("&");
}

function encodeKeepingCommas(value: string): string {
  return encodeURIComponent(value).replaceAll("%2C", ",");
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

/**
 * The chip as a reviewer reads it: "Rating is not 4–6", "Recommender is Mom or
 * none", "Title contains kid".
 */
export function chipLabel(chip: Chip): string {
  const label = fieldLabel(chip.field);
  switch (chip.field) {
    case "title":
      return `${label} ${chip.negated ? "does not contain" : "contains"} ${chip.text}`;
    case "released":
      return `${label} is ${describeRange(chip.from, chip.to)}`;
    case "reviewed":
      return `${label} is ${describeRange(
        chip.from === null ? null : shortDate(chip.from),
        chip.to === null ? null : shortDate(chip.to),
      )}`;
    case "ownedPhysically":
    case "redux":
      return `${label} is ${chip.value ? "yes" : "no"}`;
    case "rating":
      return `${label} ${chip.negated ? "is not" : "is"} ${describe(chip.condition)}`;
    default:
      return `${label} ${chip.negated ? "is not" : "is"} ${anyOf(chip.values.map((value) => (value === none ? noneLabel : value)))}`;
  }
}

function anyOf(values: readonly (string | number)[]): string {
  return values.length === 1 ? `${values[0]}` : `${values.slice(0, -1).join(", ")} or ${values.at(-1)}`;
}

function describe(condition: RatingCondition): string {
  if (condition.kind === "values") return anyOf(condition.values);
  return describeRange(condition.from, condition.to);
}

/** A range with both ends the same is that one value. */
function describeRange(from: string | number | null, to: string | number | null): string {
  if (to === null) return `≥ ${from}`;
  if (from === null) return `≤ ${to}`;
  return from === to ? `${from}` : `${from}–${to}`;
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
  const read = readValues(value);
  if (read === null) return null;
  const { negated, values } = read;
  if (field !== "recommender" && values.includes("")) return null;
  return { field, negated, values };
}

/** Written as a text chip is, but always exactly one piece of text. */
function readTitle(value: string): Chip | null {
  const read = readValues(value);
  if (read === null || read.values.length !== 1 || read.values[0] === "") return null;
  return { field: "title", negated: read.negated, text: read.values[0] };
}

function readValues(value: string): { negated: boolean; values: string[] } | null {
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

  return { negated, values };
}

/** The API's own rule: one end or both, never reversed, and no "is not". */
function readRange<T extends string | number>(
  field: "released" | "reviewed",
  value: string,
  readEnd: (text: string) => T | null,
): Chip | null {
  const bounds = value.split("..");
  if (bounds.length !== 2) return null;
  const [fromText, toText] = bounds;
  const from = fromText === "" ? null : readEnd(fromText);
  const to = toText === "" ? null : readEnd(toText);
  const malformed =
    (fromText !== "" && from === null) ||
    (toText !== "" && to === null) ||
    (from === null && to === null) ||
    (from !== null && to !== null && from > to);
  return malformed ? null : ({ field, from, to } as Chip);
}

/** Exactly `yes` or `no`, as the API takes them. */
function readFlag(field: FlagField, value: string): Chip | null {
  return value === "yes" || value === "no" ? { field, value: value === "yes" } : null;
}

/** Four digits, as the API takes them. */
function readYear(text: string): number | null {
  return /^\d{4}$/.test(text) ? Number(text) : null;
}

/** `YYYY-MM-DD`, and a day the calendar has: a 30 February is refused, not rolled over. */
function readDate(text: string): string | null {
  return /^\d{4}-\d{2}-\d{2}$/.test(text) && toIsoDate(fromIsoDate(text)) === text ? text : null;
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
  if (chip.field === "released" || chip.field === "reviewed") return `${chip.from ?? ""}..${chip.to ?? ""}`;
  if (isFlag(chip)) return chip.value ? "yes" : "no";
  if (chip.field === "title") return `${chip.negated ? "!" : ""}${escape(chip.text)}`;
  if (chip.field !== "rating") return `${chip.negated ? "!" : ""}${chip.values.map(escape).join(",")}`;
  const { condition } = chip;
  const body =
    condition.kind === "values"
      ? condition.values.join(",")
      : `${condition.from ?? ""}..${condition.to ?? ""}`;
  return `${chip.negated ? "!" : ""}${body}`;
}

/**
 * Only the first value's leading `!` could be read as "is not", but escaping
 * every value's keeps the rule the same for each.
 */
function escape(value: string): string {
  return value.replace(/[\\,]/g, "\\$&").replace(/^!/, "\\!");
}
