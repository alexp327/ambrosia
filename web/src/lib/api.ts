import { getToken } from "@clerk/react";
import type { components } from "./api-types";
import { failure } from "./problem";

/**
 * Response types are generated from the API's committed OpenAPI document, so a
 * renamed C# property breaks this build rather than turning up as `undefined`
 * at runtime. Nothing here re-describes a shape the API already publishes.
 */
export type Project = components["schemas"]["ProjectResponse"];
export type Review = components["schemas"]["ReviewResponse"];

/** One page of the Reviews list, and how many Reviews match across every page. */
export type ReviewPage = components["schemas"]["ListPageOfReviewResponse"];

/** What the Artist and Recommender chips offer, across every Review. */
export type PickerValues = components["schemas"]["PickerValuesResponse"];

/** A release the catalogue offered, before anyone has reviewed it. */
export type ProjectCandidate = components["schemas"]["ProjectCandidateResponse"];

/** The picked candidate, as it travels with the Review or Backlog Entry that makes it a Project. */
export type PickedCandidate = components["schemas"]["PickedCandidate"];

/** One Project in the Backlog, with when it went in and who recommended it. */
export type BacklogEntry = components["schemas"]["BacklogEntryResponse"];

/** What a search result, or a first Review, carries of a Project's Backlog Entry. */
export type CandidateBacklogEntry = components["schemas"]["CandidateBacklogEntry"];

/** One page of the Backlog, and how many entries match across every page. */
export type BacklogPage = components["schemas"]["ListPageOfBacklogEntryResponse"];

/** What the Backlog's Artist, Type, Genre and Recommender chips offer, across the whole Backlog. */
export type BacklogPickerValues = components["schemas"]["BacklogPickerValuesResponse"];

/** What the Reviews of one year, or of all time, add up to. */
export type Stats = components["schemas"]["StatsResponse"];

/**
 * A partial update: a field left out is a field left alone, which is why every
 * property of the published request is optional here.
 */
export type ReviewEdit = Partial<components["schemas"]["UpdateReviewRequest"]>;

/** Everything a new Review needs, minus the Project the caller picked. */
export type NewReview = Omit<components["schemas"]["CreateReview"], "project">;

/** Everything a new Backlog Entry needs, minus the Project the caller picked. */
export type NewBacklogEntry = Omit<components["schemas"]["AddToBacklog"], "project">;

/** A partial update, as {@link ReviewEdit} is: a field left out is left alone. */
export type BacklogEdit = Partial<components["schemas"]["UpdateBacklogEntryRequest"]>;

/**
 * The API is same-origin: Caddy proxies /api to the API and everything else to
 * the nginx that serves this SPA, and `npm run dev` proxies the same path.
 * There is no base URL to configure.
 */
export async function fetchReviews(query: string, signal?: AbortSignal): Promise<ReviewPage> {
  return await request<ReviewPage>(`/api/reviews?${query}`, { signal });
}

export async function fetchPickerValues(signal?: AbortSignal): Promise<PickerValues> {
  return await request<PickerValues>("/api/reviews/picker-values", { signal });
}

export async function fetchReview(id: string, signal?: AbortSignal): Promise<Review> {
  return await request<Review>(`/api/reviews/${id}`, { signal });
}

/** All time where `year` is null. */
export async function fetchStats(year: number | null, signal?: AbortSignal): Promise<Stats> {
  const query = year === null ? "" : `?year=${String(year).padStart(4, "0")}`;
  return await request<Stats>(`/api/stats${query}`, { signal });
}

/**
 * The only outbound-facing read in the app: everything else is served from the
 * API's own rows, which is why the rest of the screens keep working when the
 * catalogue is down.
 */
export async function searchProjects(query: string, signal?: AbortSignal): Promise<ProjectCandidate[]> {
  return await request<ProjectCandidate[]>(
    `/api/projects/search?query=${encodeURIComponent(query)}`,
    { signal },
  );
}

/**
 * The picked candidate is posted with the Review. The API stores it as a
 * Project of its own at that moment, so nothing rendered later depends on the
 * catalogue answering.
 */
export async function createReview(project: PickedCandidate, review: NewReview): Promise<Review> {
  return await request<Review>("/api/reviews", {
    method: "POST",
    headers: { "content-type": "application/json" },
    body: JSON.stringify({ project, ...review }),
  });
}

