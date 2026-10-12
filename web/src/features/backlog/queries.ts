import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  addToBacklog,
  fetchBacklog,
  fetchBacklogEntry,
  removeFromBacklog,
  updateBacklogEntry,
  type PickedCandidate,
} from "../../lib/api";
import { reviewKeys } from "../reviews/queries";

/**
 * Every key this feature caches under, in one object, so invalidation names
 * its target rather than spelling it out at a call site.
 */
export const backlogKeys = {
  all: ["backlog"] as const,
  list: () => [...backlogKeys.all, "list"] as const,
  entry: (projectId: string) => [...backlogKeys.all, "entry", projectId] as const,
};

/**
 * The whole Backlog: what its page lists, what the footer counts, what Search
 * checks results against and what a new Review takes its Recommender from. One
 * query, so none of those costs a fetch of its own.
 */
export function useBacklog() {
  return useQuery({
    queryKey: backlogKeys.list(),
    queryFn: ({ signal }) => fetchBacklog(signal),
  });
}

export function useBacklogEntry(projectId: string) {
  return useQuery({
    queryKey: backlogKeys.entry(projectId),
    queryFn: ({ signal }) => fetchBacklogEntry(projectId, signal),
  });
}

/**
 * A Recommender written on an entry is offered by every Recommender picker, so
 * a write that can add one refetches the picker values too.
 */
export function useAddToBacklog() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: ({ project, recommender }: { project: PickedCandidate; recommender: string }) =>
      addToBacklog(project, recommender),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: backlogKeys.all }),
        queryClient.invalidateQueries({ queryKey: reviewKeys.pickerValues() }),
      ]);
    },
  });
}

export function useUpdateBacklogEntry(projectId: string) {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (recommender: string) => updateBacklogEntry(projectId, recommender),
    onSuccess: async (updated) => {
      queryClient.setQueryData(backlogKeys.entry(projectId), updated);
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: backlogKeys.list() }),
        queryClient.invalidateQueries({ queryKey: reviewKeys.pickerValues() }),
      ]);
    },
  });
}

export function useRemoveFromBacklog() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (projectId: string) => removeFromBacklog(projectId),
    onSuccess: async (_, projectId) => {
      queryClient.removeQueries({ queryKey: backlogKeys.entry(projectId) });
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: backlogKeys.list() }),
        // The last entry with a Recommender may have gone with it.
        queryClient.invalidateQueries({ queryKey: reviewKeys.pickerValues() }),
      ]);
    },
  });
}
