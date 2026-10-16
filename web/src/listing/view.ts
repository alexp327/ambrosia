import { fromIsoDate, shortDate, toIsoDate } from "../lib/date";
import { defaultPageSize, readPage, readPageSize, type PageSize } from "./paging";

/**
 * A list's view — its filter chips and its sort — read from and written to
 * the URL. The URL is the only store: a bookmark, a reload and the back button
 * all see the same view because there is no other copy of it.
 *
 * A list declares its {@link Vocabulary}: which fields it filters on, what
 * kind each is, and which keys it sorts by. Everything here is the same for
 * every list, as the API's is (ADR-0011): the API request is the URL's own
 * query, less anything that could not be parsed. A stale or hand-edited
 * bookmark therefore opens the page with that chip dropped, rather than the
 * API refusing the whole request.
 *
 * Each kind is written one way:
 *
 * - **scale**: exact values (`9,10`) or a range (`7..`, `..6`, `4..6`), with
 *   a leading `!` for "is not".
 * - **text**: exact values separated by commas, with the same `!`; a
 *   backslash escapes a comma, a `!` or a backslash inside a name
 *   ("Tyler\, The Creator"). Where a field may be blank, an empty value is
 *   "none".
 * - **contains**: one piece of text to find in the field, escaped the same way.
 * - **years** and **dates**: ranges, with no `!`: `1990..`, `..1999` and
 *   `1990..1999` for years, and the same with `YYYY-MM-DD` dates.
 * - **flag**: `yes` or `no`, with no `!`, since "is not yes" is "no".
 *
 * A list that has a search box writes what was typed as `q`, as it is: no
 * `!` and no escapes. Nothing but space is no search, and is left out.
 *
 * A chip switched off keeps its place in the URL with a `~` before its field
 * (`~rating=9`), so a reload keeps it, but it is never sent to the API. The
 * sort is one key, ascending, or descending with a leading `-`
 * (`sort=-rating`); the list's default is left out of the URL.
 *
 * Every list adds `page`, from 1, and `size`, 25, 100 or 500. The URL leaves
 * out page 1 and size 100, but the API is always sent both (ADR-0015). A page
 * or size that doesn't parse is dropped, as a stale chip is.
 */

export type ScaleCondition =
  | { kind: "values"; values: number[] }
  /** An open end runs to the edge of the scale; at least one end is set. */
  | { kind: "range"; from: number | null; to: number | null };

/** A chip switched off stays on screen, greyed, but doesn't filter the list. */
type Switchable = { off?: boolean };

export type ScaleChip = Switchable & { field: string; negated: boolean; condition: ScaleCondition };

/** Matched exactly as stored. An empty value is "none". */
export type TextChip = Switchable & { field: string; negated: boolean; values: string[] };

/** Part of the field, ignoring case. */
export type ContainsChip = Switchable & { field: string; negated: boolean; text: string };

/** Whole years; an open end runs on forever, and at least one end is set. */
export type YearsChip = Switchable & { field: string; from: number | null; to: number | null };

/** Whole days, as `YYYY-MM-DD`; an open end runs on forever, and at least one end is set. */
export type DatesChip = Switchable & { field: string; from: string | null; to: string | null };

/** Yes or no; there is no "is not", because "is not yes" is "no". */
export type FlagChip = Switchable & { field: string; value: boolean };

export type Chip = ScaleChip | TextChip | ContainsChip | YearsChip | DatesChip | FlagChip;

/**
 * What a field is, and so how its chip is written, read, named and edited.
 * Its label is how a chip names it: "Rating is 9 or 10".
 */
export type Field =
  /** Whole numbers on a fixed scale, `values` in order. */
  | { kind: "scale"; label: string; values: readonly number[] }
  /** `emptyAllowed` where a blank value is one to pick: "none". */
  | { kind: "text"; label: string; emptyAllowed?: boolean }
  | { kind: "contains"; label: string }
  | { kind: "years"; label: string }
  | { kind: "dates"; label: string }
  | { kind: "flag"; label: string };

export type Sort<K extends string = string> = { key: K; descending: boolean };

/**
 * A key the list can be sorted by, with each direction named the way a
 * reviewer thinks of it. `detail` is what a row adds when sorted by a key it
 * doesn't already show, so the order makes sense; a key without one, or a row
 * it gives nothing for, already shows it. A key starts at its top end —
 * newest, highest, yes — except names, which start at A.
 *
 * `namedByDirection` where a direction says everything the key does ("Priority
 * first"), so the sort control names the direction instead of the key.
 */
