/**
 * Where a paged list is, and how the pager names it (ADR-0015). The page and
 * size themselves live in the URL with the rest of the view (`view.ts`); this
 * is the arithmetic over them and the list's total.
 */

import type { operations } from "../lib/api-types";

/** The only sizes the API takes, as its OpenAPI document declares them. Every list takes the same. */
export type PageSize = operations["ListReviews"]["parameters"]["query"]["size"];

/**
 * {@link PageSize} in the order the picker offers them. The generated type has
 * no runtime value, so they are listed here; one the API drops stops this
 * compiling, and one it adds is missing from the picker until listed.
 */
export const pageSizes: readonly PageSize[] = [25, 100, 500];

/** What a list shows when neither the URL nor a remembered choice says. */
export const defaultPageSize: PageSize = 100;

/**
 * The furthest page the API reads, as its own rule has it (`ListVocabulary` in
 * the API): where a page starts must fit the database's offset at the largest
 * size. The OpenAPI document states it only in prose, so it is repeated here.
 */
export const maxPage = Math.floor(2147483647 / 500);

/** Digits only, from 1 to {@link maxPage}: the API's rule. */
export function readPage(text: string | null): number | undefined {
  if (text === null || !/^\d+$/.test(text)) return undefined;
  const page = Number(text);
  return page >= 1 && page <= maxPage ? page : undefined;
}

/** One of {@link pageSizes}, or nothing. */
export function readPageSize(text: string | null): PageSize | undefined {
  if (text === null || !/^\d+$/.test(text)) return undefined;
  return pageSizes.find((size) => size === Number(text));
}

/** The page a list of `total` rows ends on: page 1, even when there are none. */
export function lastPage(total: number, size: number): number {
  return Math.max(1, Math.ceil(total / size));
}

/** "101–200 of 342", or "1 of 1" where the page holds one row. */
export function rangeLabel(page: number, size: number, total: number): string {
  const first = (page - 1) * size + 1;
  const last = Math.min(page * size, total);
  return `${first === last ? first : `${first}–${last}`} of ${total}`;
}

/**
 * The page links the pager shows: the first and last, and the current page
 * with its neighbours, with "…" for each run left out. Short enough for a
 * phone however many pages there are.
 */
export function pageLinks(page: number, last: number): (number | "…")[] {
  const shown = [...new Set([1, page - 1, page, page + 1, last])]
    .filter((link) => link >= 1 && link <= last)
    .sort((a, b) => a - b);

  return shown.flatMap((link, i) => (i > 0 && link - shown[i - 1] > 1 ? ["…" as const, link] : [link]));
}
