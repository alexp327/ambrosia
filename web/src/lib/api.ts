import type { components } from "./api-types";
import { failure } from "./problem";

/**
 * Response types are generated from the API's committed OpenAPI document, so a
 * renamed C# property breaks this build rather than turning up as `undefined`
 * at runtime. Nothing here re-describes a shape the API already publishes.
 */
export type Project = components["schemas"]["ProjectResponse"];
export type Review = components["schemas"]["ReviewResponse"];

/**
 * A partial update: a field left out is a field left alone, which is why every
 * property of the published request is optional here.
 */
export type ReviewEdit = Partial<components["schemas"]["UpdateReviewRequest"]>;

/** Everything a new Review needs, minus the Project the caller picked. */
export type NewReview = Omit<components["schemas"]["CreateReview"], "projectId">;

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

export async function fetchProjects(signal?: AbortSignal): Promise<Project[]> {
  return await request<Project[]>("/api/projects", { signal });
}

export async function createReview(projectId: string, review: NewReview): Promise<Review> {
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
