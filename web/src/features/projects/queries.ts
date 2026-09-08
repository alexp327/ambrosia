import { useQuery } from "@tanstack/react-query";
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
 * Nothing is searched until there is something to search for. The catalogue is
 * flaky by nature (ADR-0002), so a failed search is retried before the reviewer
 * is told anything, and results are held long enough that repeating a search is
 * instant.
 */
export function useProjectSearch(query: string) {
  return useQuery({
    queryKey: projectKeys.search(query),
    queryFn: ({ signal }) => searchProjects(query, signal),
    enabled: query.trim().length > 0,
    retry: 2,
    staleTime: 5 * 60_000,
  });
}
