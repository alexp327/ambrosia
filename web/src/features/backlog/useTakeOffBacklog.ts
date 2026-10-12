import { toast } from "sonner";
import { useRemoveFromBacklog } from "./queries";

/**
 * Taking a Project off the Backlog, from wherever it's offered, says so in a
 * toast, or says why not. `then` runs once it's off and before the toast, so a
 * page that no longer exists can be left first and the toast lands on the next.
 */
export function useTakeOffBacklog() {
  const remove = useRemoveFromBacklog();

  async function takeOff(projectId: string, then?: () => unknown): Promise<void> {
    try {
      await remove.mutateAsync(projectId);
      await then?.();
      toast.success("Taken off the Backlog");
    } catch (cause: unknown) {
      toast.error(cause instanceof Error ? cause.message : String(cause));
    }
  }

  return { takeOff, isPending: remove.isPending };
}