export type SortOption<K extends string, Row> = {
  key: K;
  label: string;
  descending: string;
  ascending: string;
  startsAscending?: boolean;
  namedByDirection?: boolean;
  detail?: (row: Row) => string | undefined;
};

/**
 * Everything one list's URL may say. `fields` are in the order "+ Filter"
 * offers them and `sorts` in the order the sort control does. `searchable`
 * where the list takes free text as `q`. Every list is read a page at a time
 * (ADR-0015); `rememberedSize` is where it keeps its own page size.
 */
export type Vocabulary<K extends string = string, Row = never> = {
  fields: Readonly<Record<string, Field>>;
  sorts: readonly SortOption<K, Row>[];
  defaultSort: Sort<K>;
  searchable?: boolean;
  rememberedSize: string;
};

/**
 * `q` is absent rather than blank when there is no search. `page` and `size`
 * are absent where the URL doesn't say: page 1, and whatever size the list
 * resolves to (see {@link pageSize}).
 */
export type ListView<K extends string = string> = {
  chips: Chip[];
  sort: Sort<K>;
  q?: string;
  page?: number;
  size?: PageSize;
};

/** The search parameter, as the URL and the API both spell it. */
const searchParameter = "q";

const pageParameter = "page";

const sizeParameter = "size";

/** A blank value, as the URL and the API write it. */
export const none = "";

/** How a chip names a blank value. */
export const noneLabel = "none";

/**
 * The field's declaration. Own properties only, so a parameter named like
 * something every object has ("constructor") is unknown rather than a field.
 */
export function fieldOf(vocabulary: Pick<Vocabulary, "fields">, name: string): Field | undefined {
  return Object.hasOwn(vocabulary.fields, name) ? vocabulary.fields[name] : undefined;
}

export function sortBy<K extends string, Row>(vocabulary: Vocabulary<K, Row>, key: K): Sort<K> {
  return { key, descending: !vocabulary.sorts.find((offered) => offered.key === key)!.startsAscending };
}

export function sortKeyOf<K extends string, Row>(vocabulary: Vocabulary<K, Row>, sort: Sort<K>): SortOption<K, Row> {
  return vocabulary.sorts.find(({ key }) => key === sort.key)!;
}

/** How the sort control names the sort it is set to. */
export function sortLabel<K extends string, Row>(vocabulary: Vocabulary<K, Row>, sort: Sort<K>): string {
  const option = sortKeyOf(vocabulary, sort);
  if (!option.namedByDirection) return option.label;
  return sort.descending ? option.descending : option.ascending;
}

/** What a row shows for the sort, beyond what it always shows. */
export function rowDetail<K extends string, Row>(
  vocabulary: Vocabulary<K, Row>,
  row: Row,
  sort: Sort<K>,
): string | undefined {
  return sortKeyOf(vocabulary, sort).detail?.(row);
}

export function readView<K extends string, Row>(
  vocabulary: Vocabulary<K, Row>,
  query: string | URLSearchParams,
): ListView<K> {
  const params = new URLSearchParams(query);
  const chips: Chip[] = [];

  for (const [param, value] of params) {
    const off = param.startsWith("~");
    const name = off ? param.slice(1) : param;
    // One chip per field, on or off: a repeat would only be refused by the API.
    if (chips.some((chip) => chip.field === name)) continue;
    const field = fieldOf(vocabulary, name);
    const chip = field === undefined ? null : readChip(name, field, value);
    if (chip !== null) chips.push(off ? { ...chip, off } : chip);
  }

  const sort = params.get("sort");
  const q = vocabulary.searchable ? params.get(searchParameter) : null;
  const page = readPage(params.get(pageParameter));
  const size = readPageSize(params.get(sizeParameter));

  return {
    chips,
    sort: (sort !== null && readSort(vocabulary, sort)) || vocabulary.defaultSort,
    ...(q !== null && isSearch(q) && { q }),
    ...(page !== undefined && { page }),
    ...(size !== undefined && { size }),
  };
}

/**
 * The view with the filters, search, sort or size changed, back at page 1:
 * the page it was on means nothing in the new list.
 */
export function changeView<K extends string>(
  view: ListView<K>,
  change: Partial<Pick<ListView<K>, "chips" | "q" | "sort" | "size">>,
): ListView<K> {
  const { page: _, ...rest } = { ...view, ...change };
  return rest;
}

