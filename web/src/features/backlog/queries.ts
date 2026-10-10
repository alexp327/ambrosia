import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { addToBacklog, fetchBacklog, type PickedCandidate } from "../../lib/api";

/**
 * Every key this feature caches under, in one object, so invalidation names
 * its target rather than spelling it out at a call site.
 */
export const backlogKeys = {
  all: ["backlog"] as const,
  list: () => [...backlogKeys.all, "list"] as const,
};

/**
 * The whole Backlog: what its page lists, what the footer and the bar count,
 * and what Search checks results against. One query, so none of those costs a
 * fetch of its own.
 */
export function useBacklog() {
  return useQuery({
    queryKey: backlogKeys.list(),
    queryFn: ({ signal }) => fetchBacklog(signal),
  });
}

export function useAddToBacklog() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: ({ project, recommender }: { project: PickedCandidate; recommender: string }) =>
      addToBacklog(project, recommender),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: backlogKeys.list() });
    },
  });
}
