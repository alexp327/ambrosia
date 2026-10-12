/**
 * Where an entry reached through Random keeps the Backlog query it was picked
 * from, so Roll again picks from the same filters. In the URL rather than
 * history state, so a reload keeps it like it keeps everything else (ADR-0011).
 * The API's query, so Roll again reads the list the Backlog page already
 * cached under it.
 */
export const rollParameter = "roll";

/** The entry's page, carrying the query it was picked from. */
export function rolledEntryPath(projectId: string, query: string): string {
  return `/backlog/${projectId}?${new URLSearchParams({ [rollParameter]: query })}`;
}

/**
 * The Project of one entry, chosen with equal odds, for Random and Roll again.
 * Roll again names the entry on screen as `except`, so it never lands where it
 * already is. Undefined when there's nothing left to choose from. The random
 * source is a parameter so a test can say where it lands.
 */
export function pickAtRandom(
  entries: readonly { project: { id: string } }[],
  except?: string,
  random: () => number = Math.random,
): string | undefined {
  const candidates = entries.filter(({ project }) => project.id !== except);
  return candidates[Math.floor(random() * candidates.length)]?.project.id;
}
