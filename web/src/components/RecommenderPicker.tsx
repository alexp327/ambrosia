import { useId } from "react";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { ToggleGroup, ToggleGroupItem } from "@/components/ui/toggle-group";

/**
 * Free text, with the Recommenders already written offered underneath and
 * narrowed by what's typed, so a name is picked rather than spelled again. The
 * Review form, the Backlog modal and a Backlog entry's page all use it, each
 * passing the picker values' Recommenders — Reviews' and Backlog entries'
 * alike — so a name offered in one is offered in all.
 */
export function RecommenderPicker({
  value,
  onChange,
  suggestions,
}: {
  value: string;
  onChange: (value: string) => void;
  suggestions: readonly string[];
}) {
  const id = useId();
  const typed = value.trim().toLowerCase();
  const offered = suggestions.filter((name) => name.toLowerCase().includes(typed));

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
