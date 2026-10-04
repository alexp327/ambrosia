/** The bar's sections. The Redux Queue joins them in its own slice. */
export type Tab = "reviews" | "new";

/**
 * Which section the bar highlights for an address. Everything but the New
 * review screen is part of Reviews, so a deep link always lands on a tab.
 */
export function activeTab(pathname: string): Tab {
  return pathname === "/reviews/new" ? "new" : "reviews";
}