/** One page of the Backlog, as the query narrows, orders and pages it (ADR-0015). */
export async function fetchBacklog(query: string, signal?: AbortSignal): Promise<BacklogPage> {
  return await request<BacklogPage>(`/api/backlog?${query}`, { signal });
}

/**
 * One entry, picked at random on the server from the whole Backlog the query
 * narrows to, less any `except`. Null when nothing is left to pick: the API's
 * not-found, which Random and Roll again report rather than fail on.
 */
export async function pickFromBacklog(query: string, signal?: AbortSignal): Promise<BacklogEntry | null> {
  return await requestOrNull<BacklogEntry>(
    query === "" ? "/api/backlog/random" : `/api/backlog/random?${query}`,
    { signal },
  );
}

/**
 * The picked candidate travels with the entry, as it does with a Review, so
 * backlogging something never waits on the catalogue.
 */
export async function addToBacklog(project: PickedCandidate, entry: NewBacklogEntry): Promise<BacklogEntry> {
  return await request<BacklogEntry>("/api/backlog", {
    method: "POST",
    headers: { "content-type": "application/json" },
    body: JSON.stringify({ project, ...entry }),
  });
}

export async function fetchBacklogPickerValues(signal?: AbortSignal): Promise<BacklogPickerValues> {
  return await request<BacklogPickerValues>("/api/backlog/picker-values", { signal });
}

/** One entry, by its Project: a Project is in the Backlog at most once. */
export async function fetchBacklogEntry(projectId: string, signal?: AbortSignal): Promise<BacklogEntry> {
  return await request<BacklogEntry>(`/api/backlog/${projectId}`, { signal });
}

/** Only what's given changes. An empty Recommender or Date Recommended clears it. */
export async function updateBacklogEntry(
  projectId: string,
  edit: BacklogEdit,
): Promise<BacklogEntry> {
  return await request<BacklogEntry>(`/api/backlog/${projectId}`, {
    method: "PATCH",
    headers: { "content-type": "application/json" },
    body: JSON.stringify(edit),
  });
}

/** Takes the Project out of the Backlog; the Project and any Review of it stay. */
export async function removeFromBacklog(projectId: string): Promise<void> {
  const response = await send(`/api/backlog/${projectId}`, { method: "DELETE" });
  if (!response.ok) throw await failure(response);
}

export async function updateReview(id: string, edit: ReviewEdit): Promise<Review> {
  return await request<Review>(`/api/reviews/${id}`, {
    method: "PATCH",
    headers: { "content-type": "application/json" },
    body: JSON.stringify(edit),
  });
}

export async function deleteReview(id: string): Promise<void> {
  const response = await send(`/api/reviews/${id}`, { method: "DELETE" });
  if (!response.ok) throw await failure(response);
}

const signedOutHandlers = new Set<() => void>();

/**
 * What to do when the API says the session is over. Registered by the session,
 * which owns signing out; returns the unregister, for an effect's cleanup. A
 * set rather than one slot, so a remount registering before the old cleanup
 * runs can't drop either.
 */
export function onSignedOut(handler: () => void): () => void {
  signedOutHandlers.add(handler);
  return () => {
    signedOutHandlers.delete(handler);
  };
}

function signedOut(): void {
  for (const handler of signedOutHandlers) handler();
}

/**
 * Every API call goes through here. The API trusts nobody without a token, so
 * each request carries the signed-in User's, fresh from Clerk: it refreshes
 * them on its own schedule and caches them in between. A 401 means the session
 * is gone, whatever the request was, so it ends here too.
 */
async function send(path: string, init?: RequestInit): Promise<Response> {
  const headers = new Headers(init?.headers);
  const token = await getToken();
  if (token !== null) headers.set("authorization", `Bearer ${token}`);

  const response = await fetch(path, { ...init, headers });
  if (response.status === 401) signedOut();
  return response;
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  return await read<T>(await send(path, init));
}

/** As {@link request}, for a read whose not-found is an answer, null, rather than a failure. */
async function requestOrNull<T>(path: string, init?: RequestInit): Promise<T | null> {
  const response = await send(path, init);
  if (response.status === 404) return null;
  return await read<T>(response);
}

async function read<T>(response: Response): Promise<T> {
  if (!response.ok) throw await failure(response);
  return (await response.json()) as T;
}
