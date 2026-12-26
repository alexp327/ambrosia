import { useEffect, useRef, useState } from "react";
import { PlusIcon, XIcon } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Switch } from "@/components/ui/switch";
import { cn } from "@/lib/utils";
import { ControlSheet } from "./ControlSheet";
import { FlagEditor } from "./FlagEditor";
import { DatesEditor, YearsEditor } from "./RangeEditor";
import { ScaleEditor } from "./ScaleEditor";
import { TextEditor, type TextOptions } from "./TextEditor";
import { ContainsEditor } from "./ContainsEditor";
import {
  chipLabel,
  fieldOf,
  type Chip,
  type ContainsChip,
  type DatesChip,
  type FlagChip,
  type ScaleChip,
  type TextChip,
  type Vocabulary,
  type YearsChip,
} from "./view";

/** What the chips need of a list: its fields, and the values its text fields have been given. */
type Fields = Pick<Vocabulary, "fields"> & { useTextOptions: () => TextOptions };

/**
 * The filters a list has, in one row that scrolls sideways on a phone rather
 * than pushing the list down. An edge fades out while there is more of the row
 * past it, so a chip cut off reads as one to scroll to rather than as the end
 * of the row. A chip opens its editor when tapped; its switch turns it off
 * without losing it, and its cross removes it.
 */
export function FilterChips({
  list,
  chips,
  onChange,
}: {
  list: Fields;
  chips: Chip[];
  onChange: (chips: Chip[]) => void;
}) {
  const replace = (chip: Chip) =>
    onChange(chips.map((existing) => (existing.field === chip.field ? chip : existing)));
  const remove = (chip: Chip) => onChange(chips.filter((existing) => existing.field !== chip.field));
  const { row, before, after } = useOverflow(chips);

  return (
    <div
      ref={row}
      // Out to the screen's edges, so a chip scrolls off the screen rather
      // than off the column, and the fades sit in the margin. The same above and
      // below, where the row would otherwise cut off a focus ring.
      className={cn(
        "-mx-4 -my-1 flex items-center gap-2 overflow-x-auto scroll-px-8 px-4 py-1 md:-mx-10 md:px-10",
        before && "mask-l-from-[calc(100%-2rem)]",
        after && "mask-r-from-[calc(100%-2rem)]",
      )}
      // A browser leaves a control where it is while any sliver of it shows, so
      // the keyboard could land on one past the edge. Not on a press, which
      // would move the chip out from under it, nor from inside a chip's editor.
      onFocus={({ currentTarget, target }) => {
        if (currentTarget.contains(target) && target.matches(":focus-visible"))
          target.scrollIntoView({ block: "nearest", inline: "nearest" });
      }}
    >
      {chips.map((chip) => (
        <div
          key={chip.field}
          className={cn(
            "flex shrink-0 items-center rounded-chip bg-card pl-2.5",
            chip.off && "text-muted-foreground",
          )}
        >
          <Switch
            checked={!chip.off}
            onCheckedChange={(on) => replace({ ...chip, off: !on })}
            aria-label={chipLabel(list, chip)}
          />
          <EditChip list={list} chip={chip} onApply={replace} onRemove={() => remove(chip)} />
          <Button
            type="button"
            variant="chip"
            className="size-11 px-0"
            aria-label={`Remove ${chipLabel(list, chip)}`}
            onClick={() => remove(chip)}
          >
            <XIcon aria-hidden="true" />
          </Button>
        </div>
      ))}
      <Button
        type="button"
        variant="ghost"
        size="chip"
        className="shrink-0 text-sm"
        onClick={() => onChange([])}
      >
        Clear filters
      </Button>
    </div>
  );
}

