import { useState } from "react";
import { PlusIcon, XIcon } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Switch } from "@/components/ui/switch";
import { cn } from "@/lib/utils";
import { ControlSheet } from "./ControlSheet";
import { RatingEditor } from "./RatingEditor";
import { TextEditor } from "./TextEditor";
import { chipLabel, fieldLabel, type Chip } from "./view";

/** Every field a chip can be added for, in the order "+ Filter" offers them. */
const fields: readonly Chip["field"][] = ["artist", "rating", "recommender"];

/**
 * "+ Filter" and the chips it has added, in one row that scrolls sideways on a
 * phone rather than pushing the list down. A chip opens its editor when
 * tapped; its switch turns it off without losing it, and its cross removes it.
 * One chip per field, on or off, so "+ Filter" only offers the fields without
 * one.
 */
export function FilterChips({
  chips,
  onChange,
}: {
  chips: Chip[];
  onChange: (chips: Chip[]) => void;
}) {
  const replace = (chip: Chip) =>
    onChange(chips.map((existing) => (existing.field === chip.field ? chip : existing)));
  const add = (chip: Chip) => onChange([...chips, chip]);
  const remove = (chip: Chip) => onChange(chips.filter((existing) => existing.field !== chip.field));

  const unused = fields.filter((field) => !chips.some((chip) => chip.field === field));

  return (
    <div className="-ml-4 flex min-w-0 flex-1 items-center gap-2 overflow-x-auto pb-1 pl-4">
      {chips.map((chip) => (
        <div
          key={chip.field}
          className={cn(
            "flex shrink-0 items-center rounded-full border border-border pl-2",
            chip.off && "border-dashed text-muted-foreground",
          )}
        >
          <Switch
            checked={!chip.off}
            onCheckedChange={(on) => replace({ ...chip, off: !on })}
            aria-label={chipLabel(chip)}
          />
          <EditChip chip={chip} onApply={replace} onRemove={() => remove(chip)} />
          <Button
            type="button"
            variant="ghost"
            size="sm"
            className="rounded-full"
            aria-label={`Remove ${chipLabel(chip)}`}
            onClick={() => remove(chip)}
          >
            <XIcon aria-hidden="true" />
          </Button>
        </div>
      ))}
      {unused.length > 0 && <AddChip fields={unused} onAdd={add} />}
      {chips.length > 0 && (
        <Button
          type="button"
          variant="link"
          size="sm"
          className="shrink-0"
          onClick={() => onChange([])}
        >
          Clear filters
        </Button>
      )}
    </div>
  );
}

function EditChip({
  chip,
  onApply,
  onRemove,
}: {
  chip: Chip;
  onApply: (chip: Chip) => void;
  onRemove: () => void;
}) {
  const [open, setOpen] = useState(false);

  return (
    <ControlSheet
      title={fieldLabel(chip.field)}
      open={open}
      onOpenChange={setOpen}
      trigger={
        <Button type="button" variant="ghost" size="sm" className="rounded-full">
          {chipLabel(chip)}
        </Button>
      }
    >
      <Editor
        field={chip.field}
        initial={chip}
        onApply={(edited) => {
          // An edit changes what the chip matches, not whether it's on.
          onApply({ ...edited, off: chip.off });
          setOpen(false);
        }}
        onRemove={() => {
          onRemove();
          setOpen(false);
        }}
      />
    </ControlSheet>
  );
}

/** The editor for a chip's field, editing that chip or, with none, a new one. */
function Editor({
  field,
  initial,
  onApply,
  onRemove,
}: {
  field: Chip["field"];
  initial: Chip | null;
  onApply: (chip: Chip) => void;
  onRemove?: () => void;
}) {
  if (field === "rating") {
    return (
      <RatingEditor
        initial={initial?.field === "rating" ? initial : null}
        onApply={onApply}
        onRemove={onRemove}
      />
    );
  }
  return (
    <TextEditor
      field={field}
      initial={initial !== null && initial.field === field ? initial : null}
      onApply={onApply}
      onRemove={onRemove}
    />
  );
}

/**
 * Picks the field first, then edits a new chip for it. The field list is a
 * step of its own so that every field slots in without the trigger changing.
 */
function AddChip({
  fields: offered,
  onAdd,
}: {
  fields: readonly Chip["field"][];
  onAdd: (chip: Chip) => void;
}) {
  const [open, setOpen] = useState(false);
  const [field, setField] = useState<Chip["field"] | null>(null);

  const openChange = (next: boolean) => {
    setOpen(next);
    if (!next) setField(null);
  };

  return (
    <ControlSheet
      title={field === null ? "Filter by" : fieldLabel(field)}
      open={open}
      onOpenChange={openChange}
      trigger={
        <Button type="button" variant="outline" size="sm" className="shrink-0 rounded-full">
          <PlusIcon aria-hidden="true" />
          Filter
        </Button>
      }
    >
      {field === null ? (
        <ul className="m-0 flex list-none flex-col gap-1 p-0">
          {offered.map((field) => (
            <li key={field}>
              <Button
                type="button"
                variant="ghost"
                className="w-full justify-start"
                onClick={() => setField(field)}
              >
                {fieldLabel(field)}
              </Button>
            </li>
          ))}
        </ul>
      ) : (
        <Editor
          field={field}
          initial={null}
          onApply={(chip) => {
            onAdd(chip);
            openChange(false);
          }}
        />
      )}
    </ControlSheet>
  );
}
