/**
 * The error shape every failed request has. Written by hand exactly once
 * rather than generated per endpoint: the API answers every failure with the
 * same RFC 7807 document, so generating it five times would say nothing new.
 */
export type ProblemDetails = {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  /** Present on a validation problem: field name to the messages about it. */
  errors?: Record<string, string[]>;
  /** Present on the duplicate-review conflict. */
  existingReviewId?: string;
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
export async function failure(response: Response): Promise<Error> {
  const problem = (await response.json().catch(() => null)) as ProblemDetails | null;

  // Reviewing a Project twice is not a dead end: the API names the Review that
  // already exists so the client can take the reviewer there.
  if (response.status === 409 && problem?.existingReviewId !== undefined) {
    return new AlreadyReviewedError(problem.existingReviewId);
  }

  const messages = Object.values(problem?.errors ?? {}).flat();
  if (messages.length > 0) return new Error(messages.join(" "));

  return new Error(problem?.detail ?? problem?.title ?? `The API responded ${response.status}.`);
}
