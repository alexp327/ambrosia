import { useId, useRef, useState, type FormEvent, type ReactNode } from "react";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogClose,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { Label } from "@/components/ui/label";
import { Textarea } from "@/components/ui/textarea";
import { Slider } from "@/components/ui/slider";
import { SaveBar } from "../../chrome/SaveBar";
import { DatePicker } from "../../components/DatePicker";
import { RecommendationInputs } from "../../components/RecommendationInputs";
import { Toggle } from "../../components/Toggle";
import { RatingBar } from "./RatingBar";
import { RatingNumeral } from "./RatingNumeral";
import type { ReviewValues } from "./values";

/**
 * Every authored field of a Review, shared by editing an existing one and
 * writing a new one. A save that fails says so and leaves the form filled in,
 * so nothing is lost and nothing looks recorded that was not.
 *
 * Saving a Review of a backlogged Project, first or revised, asks first
 * whether it should leave the Backlog: the answer goes with the save, as one
 * request, so it is never removed silently and never left by a missed prompt.
 */
export function ReviewForm({
  initial,
  submitLabel,
  inBacklog,
  onSubmit,
  onCancel,
}: {
  initial: ReviewValues;
  submitLabel: string;
  /** Whether saving asks to take the Project out of the Backlog. */
  inBacklog: boolean;
  onSubmit: (values: ReviewValues, removeFromBacklog: boolean) => Promise<void>;
  onCancel: () => void;
}) {
  const [values, setValues] = useState(initial);
  const [saving, setSaving] = useState(false);
  const [asking, setAsking] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const removeAndSave = useRef<HTMLButtonElement>(null);

  const set = <K extends keyof ReviewValues>(key: K, value: ReviewValues[K]) =>
    setValues((current) => ({ ...current, [key]: value }));

  function submit(event: FormEvent) {
    event.preventDefault();
    if (inBacklog) setAsking(true);
    else void save(false);
  }

  async function save(removeFromBacklog: boolean) {
    setSaving(true);
    setError(null);
    try {
      await onSubmit(values, removeFromBacklog);
    } catch (cause: unknown) {
      setError(cause instanceof Error ? cause.message : String(cause));
    } finally {
      setSaving(false);
    }
  }

  return (
    <form className="flex max-w-160 flex-col gap-5" onSubmit={submit}>
      <RatingSlider rating={values.rating} onRatingChange={(rating) => set("rating", rating)} />

      <Field label="Notes">
        {(id) => (
          <Textarea
            id={id}
            className="min-h-36"
            value={values.notes}
            onChange={(event) => set("notes", event.target.value)}
          />
        )}
      </Field>

      <Field label="Highlights">
        {(id) => (
          <Textarea
            id={id}
            rows={1}
            value={values.highlights}
            onChange={(event) => set("highlights", event.target.value)}
          />
        )}
      </Field>

      <RecommendationInputs
        recommender={values.recommender}
        dateRecommended={values.dateRecommended}
        onRecommenderChange={(recommender) => set("recommender", recommender)}
        onDateRecommendedChange={(dateRecommended) => set("dateRecommended", dateRecommended)}
      />

      <Field label="Reviewed on">
        {(id) => (
          <DatePicker
            id={id}
            label="Reviewed on"
            value={values.dateReviewed}
            onChange={(date) => set("dateReviewed", date)}
          />
        )}
      </Field>

      <Toggle
        label="I own a physical copy"
        checked={values.ownedPhysically}
        onCheckedChange={(checked) => set("ownedPhysically", checked)}
      />

      {error !== null && (
        <Alert ref={reveal} variant="destructive">
          <AlertTitle>Not saved</AlertTitle>
          <AlertDescription>{error}</AlertDescription>
        </Alert>
      )}

      <SaveBar>
        <Button type="button" variant="secondary" onClick={onCancel} disabled={saving}>
          Cancel
        </Button>
        <Button type="submit" className="flex-1 md:min-w-40 md:flex-none" disabled={saving}>
          {saving ? "Saving…" : submitLabel}
        </Button>
      </SaveBar>

      {/* Cancelling saves nothing and leaves the form as it was, as Escape or
          a tap outside does: a plain dialog rather than an alert dialog, which
          would ignore the tap. Removing is what most first Reviews of a
          backlogged Project want, so it has the focus. */}
      <Dialog open={asking} onOpenChange={setAsking}>
        <DialogContent
          showCloseButton={false}
          aria-describedby={undefined}
          onOpenAutoFocus={(event) => {
            event.preventDefault();
            removeAndSave.current?.focus();
          }}
        >
          <DialogHeader>
            <DialogTitle>Remove from Backlog?</DialogTitle>
          </DialogHeader>
          <DialogFooter>
            <DialogClose asChild>
              <Button type="button" variant="ghost">
                Cancel
              </Button>
            </DialogClose>
            <DialogClose asChild>
              <Button type="button" variant="secondary" onClick={() => void save(false)}>
                Keep &amp; save
              </Button>
            </DialogClose>
            <DialogClose asChild>
              <Button ref={removeAndSave} type="button" onClick={() => void save(true)}>
                Remove &amp; save
              </Button>
            </DialogClose>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </form>
  );
}

/**
 * Scrolls a failed save's message into view: Save is always in reach, so it
 * may have been pressed from anywhere in the form.
 */
function reveal(message: HTMLElement | null) {
  message?.scrollIntoView({ block: "center" });
}

/** Pairs a label with its control, so the two can never disagree on the id. */
function Field({ label, children }: { label: string; children: (id: string) => ReactNode }) {
  const id = useId();
  return (
    <div className="flex flex-col gap-2">
      <Label id={`${id}-label`} htmlFor={id} className="text-muted-foreground">
        {label}
      </Label>
      {children(id)}
    </div>
  );
}

/**
 * The rating as its ten segments: press anywhere along them, or drag, and they
 * fill up to there. Ten steps from 1 at the left, so nothing outside 1–10 can
 * be set. The arrow keys move it too, a step at a time.
 *
 * A sideways drag rates; an upward or downward one still scrolls the page, so
 * a bar the width of a phone doesn't trap a thumb that meant to scroll.
 *
 * The bar is a size container so the thumb can be exactly one segment wide,
 * whatever the screen: at a rating it then sits squarely over that segment.
 * The thumb itself is unseen, so the bar shows the focus for it.
 */
function RatingSlider({
  rating,
  onRatingChange,
}: {
  rating: number;
  onRatingChange: (rating: number) => void;
}) {
  const id = useId();
  return (
    <div className="flex flex-col gap-2">
      <Label id={id} className="text-muted-foreground">
        Rating
      </Label>
      <div className="flex items-center gap-4.5">
        {/* The slider already says its value to a screen reader. */}
        <div aria-hidden="true">
          <RatingNumeral rating={rating} />
        </div>
        <Slider
          min={1}
          max={10}
          step={1}
          value={[rating]}
          onValueChange={([value]) => onRatingChange(value)}
          aria-labelledby={id}
          className="@container h-11 max-w-105 flex-1 cursor-pointer touch-pan-y rounded-lg outline-offset-4 outline-ring has-focus-visible:outline-2"
          thumbClassName="h-11 w-[10cqw] bg-transparent shadow-none outline-none after:hidden"
        >
          <RatingBar rating={rating} segmentClassName="h-9 rounded-[7px]" />
        </Slider>
      </div>
    </div>
  );
}
