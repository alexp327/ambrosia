import { keepPreviousData, useQuery } from "@tanstack/react-query";
import { fetchStats } from "../../lib/api";

/** Every key this feature caches under. Writing a Review invalidates them all. */
export const statsKeys = {
  all: ["stats"] as const,
  period: (year: number | null) => [...statsKeys.all, year] as const,
};

/**
 * What the Reviews of one year, or of all time, add up to. Picking another
 * keeps the last answer on screen while the next one loads, and the answer says
 * which year it is for.
 */
export function useStats(year: number | null) {
  return useQuery({
    queryKey: statsKeys.period(year),
    queryFn: ({ signal }) => fetchStats(year, signal),
    placeholderData: keepPreviousData,
  });
}
