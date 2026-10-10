import { months } from "../../lib/date";

/** MusicBrainz release dates are partial, so the year is the leading four digits. */
export function releaseYear(firstReleaseDate: string | null): string | null {
  return firstReleaseDate === null ? null : firstReleaseDate.slice(0, 4);
}

/**
 * A release date as precise as MusicBrainz knows it, past the year: "13 Sep
 * 1994", "Sep 1994". A year alone says nothing the year doesn't, so nothing.
 */
export function releaseDate(firstReleaseDate: string): string | undefined {
  const [year, month, day] = firstReleaseDate.split("-");
  if (month === undefined) return undefined;
  const named = `${months[Number(month) - 1]} ${year}`;
  return day === undefined ? named : `${Number(day)} ${named}`;
}
