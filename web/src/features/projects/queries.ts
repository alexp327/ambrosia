import { useQuery, useQueryClient } from "@tanstack/react-query";
import { searchProjects } from "../../lib/api";

/**
 * Searches are cached by the text that produced them, so going back to correct
 * a choice re-renders rather than re-requests — which matters more here than
 * anywhere else in the app, because the request leaves the building.
 */
export const projectKeys = {
  all: ["projects"] as const,
  search: (query: string) => [...projectKeys.all, "search", query] as const,
};

/**
 * Nothing is searched until there is something to search for, and results are
 * held long enough that repeating a search is instant.
 *
 * A failure is shown at once, never retried from here. The catalogue is flaky
 * by nature (ADR-0002), but the API has already retried it for as long as
 * anyone should wait; trying again in the browser would multiply that wait and
 * the requests behind it. Coming back to the tab doesn't retry either: that is
 * for the reviewer to ask for.
 */
export function useProjectSearch(query: string) {
  return useQuery({
    queryKey: projectKeys.search(query),
    queryFn: ({ signal }) => searchProjects(query, signal),
    enabled: query.trim().length > 0,
    retry: false,
    refetchOnWindowFocus: (search) => search.state.status !== "error",
    staleTime: 5 * 60_000,
  });
}

/**
 * Runs a search again if it is the one on screen and it failed. A search that
 * worked, or is still running, is left alone.
 */
export function useRetryFailedSearch() {
  const queryClient = useQueryClient();

  return (query: string) =>
    queryClient.refetchQueries({
      queryKey: projectKeys.search(query),
      exact: true,
      type: "active",
      predicate: (search) => search.state.status === "error",
    });
}
