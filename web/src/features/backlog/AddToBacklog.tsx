import { useState, type FormEvent } from "react";
import { toast } from "sonner";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { RecommendationInputs } from "../../components/RecommendationInputs";
import { Toggle } from "../../components/Toggle";
import { candidateFacts, pickedCandidate, type Reviewable } from "../projects/candidate";
import { useAddToBacklog } from "./queries";

/**
 * Puts a search result, or a reviewed Project, in the Backlog, asking who
 * recommended it and when — known now, and wanted by a later Review — and
 * whether it's a priority. Left be, the entry has no Recommender, no Date
 * Recommended and is not a priority. A modal rather than a popover, so on a
 * phone it has the screen and the keyboard has room.
 */
export function AddToBacklog({
  candidate,
  onClose,
}: {
  candidate: Reviewable | null;
  onClose: () => void;
}) {
  return (
    <Dialog open={candidate !== null} onOpenChange={(open) => !open && onClose()}>
      <DialogContent>
        {/* Keyed, so a second result starts with an empty form. */}
        {candidate !== null && <AddForm key={candidate.musicBrainzId} candidate={candidate} onDone={onClose} />}
      </DialogContent>
    </Dialog>
  );
}

function AddForm({ candidate, onDone }: { candidate: Reviewable; onDone: () => void }) {
  const add = useAddToBacklog();
  const [recommender, setRecommender] = useState("");
  const [priority, setPriority] = useState(false);
  const [dateRecommended, setDateRecommended] = useState("");
  const [error, setError] = useState<string | null>(null);

  async function submit(event: FormEvent) {
    event.preventDefault();
    setError(null);
    try {
      const trimmed = recommender.trim();
      await add.mutateAsync({
        project: pickedCandidate(candidate),
        // Left empty, each is sent as none.
        entry: {
          recommender: trimmed === "" ? null : trimmed,
          priority,
          dateRecommended: dateRecommended === "" ? null : dateRecommended,
        },
      });
      onDone();
      toast.success("Added to the backlog");
    } catch (cause: unknown) {
      setError(cause instanceof Error ? cause.message : String(cause));
    }
  }

  return (
    <form className="flex flex-col gap-4" onSubmit={submit}>
      <DialogHeader>
        <DialogTitle>{candidate.title}</DialogTitle>
        <DialogDescription>{candidateFacts(candidate)}</DialogDescription>
      </DialogHeader>

      <RecommendationInputs
        recommender={recommender}
        dateRecommended={dateRecommended}
        onRecommenderChange={setRecommender}
        onDateRecommendedChange={setDateRecommended}
      />
      <Toggle
        label="Priority"
        description="Listed first in the Backlog"
        checked={priority}
        onCheckedChange={setPriority}
      />

      {error !== null && (
        <Alert variant="destructive">
          <AlertTitle>Not added</AlertTitle>
          <AlertDescription>{error}</AlertDescription>
        </Alert>
      )}

      <DialogFooter>
        <Button type="submit" disabled={add.isPending}>
          {add.isPending ? "Adding…" : "Add"}
        </Button>
      </DialogFooter>
    </form>
  );
}
