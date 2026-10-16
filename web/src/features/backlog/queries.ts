import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  addToBacklog,
  fetchBacklog,
  fetchBacklogEntry,
  fetchBacklogPickerValues,
  pickFromBacklog,
  removeFromBacklog,
  updateBacklogEntry,
  type BacklogEdit,
  type NewBacklogEntry,
  type PickedCandidate,
} from "../../lib/api";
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
  pickerValues: () => [...backlogKeys.all, "picker-values"] as const,
  /** One pick at random; never served from the cache, or every roll would land in the same place. */
  pick: (query: string) => [...backlogKeys.all, "pick", query] as const,
};

/**
 * A pick at random from the Backlog `query` narrows to (see `pickQuery`), read
 * when Random or Roll again is pressed rather than on render. Always fetched
 * and never kept: a cached pick isn't random.
 */
export function usePickFromBacklog() {
  const queryClient = useQueryClient();

  return (query: string) =>
    queryClient.fetchQuery({
      queryKey: backlogKeys.pick(query),
      queryFn: ({ signal }) => pickFromBacklog(query, signal),
      staleTime: 0,
      gcTime: 0,
    });
}

/**
 * With no query, the whole Backlog: what the footer counts, what Search checks
 * results against and what a new Review takes its Recommender from. One query,
 * so none of those costs a fetch of its own. With one, the Backlog page's view of it; changing the query keeps the
 * last list on screen while the next one loads, so narrowing it doesn't flash
 * a loading state.
 */
export function useBacklog(query = "") {
  return useQuery({
    queryKey: backlogKeys.list(query),
    queryFn: ({ signal }) => fetchBacklog(query, signal),
    placeholderData: keepPreviousData,
  });
}

/**
 * Every artist, type, genre and recommender in the Backlog, whatever the list
 * is filtered to: what the Backlog page's chips offer.
 */
export function useBacklogPickerValues() {
  return useQuery({
    queryKey: backlogKeys.pickerValues(),
    queryFn: ({ signal }) => fetchBacklogPickerValues(signal),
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
 */
export function useAddToBacklog() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: ({ project, entry }: { project: PickedCandidate; entry: NewBacklogEntry }) =>
      addToBacklog(project, entry),
    onSuccess: async () => {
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
        queryClient.invalidateQueries({ queryKey: backlogKeys.pickerValues() }),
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
        queryClient.invalidateQueries({ queryKey: backlogKeys.lists() }),
        queryClient.invalidateQueries({ queryKey: backlogKeys.pickerValues() }),
        // The last entry with a Recommender may have gone with it, and every
        // Review says whether its Project is still in the Backlog.
        queryClient.invalidateQueries({ queryKey: reviewKeys.all }),
      ]);
    },
  });
}
