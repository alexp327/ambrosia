import type { BacklogEntry } from "../../lib/api";
import * as list from "../../listing/view";
import { none } from "../../listing/view";
import { linerNoteDate } from "../../lib/date";
import { releaseDate } from "../reviews/format";

/**
 * The Backlog's vocabulary: every field its chips filter on and every key it
 * sorts by, in one place. How each is written in the URL, read back and named
 * is the same for every list (`listing/view`); the API declares the same
 * parameters (ADR-0011), and names a field the Reviews list's name for it
 * where it is the same one.
 *
 * A Type is the one a row shows ("Mixtape"). An empty Recommender is "none".
 * Reviewed is whether there is a Review of the Project: a Redux Review rather
 * than a first listen. An entry with no Date Recommended is in no range of
 * them, and sorts as the oldest.
 *
 * The Backlog opens priority first, then longest-waiting, and its sort control
 * says so rather than hiding it. Every other sort is exactly that sort: only
 * this one puts priority anywhere in particular.
 */

export type SortKey =
  | "priority"
  | "added"
  | "artist"
  | "title"
  | "type"
  | "released"
  | "genre"
  | "recommender"
  | "recommended";

export type Sort = list.Sort<SortKey>;

export type ListView = list.ListView<SortKey>;

export const backlogList: list.Vocabulary<SortKey, BacklogEntry> = {
  fields: {
    artist: { kind: "text", label: "Artist" },
    title: { kind: "contains", label: "Title" },
    type: { kind: "text", label: "Type" },
    released: { kind: "years", label: "Release year" },
    genre: { kind: "text", label: "Genre" },
    recommender: { kind: "text", label: "Recommender", emptyAllowed: true },
    added: { kind: "dates", label: "Date added" },
    reviewed: { kind: "flag", label: "Reviewed" },
    priority: { kind: "flag", label: "Priority" },
    recommended: { kind: "dates", label: "Date recommended" },
  },
  sorts: [
    // Within each end, the longest-waiting first, as the API orders it.
    {
      key: "priority",
      label: "Priority",
      descending: "Priority first",
      ascending: "Priority last",
      namedByDirection: true,
    },
    // Starts at the longest-waiting, as the Backlog does within each priority.
    { key: "added", label: "Date added", descending: "Newest first", ascending: "Oldest first", startsAscending: true },
    { key: "artist", label: "Artist", descending: "Z to A", ascending: "A to Z", startsAscending: true },
    { key: "title", label: "Title", descending: "Z to A", ascending: "A to Z", startsAscending: true },
    { key: "type", label: "Type", descending: "Z to A", ascending: "A to Z", startsAscending: true },
    {
      key: "released",
      label: "Release date",
      descending: "Newest first",
      ascending: "Oldest first",
      // The row shows the year; only a more precise date, or none, adds anything.
      detail: ({ project }) =>
        project.firstReleaseDate === null ? "No release date" : releaseDate(project.firstReleaseDate),
    },
    {
      key: "genre",
      label: "Genre",
      descending: "Z to A",
      ascending: "A to Z",
      startsAscending: true,
      // Sorted by the first, the one most agree on; the rest say what else it is.
      detail: ({ project }) => (project.genres.length === 0 ? "No genre" : project.genres.join(", ")),
    },
    {
      key: "recommender",
      label: "Recommender",
      descending: "Z to A",
      ascending: "A to Z",
      startsAscending: true,
      detail: (entry) => (entry.recommender === none ? "No recommender" : entry.recommender),
    },
    {
      key: "recommended",
      label: "Date recommended",
      descending: "Newest first",
      ascending: "Oldest first",
      // The row never shows it otherwise, so the order would be unreadable.
      detail: ({ dateRecommended }) =>
        dateRecommended === null ? "No date recommended" : linerNoteDate(dateRecommended),
    },
  ],
  defaultSort: { key: "priority", descending: true },
  searchable: true,
};

export const defaultSort = backlogList.defaultSort;

export const readView = (query: string | URLSearchParams): ListView => list.readView(backlogList, query);

export const writeView = (view: ListView) => list.writeView(backlogList, view);

export const apiQuery = (view: ListView) => list.apiQuery(backlogList, view);

export const chipLabel = (chip: list.Chip) => list.chipLabel(backlogList, chip);

export const sortBy = (key: SortKey) => list.sortBy(backlogList, key);

export const sortLabel = (sort: Sort) => list.sortLabel(backlogList, sort);

export const rowDetail = (entry: BacklogEntry, sort: Sort) => list.rowDetail(backlogList, entry, sort);

/**
 * The values the Artist, Type, Genre and Recommender chips offer, keyed by
 * their fields: every one the Backlog holds, read off the whole Backlog the
 * client already has rather than the filtered list, so another chip never
 * hides one. In the order the API sorts them: ignoring case, ties broken
 * exactly. A blank Recommender is the picker's own "none", not a value.
 */
export function textOptions(
  entries: readonly (Pick<BacklogEntry, "recommender"> & {
    project: Pick<BacklogEntry["project"], "artist" | "type" | "genres">;
  })[],
): Record<"artist" | "type" | "genre" | "recommender", string[]> {
  return {
    artist: inListOrder(entries.map(({ project }) => project.artist)),
    type: inListOrder(entries.flatMap(({ project }) => (project.type === null ? [] : [project.type]))),
    genre: inListOrder(entries.flatMap(({ project }) => project.genres)),
    recommender: inListOrder(entries.map(({ recommender }) => recommender).filter((value) => value !== none)),
  };
}

function inListOrder(values: readonly string[]): string[] {
  const ordinal = (a: string, b: string) => (a < b ? -1 : a > b ? 1 : 0);
  return [...new Set(values)].sort((a, b) => ordinal(a.toLowerCase(), b.toLowerCase()) || ordinal(a, b));
}
