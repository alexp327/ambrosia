import { useId, useState } from "react";
import { Button } from "@/components/ui/button";
import { Slider } from "@/components/ui/slider";
import { ToggleGroup, ToggleGroupItem } from "@/components/ui/toggle-group";
import type { ScaleChip } from "./view";

type Mode = "exactly" | "atLeast" | "atMost" | "between";

const modes: { mode: Mode; label: string }[] = [
  { mode: "exactly", label: "Exactly" },
  { mode: "atLeast", label: "At least" },
  { mode: "atMost", label: "At most" },
  { mode: "between", label: "Between" },
];

/**
 * A scale chip's contents, like a Rating's: is or is not, then exact values
 * (any number of them, OR'd) or one end or both of a range. Nothing reaches
 * the URL until Apply, so the list doesn't refetch on every tap.
 */
export function ScaleEditor({
  field,
  label,
  scale,
  initial,
  onApply,
  onRemove,
}: {
  field: string;
  label: string;
  scale: readonly number[];
  initial: ScaleChip | null;
  onApply: (chip: ScaleChip) => void;
  onRemove?: () => void;
}) {
  const [draft, setDraft] = useState(() => draftOf(scale, initial));
  const set = (change: Partial<Draft>) => setDraft((current) => ({ ...current, ...change }));
  const rangeLabel = useId();
  const items = scale.map((step) => (
    <ToggleGroupItem key={step} value={String(step)}>
      {step}
    </ToggleGroupItem>
  ));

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
            min={scale[0]}
            max={scale.at(-1)}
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
          aria-label={`${label}s`}
          className="grid w-full grid-cols-5"
          value={draft.values.map(String)}
          onValueChange={(values) => set({ values: values.map(Number).sort((a, b) => a - b) })}
        >
          {items}
        </ToggleGroup>
      ) : (
        <ToggleGroup
          type="single"
          variant="outline"
          aria-label={`${label}s`}
          className="grid w-full grid-cols-5"
          value={String(draft.bound)}
          onValueChange={(value) => value !== "" && set({ bound: Number(value) })}
        >
          {items}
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
          onClick={() => onApply(chipOf(field, draft))}
        >
          Apply
        </Button>
      </div>
    </div>
  );
}


/** Every mode's input is kept, so switching modes and back loses nothing. */
type Draft = {
  negated: boolean;
  mode: Mode;
  values: number[];
  bound: number;
  range: [number, number];
};

/**
 * A new chip's bound and range start a little above the middle of the scale —
 * at least 7, between 4 and 7, on a scale of 1 to 10 — where a reviewer
 * usually starts looking.
 */
function draftOf(scale: readonly number[], chip: ScaleChip | null): Draft {
  const at = (fraction: number) => scale[Math.round((scale.length - 1) * fraction)];
  const draft: Draft = {
    negated: chip?.negated ?? false,
    mode: "exactly",
    values: [],
    bound: at(2 / 3),
    range: [at(1 / 3), at(2 / 3)],
  };
  const condition = chip?.condition;
  if (condition === undefined) return draft;
  if (condition.kind === "values") return { ...draft, values: condition.values };
  const { from, to } = condition;
  if (to === null) return { ...draft, mode: "atLeast", bound: from! };
  if (from === null) return { ...draft, mode: "atMost", bound: to };
  return { ...draft, mode: "between", range: [from, to] };
}

function chipOf(field: string, draft: Draft): ScaleChip {
  const { negated } = draft;
  const condition: ScaleChip["condition"] =
    draft.mode === "exactly"
      ? { kind: "values", values: draft.values }
      : draft.mode === "atLeast"
        ? { kind: "range", from: draft.bound, to: null }
        : draft.mode === "atMost"
          ? { kind: "range", from: null, to: draft.bound }
          : { kind: "range", from: draft.range[0], to: draft.range[1] };
  return { field, negated, condition };
}
