import type { Review } from "../../lib/api";
import { longDate, monthAndYear } from "../../lib/date";
import * as list from "../../listing/view";
import { none } from "../../listing/view";
import { releaseDate, releaseYear } from "./format";

/**
 * The Reviews list's vocabulary: every field its chips filter on and every key
 * it sorts by, in one place. How each is written in the URL, read back and
 * named is the same for every list (`listing/view`); the API declares the same
 * parameters (ADR-0011).
 *
 * A Type is the one a row shows ("Mixtape"). An empty Recommender is "none".
 * Date Recommended is named as on the Backlog, where it is the same field
 * (ADR-0013): a Review with none is in no range of them, and sorts as the
 * oldest. The search box writes `q`, over the artist, title and Recommender,
 * as the Backlog's does.
 */

export type RatingChip = list.ScaleChip;

export type TextChip = list.TextChip;

export type Chip = list.Chip;

export type SortKey =
  | "reviewed"
  | "rating"
  | "artist"
  | "recommender"
  | "recommended"
  | "type"
  | "title"
  | "released"
  | "ownedPhysically"
  | "inBacklog";

export type Sort = list.Sort<SortKey>;

export type ListView = list.ListView<SortKey>;

export const ratings = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10] as const;

export const reviewList: list.Vocabulary<SortKey, Review> = {
  fields: {
    artist: { kind: "text", label: "Artist" },
    title: { kind: "contains", label: "Title" },
    rating: { kind: "scale", label: "Rating", values: ratings },
    type: { kind: "text", label: "Type" },
    released: { kind: "years", label: "Release year" },
    reviewed: { kind: "dates", label: "Date reviewed" },
    ownedPhysically: { kind: "flag", label: "Owned physically" },
    inBacklog: { kind: "flag", label: "In Backlog" },
    recommender: { kind: "text", label: "Recommender", emptyAllowed: true },
    recommended: { kind: "dates", label: "Date recommended" },
  },
  sorts: [
    {
      key: "reviewed",
      label: "Date reviewed",
      descending: "Newest first",
      ascending: "Oldest first",
      detail: (review) => longDate(review.dateReviewed),
    },
    { key: "rating", label: "Rating", descending: "Highest first", ascending: "Lowest first" },
    { key: "artist", label: "Artist", descending: "Z to A", ascending: "A to Z", startsAscending: true },
    {
      key: "recommender",
      label: "Recommender",
      descending: "Z to A",
      ascending: "A to Z",
      startsAscending: true,
      detail: (review) => (review.recommender === none ? "No recommender" : review.recommender),
    },
    {
      key: "recommended",
      label: "Date recommended",
      descending: "Newest first",
      ascending: "Oldest first",
      // The row never shows it otherwise, so the order would be unreadable.
      detail: ({ dateRecommended }) =>
        dateRecommended === null ? "No date recommended" : longDate(dateRecommended),
    },
    {
      key: "type",
      label: "Type",
      descending: "Z to A",
      ascending: "A to Z",
      startsAscending: true,
      // The type is on the row already; only its absence needs saying.
      detail: (review) => (review.project.type === null ? "No type" : undefined),
    },
    { key: "title", label: "Title", descending: "Z to A", ascending: "A to Z", startsAscending: true },
    {
      key: "released",
      label: "Release date",
      descending: "Newest first",
      ascending: "Oldest first",
      // The row shows the year; only a more precise date, or none, adds anything.
      detail: (review) =>
        review.project.firstReleaseDate === null ? "No release date" : releaseDate(review.project.firstReleaseDate),
    },
    // Every row marks both already.
    { key: "ownedPhysically", label: "Owned physically", descending: "Yes first", ascending: "No first" },
    { key: "inBacklog", label: "In Backlog", descending: "Yes first", ascending: "No first" },
  ],
  defaultSort: { key: "reviewed", descending: true },
  searchable: true,
  rememberedSize: "ambrosia.reviews.pageSize",
};

export const defaultSort = reviewList.defaultSort;

export const readView = (query: string | URLSearchParams) => list.readView(reviewList, query);

export const writeView = (view: ListView) => list.writeView(reviewList, view);

export const apiQuery = (view: ListView) => list.apiQuery(reviewList, view);

export const changeView = list.changeView<SortKey>;

export const pageSize = list.pageSize;

export const chipLabel = (chip: Chip) => list.chipLabel(reviewList, chip);

export const sortBy = (key: SortKey) => list.sortBy(reviewList, key);

export const rowDetail = (review: Review, sort: Sort) => list.rowDetail(reviewList, review, sort);

/**
 * What a cover shows for the sort, beyond its title, artist and rating. The
 * same as a row, and also the type or year when sorted by one, which a row
 * always shows and a cover has no room to.
 */
export function tileDetail(review: Review, sort: Sort): string | undefined {
  const { type, firstReleaseDate } = review.project;
  const shown = { type, released: releaseYear(firstReleaseDate) };
  const onRow = sort.key === "type" || sort.key === "released" ? shown[sort.key] : null;
  return rowDetail(review, sort) ?? onRow ?? undefined;
}

/**
 * The Reviews in runs of the month they were reviewed in, for a list sorted by
 * it. The order is the list's own; nothing is moved to join a run. Undefined
 * when a month would come up twice: the rows are still the last sort's, on
 * screen until this one's arrive.
 */
export function reviewMonths(reviews: readonly Review[]): { month: string; reviews: Review[] }[] | undefined {
  const months: { month: string; reviews: Review[] }[] = [];
  for (const review of reviews) {
    const month = monthAndYear(review.dateReviewed);
    const last = months.at(-1);
    if (last?.month === month) last.reviews.push(review);
    else if (months.some((earlier) => earlier.month === month)) return undefined;
    else months.push({ month, reviews: [review] });
  }
  return months;
}