/**
 * The page size the list shows: the URL's, else the size the list remembers
 * picking (as stored, so unchecked), else 100.
 */
export function pageSize(view: ListView, remembered: string | null): PageSize {
  return view.size ?? readPageSize(remembered) ?? defaultPageSize;
}

/** The API's own rule: a search of nothing but space is malformed. */
function isSearch(q: string | undefined): q is string {
  return q !== undefined && q.trim() !== "";
}

/**
 * The view as a query string, without the `?`. Commas, dots and `!` are left
 * unescaped so the URL a reviewer bookmarks reads the way it was written — a
 * comma inside a name is backslash-escaped first, so it stays a comma too —
 * which is why it is navigated to as a string rather than handed to
 * `URLSearchParams`, which would escape them.
 */
export function writeView<K extends string, Row>(vocabulary: Vocabulary<K, Row>, view: ListView<K>): string {
  const { page, size } = view;

  return [
    ...writeNarrowing(vocabulary, view),
    ...writeSort(vocabulary, view.sort),
    ...(page !== undefined && page !== 1 ? [`${pageParameter}=${page}`] : []),
    ...(size !== undefined && size !== defaultPageSize ? [`${sizeParameter}=${size}`] : []),
  ].join("&");
}

/**
 * What the list asks the API for: the URL's query without the chips switched
 * off, and always a page and a size, which the URL may
 * leave out. Read back from the URL, so already parsed; the size is the one
 * the list resolved (see {@link pageSize}) where the URL has none.
 */
export function apiQuery<K extends string, Row>(vocabulary: Vocabulary<K, Row>, view: ListView<K>): string {
  return [
    ...writeNarrowing(vocabulary, { ...view, chips: activeChips(view) }),
    ...writeSort(vocabulary, view.sort),
    `${pageParameter}=${view.page ?? 1}`,
    `${sizeParameter}=${view.size ?? defaultPageSize}`,
  ].join("&");
}

/**
 * The chips switched on and the search, and nothing else: no sort and no
 * page, for a use of the list where an order means nothing, such as a pick
 * at random.
 */
export function filterQuery<K extends string, Row>(vocabulary: Vocabulary<K, Row>, view: ListView<K>): string {
  return writeNarrowing(vocabulary, { chips: activeChips(view), q: view.q }).join("&");
}

/** The chips, on and off, and the search: what narrows the list. */
function writeNarrowing<K extends string, Row>(
  vocabulary: Vocabulary<K, Row>,
  { chips, q }: Pick<ListView<K>, "chips" | "q">,
): string[] {
  return [
    ...chips.map(
      (chip) =>
        `${chip.off ? "~" : ""}${chip.field}=${encodeURIComponent(writeChip(vocabulary, chip)).replaceAll("%2C", ",")}`,
    ),
    ...(vocabulary.searchable && isSearch(q) ? [`${searchParameter}=${encodeURIComponent(q)}`] : []),
  ];
}

/** The sort, left out where it is the list's default. */
function writeSort<K extends string, Row>(vocabulary: Vocabulary<K, Row>, sort: Sort<K>): string[] {
  const { defaultSort } = vocabulary;
  const isDefault = sort.key === defaultSort.key && sort.descending === defaultSort.descending;
  return isDefault ? [] : [`sort=${sort.descending ? "-" : ""}${sort.key}`];
}

/** The chips switched on: the ones that narrow the list. */
export function activeChips(view: ListView): Chip[] {
  return view.chips.filter((chip) => !chip.off);
}

/**
 * The chip as a reviewer reads it: "Rating is not 4–6", "Recommender is Mom or
 * none", "Title contains kid".
 */
export function chipLabel(vocabulary: Pick<Vocabulary, "fields">, chip: Chip): string {
  const field = fieldOf(vocabulary, chip.field)!;
  const { label } = field;
  switch (field.kind) {
    case "contains": {
      const { negated, text } = chip as ContainsChip;
      return `${label} ${negated ? "does not contain" : "contains"} ${text}`;
    }
    case "years": {
      const { from, to } = chip as YearsChip;
      return `${label} is ${describeRange(from, to)}`;
    }
    case "dates": {
      const { from, to } = chip as DatesChip;
      return `${label} is ${describeRange(from === null ? null : shortDate(from), to === null ? null : shortDate(to))}`;
    }
    case "flag":
      return `${label} is ${(chip as FlagChip).value ? "yes" : "no"}`;
    case "scale": {
      const { negated, condition } = chip as ScaleChip;
      return `${label} ${negated ? "is not" : "is"} ${describe(condition)}`;
    }
    case "text": {
      const { negated, values } = chip as TextChip;
      return `${label} ${negated ? "is not" : "is"} ${anyOf(values.map((value) => (value === none ? noneLabel : value)))}`;
    }
  }
}

