import { useId, useState } from "react";
import { Button } from "@/components/ui/button";
import { Slider } from "@/components/ui/slider";
import { ToggleGroup, ToggleGroupItem } from "@/components/ui/toggle-group";
import { ratings, type RatingChip } from "./view";

type Mode = "exactly" | "atLeast" | "atMost" | "between";

const modes: { mode: Mode; label: string }[] = [
  { mode: "exactly", label: "Exactly" },
  { mode: "atLeast", label: "At least" },
  { mode: "atMost", label: "At most" },
  { mode: "between", label: "Between" },
];

/**
 * A Rating chip's contents: is or is not, then exact ratings (any number of
 * them, OR'd) or one end or both of a range. Nothing reaches the URL until
 * Apply, so the list doesn't refetch on every tap.
 */
export function RatingEditor({
  initial,
  onApply,
  onRemove,
}: {
  initial: RatingChip | null;
  onApply: (chip: RatingChip) => void;
  onRemove?: () => void;
}) {
  const [draft, setDraft] = useState(() => draftOf(initial));
  const set = (change: Partial<Draft>) => setDraft((current) => ({ ...current, ...change }));
  const rangeLabel = useId();

  return (
    <div className="flex flex-col gap-4">
      <ToggleGroup
        type="single"
        variant="outline"
        aria-label="Match"
        value={draft.negated ? "isNot" : "is"}
        // Tapping the chosen item again would clear it; a chip is always one or the other.
        onValueChange={(value) => value !== "" && set({ negated: value === "isNot" })}
      >
        <ToggleGroupItem value="is">is</ToggleGroupItem>
        <ToggleGroupItem value="isNot">is not</ToggleGroupItem>
      </ToggleGroup>

      <ToggleGroup
        type="single"
        variant="outline"
        aria-label="Compare"
        value={draft.mode}
        onValueChange={(value) => value !== "" && set({ mode: value as Mode })}
      >
        {modes.map(({ mode, label }) => (
          <ToggleGroupItem key={mode} value={mode}>
            {label}
          </ToggleGroupItem>
        ))}
      </ToggleGroup>

      {draft.mode === "between" ? (
        <div className="flex flex-col gap-3">
          <p id={rangeLabel} className="m-0 text-center font-display text-2xl tracking-wide tabular-nums">
            {draft.range[0]}–{draft.range[1]}
          </p>
          <Slider
            min={ratings[0]}
            max={ratings.at(-1)}
            step={1}
            minStepsBetweenThumbs={0}
            value={draft.range}
            onValueChange={([from, to]) => set({ range: [from, to] })}
            aria-labelledby={rangeLabel}
            className="h-11"
          />
        </div>
      ) : draft.mode === "exactly" ? (
        <ToggleGroup
          type="multiple"
          variant="outline"
          aria-label="Ratings"
          className="grid w-full grid-cols-5"
          value={draft.values.map(String)}
          onValueChange={(values) => set({ values: values.map(Number).sort((a, b) => a - b) })}
        >
          {ratingItems}
        </ToggleGroup>
      ) : (
        <ToggleGroup
          type="single"
          variant="outline"
          aria-label="Ratings"
          className="grid w-full grid-cols-5"
          value={String(draft.bound)}
          onValueChange={(value) => value !== "" && set({ bound: Number(value) })}
        >
          {ratingItems}
        </ToggleGroup>
      )}

      <div className="flex justify-end gap-2">
        {onRemove !== undefined && (
          <Button type="button" variant="ghost" onClick={onRemove}>
            Remove
          </Button>
        )}
        <Button
          type="button"
          disabled={draft.mode === "exactly" && draft.values.length === 0}
          onClick={() => onApply(chipOf(draft))}
        >
          Apply
        </Button>
      </div>
    </div>
  );
}

const ratingItems = ratings.map((rating) => (
  <ToggleGroupItem key={rating} value={String(rating)}>
    {rating}
  </ToggleGroupItem>
));

/** Every mode's input is kept, so switching modes and back loses nothing. */
type Draft = {
  negated: boolean;
  mode: Mode;
  values: number[];
  bound: number;
  range: [number, number];
};

function draftOf(chip: RatingChip | null): Draft {
  const draft: Draft = { negated: chip?.negated ?? false, mode: "exactly", values: [], bound: 7, range: [4, 7] };
  const condition = chip?.condition;
  if (condition === undefined) return draft;
  if (condition.kind === "values") return { ...draft, values: condition.values };
  const { from, to } = condition;
  if (to === null) return { ...draft, mode: "atLeast", bound: from! };
  if (from === null) return { ...draft, mode: "atMost", bound: to };
  return { ...draft, mode: "between", range: [from, to] };
}

function chipOf(draft: Draft): RatingChip {
  const { negated } = draft;
  const condition: RatingChip["condition"] =
    draft.mode === "exactly"
      ? { kind: "values", values: draft.values }
      : draft.mode === "atLeast"
        ? { kind: "range", from: draft.bound, to: null }
        : draft.mode === "atMost"
          ? { kind: "range", from: null, to: draft.bound }
          : { kind: "range", from: draft.range[0], to: draft.range[1] };
  return { field: "rating", negated, condition };
}
