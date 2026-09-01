export type Project = {
  id: string;
  musicBrainzId: string;
  artistCredit: string;
  title: string;
  /** The single word to show. Derived by the API from both raw MusicBrainz values. */
  type: string | null;
  primaryType: string | null;
  secondaryTypes: string[];
  firstReleaseDate: string | null;
  genres: string[];
  coverArtUrl: string | null;
};

export type Review = {
  id: string;
  rating: number;
  notes: string;
  highlights: string;
  recommender: string;
  dateReviewed: string;
  ownsVinyl: boolean;
  needsReduxReview: boolean;
  project: Project;
};

/**
 * The API is same-origin: Caddy serves the SPA and proxies /api to the API, and
 * `npm run dev` proxies the same path. There is no base URL to configure.
 */
export async function fetchReviews(signal?: AbortSignal): Promise<Review[]> {
  return await request<Review[]>("/api/reviews", { signal });
}

export async function fetchReview(id: string, signal?: AbortSignal): Promise<Review> {
  return await request<Review>(`/api/reviews/${id}`, { signal });
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(path, init);
  if (!response.ok) throw new Error(`The API responded ${response.status}.`);
  return (await response.json()) as T;
}
