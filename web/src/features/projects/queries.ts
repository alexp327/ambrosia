import { useQuery } from "@tanstack/react-query";
import { fetchProjects } from "../../lib/api";

/**
 * Projects are read-only until the MusicBrainz catalogue spec: there is nothing
 * here to invalidate yet, but the factory is where the keys live so that adding
 * a write does not have to invent one.
 */
export const projectKeys = {
  all: ["projects"] as const,
  list: () => [...projectKeys.all, "list"] as const,
};

export function useProjects() {
  return useQuery({
    queryKey: projectKeys.list(),
    queryFn: ({ signal }) => fetchProjects(signal),
  });
}
