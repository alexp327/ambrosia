import { apiQuery, defaultSort, type ListView } from "./view";

/**
 * Where an entry reached through Random keeps the Backlog query it was picked
 * from, so Roll again picks from the same filters. In the URL rather than
 * history state, so a reload keeps it like it keeps everything else (ADR-0011).
 */
export const rollParameter = "roll";

/**
 * What Random picks from: the view's filters and search, never its sort or
 * page, which mean nothing to a pick and which the API refuses. Built from the
 * filters and search alone rather than by stripping the rest, so nothing the
 * view gains later rides along. Read through `readView` first, so a roll
 * address that carried more still rolls.
 */
export function rollQuery(view: ListView): string {
  return apiQuery({ chips: view.chips, sort: defaultSort, ...(view.q !== undefined && { q: view.q }) });
}

/**
 * The API's query for one pick. The picking happens on the server, over the
 * whole filtered Backlog, so an entry on another page has the same odds. Roll
 * again names the entry on screen as `except`, so it never lands where it is.
 */
export function pickQuery(query: string, except?: string): string {
  if (except === undefined) return query;
  const leaveOut = `except=${encodeURIComponent(except)}`;
  return query === "" ? leaveOut : `${query}&${leaveOut}`;
}

/** The picked entry's page, carrying the query it was picked from. */
export function rolledTo(projectId: string, query: string): string {
  return `/backlog/${projectId}?${new URLSearchParams({ [rollParameter]: query })}`;
}
