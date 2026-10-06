/**
 * The Reviews list's view — its filter chips — read from and written to the
 * URL. The URL is the only store: a bookmark, a reload and the back button all
 * see the same view because there is no other copy of it.
 *
 * The URL and the API share one vocabulary (ADR-0011), so the API request is
 * the URL's own query, less anything that could not be parsed. A stale or
 * hand-edited bookmark therefore opens the page with that chip dropped, rather
 * than the API refusing the whole request.
 *
 * Rating, the one field so far, is written as exact values (`9,10`) or a range
 * (`7..`, `..6`, `4..6`), with a leading `!` for "is not".
 */

export type RatingCondition =
  | { kind: "values"; values: number[] }
  /** An open end runs to the edge of the scale; at least one end is set. */
  | { kind: "range"; from: number | null; to: number | null };

export type Chip = { field: "rating"; negated: boolean; condition: RatingCondition };

export type ListView = { chips: Chip[] };

export const ratings = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10] as const;

export function readView(query: string | URLSearchParams): ListView {
  const params = new URLSearchParams(query);
  const chips: Chip[] = [];

  for (const [name, value] of params) {
    // One chip per field: a repeat would only be refused by the API.
    if (name !== "rating" || chips.some((chip) => chip.field === name)) continue;
    const chip = readRating(value);
    if (chip !== null) chips.push(chip);
  }

  return { chips };
}

/**
 * The view as a query string, without the `?`. Commas, dots and `!` are left
 * unescaped so the URL a reviewer bookmarks reads the way it was written,
 * which is why it is navigated to as a string rather than handed to
 * `URLSearchParams`, which would escape them.
 */
export function writeView(view: ListView): string {
  return view.chips
    .map((chip) => `${chip.field}=${encodeURIComponent(writeRating(chip)).replaceAll("%2C", ",")}`)
    .join("&");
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
