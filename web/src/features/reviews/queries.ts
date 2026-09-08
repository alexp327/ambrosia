import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  createReview,
  deleteReview,
  fetchReview,
  fetchReviews,
  updateReview,
  type NewReview,
  type ReviewedProject,
  type ReviewEdit,
} from "../../lib/api";

/**
 * Every key this feature caches under, in one object. Invalidation targets are
 * named rather than spelled out at each call site, so a rename is a change here
 * instead of a silently stale screen.
 */
export const reviewKeys = {
  all: ["reviews"] as const,
  list: () => [...reviewKeys.all, "list"] as const,
  detail: (id: string) => [...reviewKeys.all, "detail", id] as const,
};

/**
 * The query's own signal is passed through, so a request the reviewer navigates
 * away from is abandoned quietly rather than reporting at a screen they left.
 */
export function useReviews() {
  return useQuery({
    queryKey: reviewKeys.list(),
    queryFn: ({ signal }) => fetchReviews(signal),
  });
}

export function useReview(id: string) {
  return useQuery({
    queryKey: reviewKeys.detail(id),
    queryFn: ({ signal }) => fetchReview(id, signal),
  });
}

/** Writing a Review changes the list it appears in, so the list is refetched. */
export function useCreateReview() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: ({ project, values }: { project: ReviewedProject; values: NewReview }) =>
      createReview(project, values),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: reviewKeys.list() });
    },
  });
}

/**
 * An edit changes both the Review and its row in the list, so both are
 * invalidated. Deliberately no optimistic update: a rollback path is not worth
 * maintaining for a single-user app on a local network.
 */
export function useUpdateReview(id: string) {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (edit: ReviewEdit) => updateReview(id, edit),
    onSuccess: async (updated) => {
      queryClient.setQueryData(reviewKeys.detail(id), updated);
      await queryClient.invalidateQueries({ queryKey: reviewKeys.list() });
    },
  });
}

export function useDeleteReview() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (id: string) => deleteReview(id),
    onSuccess: async (_, id) => {
      queryClient.removeQueries({ queryKey: reviewKeys.detail(id) });
      await queryClient.invalidateQueries({ queryKey: reviewKeys.list() });
    },
  });
}
