import type { PageSize } from "./paging";
import type { Vocabulary } from "./view";

/**
 * The page size a list remembers the User picking, under a key of its own, so
 * each list keeps its own. Read as stored, so `pageSize` checks it; storage
 * that can't be used remembers nothing, and the URL still carries the size.
 */
export function rememberedSize(list: Pick<Vocabulary, "paged">): string | null {
  if (list.paged === undefined) return null;
  try {
    return localStorage.getItem(list.paged.rememberedSize);
  } catch {
    return null;
  }
}

export function rememberSize(list: Pick<Vocabulary, "paged">, size: PageSize) {
  if (list.paged === undefined) return;
  try {
    localStorage.setItem(list.paged.rememberedSize, String(size));
  } catch {
    // Nothing to keep it in.
  }
}
