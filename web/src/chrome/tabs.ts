/** The bar's sections. */
export type Tab = "reviews" | "new" | "reduxQueue";

/**
 * Which section the bar highlights for an address. Anything that isn't New
 * review or the Redux Queue is part of Reviews, so a deep link always lands on
 * a tab.
 */
export function activeTab(pathname: string): Tab {
  if (pathname === "/reviews/new") return "new";
  if (pathname === "/redux") return "reduxQueue";
  return "reviews";
}
