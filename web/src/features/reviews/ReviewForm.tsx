import { useId, useState, type FormEvent, type ReactNode } from "react";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Switch } from "@/components/ui/switch";
import { Textarea } from "@/components/ui/textarea";
import type { ReviewValues } from "./values";

/**
 * Every authored field of a Review, shared by editing an existing one and
 * writing a new one. A save that fails says so and leaves the form filled in,
 * so nothing is lost and nothing looks recorded that was not.
 */
export function ReviewForm({
  initial,
  submitLabel,
  onSubmit,
  onCancel,
}: {
  initial: ReviewValues;
  submitLabel: string;
  onSubmit: (values: ReviewValues) => Promise<void>;
  onCancel?: () => void;
}) {
  const [values, setValues] = useState(initial);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const set = <K extends keyof ReviewValues>(key: K, value: ReviewValues[K]) =>
    setValues((current) => ({ ...current, [key]: value }));

  async function submit(event: FormEvent) {
    event.preventDefault();

    // An empty or half-typed rating reaches here as NaN, which serialises to
    // null — and null means "leave this field alone" to the API, so saving it
    // would silently keep the old rating and report success.
    if (!Number.isInteger(values.rating) || values.rating < 1 || values.rating > 10) {
      setError("A rating must be a whole number between 1 and 10.");
      return;
    }

    setSaving(true);
    setError(null);
    try {
      await onSubmit(values);
    } catch (cause: unknown) {
      setError(cause instanceof Error ? cause.message : String(cause));
    } finally {
      setSaving(false);
    }
  }

  return (
    <form className="mt-3 flex flex-col gap-4" onSubmit={submit}>
      <Field label="Rating">
        {(id) => (
          <Input
            id={id}
            type="number"
            inputMode="numeric"
            min={1}
            max={10}
            required
            value={values.rating}
            onChange={(event) => set("rating", event.target.valueAsNumber)}
          />
        )}
      </Field>

      <Field label="Reviewed on">
        {(id) => (
          <Input
            id={id}
            type="date"
            required
            value={values.dateReviewed}
            onChange={(event) => set("dateReviewed", event.target.value)}
          />
        )}
      </Field>

      <Field label="Notes">
        {(id) => (
          <Textarea
            id={id}
            rows={6}
            value={values.notes}
            onChange={(event) => set("notes", event.target.value)}
          />
        )}
      </Field>

      <Field label="Highlights">
        {(id) => (
          <Textarea
            id={id}
            rows={2}
            value={values.highlights}
            onChange={(event) => set("highlights", event.target.value)}
          />
        )}
      </Field>

      <Field label="Recommended by">
        {(id) => (
          <Input
            id={id}
            type="text"
            value={values.recommender}
            onChange={(event) => set("recommender", event.target.value)}
          />
        )}
      </Field>

      <Toggle
        label="I own this on vinyl"
        checked={values.ownsVinyl}
        onCheckedChange={(checked) => set("ownsVinyl", checked)}
      />

      <Toggle
        label="Put it in the Crate"
        description="Flag for a redux review"
        checked={values.needsReduxReview}
        onCheckedChange={(checked) => set("needsReduxReview", checked)}
      />

      {error !== null && (
        <Alert variant="destructive">
          <AlertTitle>Not saved</AlertTitle>
          <AlertDescription>{error}</AlertDescription>
        </Alert>
      )}

      <div className="flex gap-3">
        <Button type="submit" disabled={saving}>
          {saving ? "Saving…" : submitLabel}
        </Button>
        {onCancel !== undefined && (
          <Button type="button" variant="ghost" onClick={onCancel} disabled={saving}>
            Cancel
          </Button>
        )}
      </div>
    </form>
  );
}

/** Pairs a label with its control, so the two can never disagree on the id. */
function Field({ label, children }: { label: string; children: (id: string) => ReactNode }) {
  const id = useId();
  return (
    <div className="flex flex-col gap-1.5">
      <Label htmlFor={id} className="text-muted-foreground">
        {label}
      </Label>
      {children(id)}
    </div>
  );
}

/**
 * The label fills the rest of the row, so the target is the full width of a
 * phone. Helper text sits inside it, so tapping that flips the switch too, but
 * the switch is named by the label alone and only described by the helper.
 */
function Toggle({
  label,
  description,
  checked,
  onCheckedChange,
}: {
  label: string;
  description?: string;
  checked: boolean;
  onCheckedChange: (checked: boolean) => void;
}) {
  const id = useId();
  return (
    <div className="flex min-h-11 items-center gap-3">
      <Switch
        id={id}
        checked={checked}
        onCheckedChange={onCheckedChange}
        aria-labelledby={`${id}-label`}
        aria-describedby={description === undefined ? undefined : `${id}-description`}
      />
      <Label
        htmlFor={id}
        className="min-h-11 flex-1 flex-col items-start justify-center gap-1 text-base font-normal"
      >
        <span id={`${id}-label`}>{label}</span>
        {description !== undefined && (
          <span id={`${id}-description`} className="text-sm text-muted-foreground">
            {description}
          </span>
        )}
      </Label>
    </div>
  );
}
