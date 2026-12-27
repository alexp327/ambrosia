import {
  keepPreviousData,
  useMutation,
  useQuery,
  useQueryClient,
  type QueryClient,
} from "@tanstack/react-query";
import {
  createReview,
  deleteReview,
  fetchPickerValues,
  fetchReview,
  fetchReviews,
  updateReview,
  type NewReview,
  type PickedCandidate,
  type ReviewEdit,
} from "../../lib/api";
import { backlogKeys } from "../backlog/queries";
import { projectKeys } from "../projects/queries";
import { statsKeys } from "../stats/queries";

/**
 * Every key this feature caches under, in one object. Invalidation targets are
 * named rather than spelled out at each call site, so a rename is a change here
 * instead of a silently stale screen.
 */
export const reviewKeys = {
  all: ["reviews"] as const,
  /** Every list, however it is filtered: what a write invalidates. */
  lists: () => [...reviewKeys.all, "list"] as const,
  list: (query: string) => [...reviewKeys.lists(), query] as const,
  detail: (id: string) => [...reviewKeys.all, "detail", id] as const,
  pickerValues: () => [...reviewKeys.all, "picker-values"] as const,
};

/**
 * Invalidated with the lists: any write can add, rename or remove the last
 * Review with an artist, recommender or type. The Backlog too, because every
 * entry carries a summary of its Project's Review, and a save can take its
 * Project out of it. The stats are sums over every Review. Search results
 * carry their Backlog Entry, so they are marked stale, but not refetched: none
 * is on screen during a save.
 */
async function invalidateLists(queryClient: QueryClient) {
  await Promise.all([
    queryClient.invalidateQueries({ queryKey: reviewKeys.lists() }),
    queryClient.invalidateQueries({ queryKey: reviewKeys.pickerValues() }),
    queryClient.invalidateQueries({ queryKey: backlogKeys.all }),
    queryClient.invalidateQueries({ queryKey: statsKeys.all }),
    queryClient.invalidateQueries({ queryKey: projectKeys.all, refetchType: "none" }),
  ]);
}

/**
 * The query's own signal is passed through, so a request the reviewer navigates
 * away from is abandoned quietly rather than reporting at a screen they left.
 *
 * One page, which the query always names (ADR-0015). Changing the query keeps
 * the last page on screen while the next one loads, so narrowing or paging
 * doesn't flash a loading state.
 */
export function useReviews(query: string) {
  return useQuery({
    queryKey: reviewKeys.list(query),
    queryFn: ({ signal }) => fetchReviews(query, signal),
    placeholderData: keepPreviousData,
  });
}

/**
 * Every artist, recommender and type, whatever the list is filtered to. The
 * recommenders include those only ever written on a Backlog entry.
 */
export function usePickerValues() {
  return useQuery({
    queryKey: reviewKeys.pickerValues(),
    queryFn: ({ signal }) => fetchPickerValues(signal),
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
    mutationFn: ({ project, values }: { project: PickedCandidate; values: NewReview }) =>
      createReview(project, values),
    onSuccess: async () => {
      await invalidateLists(queryClient);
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
      await invalidateLists(queryClient);
    },
  });
}

export function useDeleteReview() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (id: string) => deleteReview(id),
    onSuccess: async (_, id) => {
      queryClient.removeQueries({ queryKey: reviewKeys.detail(id) });
      await invalidateLists(queryClient);
    },
  });
}
