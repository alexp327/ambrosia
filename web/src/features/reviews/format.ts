/** MusicBrainz release dates are partial, so the year is the leading four digits. */
export function releaseYear(firstReleaseDate: string | null): string | null {
  return firstReleaseDate === null ? null : firstReleaseDate.slice(0, 4);
}
