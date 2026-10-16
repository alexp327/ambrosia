import { keepPreviousData, useMutation, useQuery, useQueryClient, type QueryClient } from "@tanstack/react-query";
import {
  addToBacklog,
  fetchBacklog,
  fetchBacklogEntry,
  removeFromBacklog,
  updateBacklogEntry,
  type BacklogEdit,
  type NewBacklogEntry,
  type PickedCandidate,
  type ProjectCandidate,
} from "../../lib/api";
import { withBacklogEntry } from "../projects/candidate";
import { projectKeys } from "../projects/queries";
import { reviewKeys } from "../reviews/queries";

/**
 * Every key this feature caches under, in one object, so invalidation names
 * its target rather than spelling it out at a call site.
 */
export const backlogKeys = {
  all: ["backlog"] as const,
  /** Every list, however it is filtered: what a write invalidates. */
  lists: () => [...backlogKeys.all, "list"] as const,
  list: (query: string) => [...backlogKeys.lists(), query] as const,
  entry: (projectId: string) => [...backlogKeys.all, "entry", projectId] as const,
};

/**
 * With no query, the whole Backlog: what the Backlog page's chips offer and
 * Random picks from. With one, the Backlog page's view of it; changing the
 * query keeps the last list on screen while the next one loads, so narrowing
 * it doesn't flash a loading state.
 */
export function useBacklog(query = "") {
  return useQuery({
    queryKey: backlogKeys.list(query),
    queryFn: ({ signal }) => fetchBacklog(query, signal),
    placeholderData: keepPreviousData,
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
 * a write that can add one refetches the picker values too. Every Review says
 * whether its Project is in the Backlog, so adding one refetches them all.
 * Every search result says so too, so the new entry is patched into the
 * results held rather than searched for again: a search leaves the building.
 */
export function useAddToBacklog() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: ({ project, entry }: { project: PickedCandidate; entry: NewBacklogEntry }) =>
      addToBacklog(project, entry),
    onSuccess: async (added) => {
      queryClient.setQueriesData<ProjectCandidate[]>({ queryKey: projectKeys.all }, (candidates) =>
        candidates === undefined ? undefined : withBacklogEntry(candidates, added),
      );
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: backlogKeys.all }),
        queryClient.invalidateQueries({ queryKey: reviewKeys.all }),
      ]);
    },
  });
}

export function useUpdateBacklogEntry(projectId: string) {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (edit: BacklogEdit) => updateBacklogEntry(projectId, edit),
    onSuccess: async (updated) => {
      queryClient.setQueryData(backlogKeys.entry(projectId), updated);
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: backlogKeys.lists() }),
        queryClient.invalidateQueries({ queryKey: reviewKeys.pickerValues() }),
        staleSearches(queryClient),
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
        queryClient.invalidateQueries({ queryKey: backlogKeys.lists() }),
        // The last entry with a Recommender may have gone with it, and every
        // Review says whether its Project is still in the Backlog.
        queryClient.invalidateQueries({ queryKey: reviewKeys.all }),
        staleSearches(queryClient),
      ]);
    },
  });
}

/**
 * Search results carry their Backlog Entry, so an edit or removal leaves them
 * out of date. Marked stale but not refetched: no search is on screen while an
 * entry is edited, and the next one shown asks the catalogue afresh.
 */
function staleSearches(queryClient: QueryClient) {
  return queryClient.invalidateQueries({ queryKey: projectKeys.all, refetchType: "none" });
}