function anyOf(values: readonly (string | number)[]): string {
  return values.length === 1 ? `${values[0]}` : `${values.slice(0, -1).join(", ")} or ${values.at(-1)}`;
}

function describe(condition: ScaleCondition): string {
  if (condition.kind === "values") return anyOf(condition.values);
  return describeRange(condition.from, condition.to);
}

/** A range with both ends the same is that one value. */
function describeRange(from: string | number | null, to: string | number | null): string {
  if (to === null) return `≥ ${from}`;
  if (from === null) return `≤ ${to}`;
  return from === to ? `${from}` : `${from}–${to}`;
}

function readChip(name: string, field: Field, value: string): Chip | null {
  switch (field.kind) {
    case "scale":
      return readScale(name, field.values, value);
    case "text":
      return readText(name, field.emptyAllowed ?? false, value);
    case "contains":
      return readContains(name, value);
    case "years":
      return readRange(name, value, readYear);
    case "dates":
      return readRange(name, value, readDate);
    case "flag":
      return readFlag(name, value);
  }
}

function readScale(field: string, scale: readonly number[], value: string): Chip | null {
  const negated = value.startsWith("!");
  const body = negated ? value.slice(1) : value;
  const bounds = body.split("..");
  const readOne = (text: string) => readStep(scale, text);

  let condition: ScaleCondition | null = null;
  if (bounds.length === 1) {
    const values = body.split(",").map(readOne);
    if (values.every((step) => step !== null)) condition = { kind: "values", values };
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

  return condition === null ? null : { field, negated, condition };
}

/**
 * The API's own rule: a backslash escapes only a comma, a `!` or itself, and
 * only a field that may be blank may be empty.
 */
function readText(field: string, emptyAllowed: boolean, value: string): Chip | null {
  const read = readValues(value);
  if (read === null) return null;
  const { negated, values } = read;
  if (!emptyAllowed && values.includes("")) return null;
  return { field, negated, values };
}

/** Written as a text chip is, but always exactly one piece of text. */
function readContains(field: string, value: string): Chip | null {
  const read = readValues(value);
  if (read === null || read.values.length !== 1 || read.values[0] === "") return null;
  return { field, negated: read.negated, text: read.values[0] };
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
  field: string,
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
function readFlag(field: string, value: string): Chip | null {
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

function readSort<K extends string, Row>(vocabulary: Vocabulary<K, Row>, value: string): Sort<K> | null {
  const descending = value.startsWith("-");
  const name = descending ? value.slice(1) : value;
  const key = vocabulary.sorts.find((offered) => offered.key === name)?.key;
  return key === undefined ? null : { key, descending };
}

/** Digits only, on the scale: the same rule the API applies. */
function readStep(scale: readonly number[], text: string): number | null {
  if (!/^\d+$/.test(text)) return null;
  const step = Number(text);
  return scale.includes(step) ? step : null;
}

function writeChip(vocabulary: Pick<Vocabulary, "fields">, chip: Chip): string {
  const field = fieldOf(vocabulary, chip.field)!;
  switch (field.kind) {
    case "years":
    case "dates": {
      const { from, to } = chip as YearsChip | DatesChip;
      return `${from ?? ""}..${to ?? ""}`;
    }
    case "flag":
      return (chip as FlagChip).value ? "yes" : "no";
    case "contains": {
      const { negated, text } = chip as ContainsChip;
      return `${negated ? "!" : ""}${escape(text)}`;
    }
    case "text": {
      const { negated, values } = chip as TextChip;
      return `${negated ? "!" : ""}${values.map(escape).join(",")}`;
    }
    case "scale": {
      const { negated, condition } = chip as ScaleChip;
      const body =
        condition.kind === "values" ? condition.values.join(",") : `${condition.from ?? ""}..${condition.to ?? ""}`;
      return `${negated ? "!" : ""}${body}`;
    }
  }
}

/**
 * Only the first value's leading `!` could be read as "is not", but escaping
 * every value's keeps the rule the same for each.
 */
function escape(value: string): string {
  return value.replace(/[\\,]/g, "\\$&").replace(/^!/, "\\!");
}
