import { useState, type FormEvent } from "react";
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
    <form className="review-form" onSubmit={submit}>
      <label>
        Rating
        <input
          type="number"
          min={1}
          max={10}
          required
          value={values.rating}
          onChange={(event) => set("rating", event.target.valueAsNumber)}
        />
      </label>

      <label>
        Reviewed on
        <input
          type="date"
          required
          value={values.dateReviewed}
          onChange={(event) => set("dateReviewed", event.target.value)}
        />
      </label>

      <label>
        Notes
        <textarea
          rows={6}
          value={values.notes}
          onChange={(event) => set("notes", event.target.value)}
        />
      </label>

      <label>
        Highlights
        <textarea
          rows={2}
          value={values.highlights}
          onChange={(event) => set("highlights", event.target.value)}
        />
      </label>

      <label>
        Recommended by
        <input
          type="text"
          value={values.recommender}
          onChange={(event) => set("recommender", event.target.value)}
        />
      </label>

      <label className="checkbox">
        <input
          type="checkbox"
          checked={values.ownsVinyl}
          onChange={(event) => set("ownsVinyl", event.target.checked)}
        />
        I own this on vinyl
      </label>

      <label className="checkbox">
        <input
          type="checkbox"
          checked={values.needsReduxReview}
          onChange={(event) => set("needsReduxReview", event.target.checked)}
        />
        Needs a redux review
      </label>

      {error !== null && <p role="alert" className="error">Not saved: {error}</p>}

      <div className="actions">
        <button type="submit" disabled={saving}>
          {saving ? "Saving…" : submitLabel}
        </button>
        {onCancel !== undefined && (
          <button type="button" onClick={onCancel} disabled={saving}>
            Cancel
          </button>
        )}
      </div>
    </form>
  );
}
