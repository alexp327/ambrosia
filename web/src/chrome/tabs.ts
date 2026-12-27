/** The app's sections, as the navigation lists them. */
const tabs = ["reviews", "search", "backlog", "stats"] as const;
export type Tab = (typeof tabs)[number];

/**
 * Router state a link to a Review carries, naming the tab it was opened from,
 * so that tab stays lit while the Review is open.
 */
export type Origin = { from: Tab };

/**
 * Which section the navigation highlights for an address and the router state it was
 * reached with. A Backlog entry is the Backlog's. A Review belongs to whichever
 * tab opened it; with no origin — a direct link, a reload of one — it falls
 * back to Reviews. Anything else that isn't another tab's own screen is part
 * of Reviews too, so a deep link always lands on a tab.
 */
export function activeTab(pathname: string, state?: unknown): Tab {
  if (pathname === "/search") return "search";
  if (pathname === "/backlog" || pathname.startsWith("/backlog/")) return "backlog";
  if (pathname === "/stats") return "stats";
  if (pathname.startsWith("/reviews/")) return originOf(state) ?? "reviews";
  return "reviews";
}

/** History state can hold anything, so only a tab this app names counts. */
function originOf(state: unknown): Tab | undefined {
  if (typeof state !== "object" || state === null || !("from" in state)) return undefined;
  return tabs.find((tab) => tab === state.from);
}
