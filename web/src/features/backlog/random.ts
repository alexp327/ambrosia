/**
 * Where an entry reached through Random keeps the Backlog query it was picked
 * from, so Roll again picks from the same filters. In the URL rather than
 * history state, so a reload keeps it like it keeps everything else (ADR-0011).
 * The API's query, so Roll again reads the list the Backlog page already
 * cached under it.
 */
export const rollParameter = "roll";

/**
 * Where Random and Roll again go: the page of an entry picked at random from
 * the list `query` fetched, carrying that query. Undefined while the list is
 * loading or when there's nothing in it to pick.
 */
export function roll(
  entries: readonly { project: { id: string } }[] | undefined,
  query: string,
  except?: string,
  random: () => number = Math.random,
): string | undefined {
  const picked = entries === undefined ? undefined : pickAtRandom(entries, except, random);
  return picked === undefined
    ? undefined
    : `/backlog/${picked}?${new URLSearchParams({ [rollParameter]: query })}`;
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
