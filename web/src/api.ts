export type Project = {
  id: string;
  musicBrainzId: string;
  artist: string;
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

/** Thrown when the reviewer has already reviewed the Project they picked. */
export class AlreadyReviewedError extends Error {
  existingReviewId: string;

  constructor(existingReviewId: string) {
    super("You have already reviewed this.");
    this.existingReviewId = existingReviewId;
  }
}

/**
 * A failed request has to say something a person can act on, so a validation
 * problem is unwrapped into its messages rather than reported as a status code.
 */
async function failure(response: Response): Promise<Error> {
  const problem = (await response.json().catch(() => null)) as {
    errors?: Record<string, string[]>;
    title?: string;
    existingReviewId?: string;
  } | null;

  // Reviewing a Project twice is not a dead end: the API names the Review that
  // already exists so the client can take the reviewer there.
  if (response.status === 409 && problem?.existingReviewId !== undefined) {
    return new AlreadyReviewedError(problem.existingReviewId);
  }

  const messages = Object.values(problem?.errors ?? {}).flat();
  if (messages.length > 0) return new Error(messages.join(" "));

  return new Error(problem?.title ?? `The API responded ${response.status}.`);
}

/**
 * The API is same-origin: Caddy proxies /api to the API and everything else to
 * the nginx that serves this SPA, and `npm run dev` proxies the same path.
 * There is no base URL to configure.
 */
export async function fetchReviews(signal?: AbortSignal): Promise<Review[]> {
  return await request<Review[]>("/api/reviews", { signal });
}

export async function fetchReview(id: string, signal?: AbortSignal): Promise<Review> {
  return await request<Review>(`/api/reviews/${id}`, { signal });
}

/** A partial update: a field left out is a field left alone. */
export type ReviewEdit = {
  rating?: number;
  notes?: string;
  highlights?: string;
  recommender?: string;
  dateReviewed?: string;
  ownsVinyl?: boolean;
  needsReduxReview?: boolean;
};

export async function fetchProjects(signal?: AbortSignal): Promise<Project[]> {
  return await request<Project[]>("/api/projects", { signal });
}

export async function createReview(
  projectId: string,
  review: Required<ReviewEdit>,
): Promise<Review> {
  return await request<Review>("/api/reviews", {
    method: "POST",
    headers: { "content-type": "application/json" },
    body: JSON.stringify({ projectId, ...review }),
  });
}

export async function updateReview(id: string, edit: ReviewEdit): Promise<Review> {
  return await request<Review>(`/api/reviews/${id}`, {
    method: "PATCH",
    headers: { "content-type": "application/json" },
    body: JSON.stringify(edit),
  });
}

export async function deleteReview(id: string): Promise<void> {
  const response = await fetch(`/api/reviews/${id}`, { method: "DELETE" });
  if (!response.ok) throw await failure(response);
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(path, init);
  if (!response.ok) throw await failure(response);
  return (await response.json()) as T;
}
