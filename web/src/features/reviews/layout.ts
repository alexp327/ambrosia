/** How the Reviews are laid out: rows, or a grid of covers. */
export type Layout = "list" | "covers";

const rememberedLayout = "ambrosia.reviews.layout";

/**
 * The layout picked on this device, or rows on a phone and covers on a
 * desktop until one is. `stored` is as storage had it, so unchecked.
 */
export function layoutOf(stored: string | null, desktop: boolean): Layout {
  if (stored === "list" || stored === "covers") return stored;
  return desktop ? "covers" : "list";
}

/**
 * Kept on the device rather than in the URL with the rest of the view: it says
 * how this screen shows a list, not which list, so a bookmark opened on a
 * phone and a desktop each look right. Storage that can't be used remembers
 * nothing.
 */
export function storedLayout(): string | null {
  try {
    return localStorage.getItem(rememberedLayout);
  } catch {
    return null;
  }
}

export function rememberLayout(layout: Layout) {
  try {
    localStorage.setItem(rememberedLayout, layout);
  } catch {
    // Nothing to keep it in.
  }
}
