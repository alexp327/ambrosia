import { useId, useState, type ReactNode } from "react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { ToggleGroup, ToggleGroupItem } from "@/components/ui/toggle-group";
import { DatePicker } from "../components/DatePicker";
import { localToday } from "../lib/date";
import type { DatesChip, YearsChip } from "./view";

type Mode = "atLeast" | "atMost" | "between";

const modes: { mode: Mode; label: string }[] = [
  { mode: "atLeast", label: "From" },
  { mode: "atMost", label: "Until" },
  { mode: "between", label: "Between" },
];

/**
 * A years chip's contents, like a Release year's: one end of a span of years
 * or both, each end included. Typed rather than picked, since a year is four
 * keystrokes and a list of every year since 1900 is a long scroll.
 */
export function YearsEditor({
  field,
  initial,
  onApply,
  onRemove,
}: {
  field: string;
  initial: YearsChip | null;
  onApply: (chip: YearsChip) => void;
  onRemove?: () => void;
}) {
  const thisYear = localToday().slice(0, 4);
  return (
    <RangeEditor
      initial={initial === null ? null : { from: initial.from?.toString() ?? null, to: initial.to?.toString() ?? null }}
      defaults={{ from: thisYear, to: thisYear }}
      valid={(year) => /^\d{4}$/.test(year)}
      end={(id, _label, value, onChange) => (
        <Input
          id={id}
          inputMode="numeric"
          maxLength={4}
          value={value}
          onChange={(event) => onChange(event.target.value)}
          className="w-24"
        />
      )}
      onApply={({ from, to }) =>
        onApply({ field, from: from === null ? null : Number(from), to: to === null ? null : Number(to) })
      }
      onRemove={onRemove}
    />
  );
}

/**
 * A dates chip's contents, like a Date reviewed's: one end of a span of days
 * or both, each end included, picked from a calendar. No presets: "this year"
 * is two taps.
 */
export function DatesEditor({
  field,
  initial,
  onApply,
  onRemove,
}: {
  field: string;
  initial: DatesChip | null;
  onApply: (chip: DatesChip) => void;
  onRemove?: () => void;
}) {
  const today = localToday();
  return (
    <RangeEditor
      initial={initial}
      defaults={{ from: `${today.slice(0, 4)}-01-01`, to: today }}
      valid={() => true}
      end={(id, label, value, onChange) => <DatePicker id={id} label={label} value={value} onChange={onChange} />}
      onApply={({ from, to }) => onApply({ field, from, to })}
      onRemove={onRemove}
    />
  );
}

type Ends = { from: string | null; to: string | null };

/**
 * From, until or between, then the ends that mode needs. Both ends are kept
 * whatever the mode, so switching modes and back loses nothing, and they are
 * compared as text: four-digit years and `YYYY-MM-DD` dates order the same
 * either way.
 */
function RangeEditor({
  initial,
  defaults,
  valid,
  end,
  onApply,
  onRemove,
}: {
  initial: Ends | null;
  defaults: { from: string; to: string };
  valid: (value: string) => boolean;
  end: (id: string, label: string, value: string, onChange: (value: string) => void) => ReactNode;
  onApply: (ends: Ends) => void;
  onRemove?: () => void;
}) {
  const [mode, setMode] = useState<Mode>(
    initial === null || (initial.from !== null && initial.to !== null)
      ? "between"
      : initial.to === null
        ? "atLeast"
        : "atMost",
  );
  const [from, setFrom] = useState(initial?.from ?? defaults.from);
  const [to, setTo] = useState(initial?.to ?? defaults.to);
  const id = useId();

  const ends: Ends = { from: mode === "atMost" ? null : from, to: mode === "atLeast" ? null : to };
  const usable =
    (ends.from === null || valid(ends.from)) &&
    (ends.to === null || valid(ends.to)) &&
    (ends.from === null || ends.to === null || ends.from <= ends.to);

  return (
    <div className="flex flex-col gap-4">
      <ToggleGroup
        type="single"
        variant="outline"
        aria-label="Compare"
        value={mode}
        onValueChange={(value) => value !== "" && setMode(value as Mode)}
      >
        {modes.map(({ mode, label }) => (
          <ToggleGroupItem key={mode} value={mode}>
            {label}
          </ToggleGroupItem>
        ))}
      </ToggleGroup>

      <div className="flex flex-wrap gap-4">
        {mode !== "atMost" && <End id={`${id}-from`} label="From" value={from} onChange={setFrom} end={end} />}
        {mode !== "atLeast" && <End id={`${id}-to`} label="Until" value={to} onChange={setTo} end={end} />}
      </div>

      <div className="flex justify-end gap-2">
        {onRemove !== undefined && (
          <Button type="button" variant="ghost" onClick={onRemove}>
            Remove
          </Button>
        )}
        <Button type="button" disabled={!usable} onClick={() => onApply(ends)}>
          Apply
        </Button>
      </div>
    </div>
  );
}

function End({
  id,
  label,
  value,
  onChange,
  end,
}: {
  id: string;
  label: string;
  value: string;
  onChange: (value: string) => void;
  end: (id: string, label: string, value: string, onChange: (value: string) => void) => ReactNode;
}) {
  return (
    <div className="flex flex-col gap-1.5">
      <Label id={`${id}-label`} htmlFor={id} className="text-muted-foreground">
        {label}
      </Label>
      {end(id, label, value, onChange)}
    </div>
  );
}
