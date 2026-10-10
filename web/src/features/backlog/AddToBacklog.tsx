import { useId, useState, type FormEvent } from "react";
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
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { ToggleGroup, ToggleGroupItem } from "@/components/ui/toggle-group";
import type { ProjectCandidate } from "../../lib/api";
import { candidateFacts, pickedCandidate } from "../projects/candidate";
import { usePickerValues } from "../reviews/queries";
import { useAddToBacklog } from "./queries";

/**
 * Puts a search result in the Backlog, asking only who recommended it — the
 * one thing known now that a later Review will want. Leaving it blank adds the
 * entry with no Recommender. A modal rather than a popover, so on a phone it
 * has the screen and the keyboard has room.
 */
export function AddToBacklog({
  candidate,
  onClose,
}: {
  candidate: ProjectCandidate | null;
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

function AddForm({ candidate, onDone }: { candidate: ProjectCandidate; onDone: () => void }) {
  const add = useAddToBacklog();
  const [recommender, setRecommender] = useState("");
  const [error, setError] = useState<string | null>(null);

  async function submit(event: FormEvent) {
    event.preventDefault();
    setError(null);
    try {
      await add.mutateAsync({ project: pickedCandidate(candidate), recommender: recommender.trim() });
      onDone();
      toast.success("Added to the Backlog");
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

      <RecommenderPicker value={recommender} onChange={setRecommender} />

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

/**
 * Free text, with the Recommenders already on Reviews offered underneath and
 * narrowed by what's typed, so a name is picked rather than spelled again.
 */
function RecommenderPicker({ value, onChange }: { value: string; onChange: (value: string) => void }) {
  const id = useId();
  const { data } = usePickerValues();
  const typed = value.trim().toLowerCase();
  const offered = (data?.recommenders ?? []).filter((name) => name.toLowerCase().includes(typed));

  return (
    <div className="flex flex-col gap-1.5">
      <Label htmlFor={id} className="text-muted-foreground">
        Recommended by
      </Label>
      <Input id={id} type="text" value={value} maxLength={200} onChange={(event) => onChange(event.target.value)} />
      {offered.length > 0 && (
        <ToggleGroup
          type="single"
          variant="outline"
          aria-label="Recommenders"
          className="max-h-40 overflow-y-auto"
          value={offered.includes(value) ? value : ""}
          // Tapping the picked name again clears the field.
          onValueChange={onChange}
        >
          {offered.map((name) => (
            <ToggleGroupItem key={name} value={name}>
              {name}
            </ToggleGroupItem>
          ))}
        </ToggleGroup>
      )}
    </div>
  );
}
