/** The bar's sections. */
const tabs = ["reviews", "new", "reduxQueue"] as const;
export type Tab = (typeof tabs)[number];

/**
 * Router state a link to a Review carries, naming the tab it was opened from,
 * so that tab stays lit while the Review is open.
 */
export type Origin = { from: Tab };

/**
 * Which section the bar highlights for an address and the router state it was
 * reached with. A Review belongs to whichever tab opened it; with no origin —
 * a direct link, a reload of one — it falls back to Reviews. Anything else that
 * isn't New review or the Redux Queue is part of Reviews too, so a deep link
 * always lands on a tab.
 */
export function activeTab(pathname: string, state?: unknown): Tab {
  if (pathname === "/reviews/new") return "new";
  if (pathname === "/redux") return "reduxQueue";
  if (pathname.startsWith("/reviews/") && originOf(state) === "reduxQueue") return "reduxQueue";
  return "reviews";
}

/** History state can hold anything, so only a tab this app names counts. */
function originOf(state: unknown): Tab | undefined {
  if (typeof state !== "object" || state === null || !("from" in state)) return undefined;
  return tabs.find((tab) => tab === state.from);
}
