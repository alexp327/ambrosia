import { useState } from "react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { ToggleGroup, ToggleGroupItem } from "@/components/ui/toggle-group";
import { usePickerValues } from "./queries";
import { fieldLabel, none, noneLabel, type TextChip, type TextField } from "./view";

/**
 * An Artist, Recommender or Type chip's contents: is or is not, then any number of
 * the values the reviewer has actually entered, OR'd. The values come from
 * every Review rather than the filtered list, so another chip never hides
 * one. Recommender also offers "none", for the Reviews where it was left
 * blank.
 *
 * Toggle items can't carry an empty value, so each is keyed by its position
 * in the options rather than the value itself.
 */
export function TextEditor({
  field,
  initial,
  onApply,
  onRemove,
}: {
  field: TextField;
  initial: TextChip | null;
  onApply: (chip: TextChip) => void;
  onRemove?: () => void;
}) {
  const { data, error } = usePickerValues();
  const [negated, setNegated] = useState(initial?.negated ?? false);
  const [values, setValues] = useState(initial?.values ?? []);
  const [find, setFind] = useState("");

  const entered =
    data === undefined ? [] : { artist: data.artists, recommender: data.recommenders, type: data.types }[field];
  // A bookmarked value nobody has any more is still shown, so it can be unpicked.
  const options = [
    ...(field === "recommender" ? [none] : []),
    ...values.filter((value) => value !== none && !entered.includes(value)),
    ...entered,
  ];
  const shown = options
    .map((value, index) => ({ value, key: String(index) }))
    .filter(({ value }) => value === none || value.toLowerCase().includes(find.trim().toLowerCase()));

  return (
    <div className="flex flex-col gap-4">
      <ToggleGroup
        type="single"
        variant="outline"
        aria-label="Match"
        value={negated ? "isNot" : "is"}
        // Tapping the chosen item again would clear it; a chip is always one or the other.
        onValueChange={(value) => value !== "" && setNegated(value === "isNot")}
      >
        <ToggleGroupItem value="is">is</ToggleGroupItem>
        <ToggleGroupItem value="isNot">is not</ToggleGroupItem>
      </ToggleGroup>

      <Input
        type="search"
        value={find}
        onChange={(event) => setFind(event.target.value)}
        placeholder={`Find ${fieldLabel(field).toLowerCase()}`}
        aria-label={`Find ${fieldLabel(field).toLowerCase()}`}
      />

      {error !== null ? (
        <p className="m-0 text-sm text-destructive">Could not load the {fieldLabel(field).toLowerCase()}s.</p>
      ) : (
        <ToggleGroup
          type="multiple"
          variant="outline"
          aria-label={`${fieldLabel(field)}s`}
          orientation="vertical"
          className="max-h-64 w-full flex-col flex-nowrap items-stretch overflow-y-auto"
          value={shown.filter(({ value }) => values.includes(value)).map(({ key }) => key)}
          onValueChange={(keys) => {
            // Only the shown options can change; a picked one hidden by Find stays picked.
            const hidden = values.filter((value) => !shown.some((option) => option.value === value));
            const picked = shown.filter(({ key }) => keys.includes(key)).map(({ value }) => value);
            setValues(options.filter((value) => hidden.includes(value) || picked.includes(value)));
          }}
        >
          {shown.map(({ value, key }) => (
            <ToggleGroupItem key={key} value={key} className="shrink-0 justify-start">
              <span className="truncate">{value === none ? noneLabel : value}</span>
            </ToggleGroupItem>
          ))}
        </ToggleGroup>
      )}

      <div className="flex justify-end gap-2">
        {onRemove !== undefined && (
          <Button type="button" variant="ghost" onClick={onRemove}>
            Remove
          </Button>
        )}
        <Button type="button" disabled={values.length === 0} onClick={() => onApply({ field, negated, values })}>
          Apply
        </Button>
      </div>
    </div>
  );
}