function EditChip({
  list,
  chip,
  onApply,
  onRemove,
}: {
  list: Fields;
  chip: Chip;
  onApply: (chip: Chip) => void;
  onRemove: () => void;
}) {
  const [open, setOpen] = useState(false);

  return (
    <ControlSheet
      title={fieldOf(list, chip.field)!.label}
      open={open}
      onOpenChange={setOpen}
      trigger={
        <Button type="button" variant="chip" size="chip" className="max-w-72 px-2.5 text-inherit">
          <span className="truncate">{chipLabel(list, chip)}</span>
        </Button>
      }
    >
      <Editor
        list={list}
        name={chip.field}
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

/**
 * The editor for a field's kind, editing that field's chip or, with none, a
 * new one. The chip was read for this field, so it is of the field's kind.
 */
function Editor({
  list,
  name,
  initial,
  onApply,
  onRemove,
}: {
  list: Fields;
  name: string;
  initial: Chip | null;
  onApply: (chip: Chip) => void;
  onRemove?: () => void;
}) {
  const field = fieldOf(list, name)!;
  const common = { field: name, label: field.label, onApply, onRemove };
  switch (field.kind) {
    case "scale":
      return <ScaleEditor {...common} scale={field.values} initial={initial as ScaleChip | null} />;
    case "contains":
      return <ContainsEditor {...common} initial={initial as ContainsChip | null} />;
    case "years":
      return <YearsEditor {...common} initial={initial as YearsChip | null} />;
    case "dates":
      return <DatesEditor {...common} initial={initial as DatesChip | null} />;
    case "flag":
      return <FlagEditor {...common} initial={initial as FlagChip | null} />;
    case "text":
      return (
        <TextEditor
          {...common}
          emptyAllowed={field.emptyAllowed ?? false}
          useOptions={list.useTextOptions}
          initial={initial as TextChip | null}
        />
      );
  }
}

/**
 * "+ Filter": picks the field first, then edits a new chip for it. The field
 * list is a step of its own so that every field slots in without the trigger
 * changing. One chip per field, on or off, so it only offers the fields
 * without one, in the order the list declares them, and goes once each has.
 */
export function AddFilter({
  list,
  chips,
  onAdd,
}: {
  list: Fields;
  chips: Chip[];
  onAdd: (chip: Chip) => void;
}) {
  const offered = Object.keys(list.fields).filter((field) => !chips.some((chip) => chip.field === field));
  const [open, setOpen] = useState(false);
  const [field, setField] = useState<string | null>(null);

  const openChange = (next: boolean) => {
    setOpen(next);
    if (!next) setField(null);
  };

  if (offered.length === 0) return null;

  return (
    <ControlSheet
      title={field === null ? "Filter by" : fieldOf(list, field)!.label}
      open={open}
      onOpenChange={openChange}
      trigger={
        <Button type="button" variant="chip" size="chip">
          <PlusIcon aria-hidden="true" />
          Filter
        </Button>
      }
    >
      {field === null ? (
        <ul className="-mx-2 flex flex-col">
          {offered.map((field) => (
            <li key={field}>
              <Button
                type="button"
                variant="ghost"
                className="w-full justify-start rounded-chip px-2 text-base font-medium text-foreground"
                onClick={() => setField(field)}
              >
                {fieldOf(list, field)!.label}
              </Button>
            </li>
          ))}
        </ul>
      ) : (
        <Editor
          list={list}
          name={field}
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

/**
 * Whether the row runs on past its start or its end. Measured again on a
 * scroll, on a resize and when the chips change, which is everything that
 * moves either edge.
 */
function useOverflow(chips: Chip[]) {
  const row = useRef<HTMLDivElement>(null);
  const [overflow, setOverflow] = useState({ before: false, after: false });

  useEffect(() => {
    const element = row.current!;
    const measure = () => {
      const { scrollLeft, clientWidth, scrollWidth } = element;
      // A pixel's slack: scrollLeft is fractional on a high-density screen.
      const before = scrollLeft > 1;
      const after = scrollLeft + clientWidth < scrollWidth - 1;
      setOverflow((last) => (last.before === before && last.after === after ? last : { before, after }));
    };

    measure();
    element.addEventListener("scroll", measure, { passive: true });
    const resized = new ResizeObserver(measure);
    resized.observe(element);
    return () => {
      element.removeEventListener("scroll", measure);
      resized.disconnect();
    };
  }, [chips]);

  return { row, ...overflow };
}
