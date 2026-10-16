import type { PageSize } from "./paging";
import type { Vocabulary } from "./view";

/**
 * The page size a list remembers the User picking, under a key of its own, so
 * each list keeps its own. Read as stored, so `pageSize` checks it; storage
 * that can't be used remembers nothing, and the URL still carries the size.
 */
export function rememberedSize(list: Pick<Vocabulary, "rememberedSize">): string | null {
  try {
    return localStorage.getItem(list.rememberedSize);
  } catch {
    return null;
  }
}

export function rememberSize(list: Pick<Vocabulary, "rememberedSize">, size: PageSize) {
  try {
    localStorage.setItem(list.rememberedSize, String(size));
  } catch {
    // Nothing to keep it in.
  }
}
