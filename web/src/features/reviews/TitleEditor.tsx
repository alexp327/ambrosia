import { useState } from "react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { ToggleGroup, ToggleGroupItem } from "@/components/ui/toggle-group";
import type { TitleChip } from "./view";

/**
 * A Title chip's contents: contains or doesn't, then the text to find. Free
 * text rather than a picker, because a title is remembered in part and every
 * Review has a different one.
 */
export function TitleEditor({
  initial,
  onApply,
  onRemove,
}: {
  initial: TitleChip | null;
  onApply: (chip: TitleChip) => void;
  onRemove?: () => void;
}) {
  const [negated, setNegated] = useState(initial?.negated ?? false);
  const [text, setText] = useState(initial?.text ?? "");
  const trimmed = text.trim();
  const apply = () => trimmed !== "" && onApply({ field: "title", negated, text: trimmed });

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

      <Input value={text} onChange={(event) => setText(event.target.value)} aria-label="Title contains" />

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
