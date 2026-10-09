import { useState } from "react";
import { Button } from "@/components/ui/button";
import { ToggleGroup, ToggleGroupItem } from "@/components/ui/toggle-group";
import { fieldLabel, type FlagChip, type FlagField } from "./view";

/**
 * An Owned Physically or Redux chip's contents: yes or no. A new chip starts
 * at yes, the end a reviewer usually wants to see.
 */
export function FlagEditor({
  field,
  initial,
  onApply,
  onRemove,
}: {
  field: FlagField;
  initial: FlagChip | null;
  onApply: (chip: FlagChip) => void;
  onRemove?: () => void;
}) {
  const [value, setValue] = useState(initial?.value ?? true);

  return (
    <form
      className="flex flex-col gap-4"
      onSubmit={(event) => {
        event.preventDefault();
        onApply({ field, value });
      }}
    >
      <ToggleGroup
        type="single"
        variant="outline"
        aria-label={fieldLabel(field)}
        value={value ? "yes" : "no"}
        // Tapping the chosen item again would clear it; a chip is always one or the other.
        onValueChange={(next) => next !== "" && setValue(next === "yes")}
      >
        <ToggleGroupItem value="yes">Yes</ToggleGroupItem>
        <ToggleGroupItem value="no">No</ToggleGroupItem>
      </ToggleGroup>

      <div className="flex justify-end gap-2">
        {onRemove !== undefined && (
          <Button type="button" variant="ghost" onClick={onRemove}>
            Remove
          </Button>
        )}
        <Button type="submit">Apply</Button>
      </div>
    </form>
  );
}
