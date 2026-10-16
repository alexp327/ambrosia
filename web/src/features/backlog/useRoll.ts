import { useState } from "react";
import { useNavigate } from "react-router";
import { toast } from "sonner";
import { usePickFromBacklog } from "./queries";
import { pickQuery, rolledTo } from "./random";

/**
 * Random and Roll again: ask the API for a pick from the Backlog `query`
 * narrows to (see `rollQuery`), less `except`, and go to its page carrying the
 * query. When nothing is left to pick, or the pick fails, a toast says so and
 * the reviewer stays where they are.
 */
export function useRoll() {
  const pick = usePickFromBacklog();
  const navigate = useNavigate();
  const [isPending, setPending] = useState(false);

  async function roll(query: string, except?: string): Promise<void> {
    setPending(true);
    try {
      const picked = await pick(pickQuery(query, except));
      if (picked === null) {
        toast.info(except === undefined ? "Nothing in the Backlog fits that." : "Nothing else in the Backlog fits that.");
        return;
      }
      await navigate(rolledTo(picked.project.id, query));
    } catch (cause: unknown) {
      toast.error("Could not pick from the Backlog", {
        description: cause instanceof Error ? cause.message : String(cause),
      });
    } finally {
      setPending(false);
    }
  }

  return { roll, isPending };
}
