import { useState } from "react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { ToggleGroup, ToggleGroupItem } from "@/components/ui/toggle-group";
import type { ContainsChip } from "./view";

/**
 * A contains chip's contents, like a Title's: contains or doesn't, then the
 * text to find. Free text rather than a picker, because a title is remembered
 * in part and every row has a different one.
 */
export function ContainsEditor({
  field,
  label,
  initial,
  onApply,
  onRemove,
}: {
  field: string;
  label: string;
  initial: ContainsChip | null;
  onApply: (chip: ContainsChip) => void;
  onRemove?: () => void;
}) {
  const [negated, setNegated] = useState(initial?.negated ?? false);
  const [text, setText] = useState(initial?.text ?? "");
  const trimmed = text.trim();
  const apply = () => trimmed !== "" && onApply({ field, negated, text: trimmed });

  return (
    <form
      className="flex flex-col gap-4"
      onSubmit={(event) => {
        event.preventDefault();
        apply();
      }}
    >
      <ToggleGroup
        type="single"
        variant="outline"
        aria-label="Match"
        value={negated ? "isNot" : "is"}
        // Tapping the chosen item again would clear it; a chip is always one or the other.
        onValueChange={(value) => value !== "" && setNegated(value === "isNot")}
      >
        <ToggleGroupItem value="is">contains</ToggleGroupItem>
        <ToggleGroupItem value="isNot">does not contain</ToggleGroupItem>
      </ToggleGroup>

      <Input value={text} onChange={(event) => setText(event.target.value)} aria-label={`${label} contains`} />

      <div className="flex justify-end gap-2">
        {onRemove !== undefined && (
          <Button type="button" variant="ghost" onClick={onRemove}>
            Remove
          </Button>
        )}
        <Button type="submit" disabled={trimmed === ""}>
          Apply
        </Button>
      </div>
    </form>
  );
}
