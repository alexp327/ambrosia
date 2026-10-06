import { useState, type ReactNode } from "react";
import { PlusIcon, XIcon } from "lucide-react";
import { Button } from "@/components/ui/button";
import {
  Drawer,
  DrawerContent,
  DrawerHeader,
  DrawerTitle,
  DrawerTrigger,
} from "@/components/ui/drawer";
import { Popover, PopoverContent, PopoverTrigger } from "@/components/ui/popover";
import { RatingEditor } from "./RatingEditor";
import { useIsDesktop } from "./useIsDesktop";
import { chipLabel, type Chip, type ListView } from "./view";

/** Every field a chip can be added for, in the order "+ Filter" offers them. */
const fields = [{ field: "rating", label: "Rating" }] as const;

const labelOf = (field: Chip["field"]) => fields.find((offered) => offered.field === field)!.label;

/**
 * "+ Filter" and the chips it has added, in one row that scrolls sideways on a
 * phone rather than pushing the list down. A chip opens its editor when
 * tapped; its cross removes it. One chip per field, so "+ Filter" only offers
 * the fields without one.
 */
export function FilterChips({
  view,
  onChange,
}: {
  view: ListView;
  onChange: (view: ListView) => void;
}) {
  const replace = (chip: Chip) =>
    onChange({ chips: view.chips.map((existing) => (existing.field === chip.field ? chip : existing)) });
  const add = (chip: Chip) => onChange({ chips: [...view.chips, chip] });
  const remove = (chip: Chip) =>
    onChange({ chips: view.chips.filter((existing) => existing.field !== chip.field) });

  const unused = fields.filter(({ field }) => !view.chips.some((chip) => chip.field === field));

  return (
    <div className="-mx-4 mb-3 flex items-center gap-2 overflow-x-auto px-4 pb-1">
      {view.chips.map((chip) => (
        <div key={chip.field} className="flex shrink-0 items-center rounded-full border border-border">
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
      {view.chips.length > 0 && (
        <Button
          type="button"
          variant="link"
          size="sm"
          className="shrink-0"
          onClick={() => onChange({ chips: [] })}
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
    <ChipSheet
      title={labelOf(chip.field)}
      open={open}
      onOpenChange={setOpen}
      trigger={
        <Button type="button" variant="ghost" size="sm" className="rounded-full">
          {chipLabel(chip)}
        </Button>
      }
    >
      <RatingEditor
        initial={chip}
        onApply={(edited) => {
          onApply(edited);
          setOpen(false);
        }}
        onRemove={() => {
          onRemove();
          setOpen(false);
        }}
      />
    </ChipSheet>
  );
}

/**
 * Picks the field first, then edits a new chip for it. The field list is a
 * step of its own so that more fields slot in beside Rating without the
 * trigger changing.
 */
function AddChip({
  fields: offered,
  onAdd,
}: {
  fields: readonly (typeof fields)[number][];
  onAdd: (chip: Chip) => void;
}) {
  const [open, setOpen] = useState(false);
  const [field, setField] = useState<Chip["field"] | null>(null);

  const openChange = (next: boolean) => {
    setOpen(next);
    if (!next) setField(null);
  };

  return (
    <ChipSheet
      title={field === null ? "Filter by" : labelOf(field)}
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
          {offered.map(({ field, label }) => (
            <li key={field}>
              <Button
                type="button"
                variant="ghost"
                className="w-full justify-start"
                onClick={() => setField(field)}
              >
                {label}
              </Button>
            </li>
          ))}
        </ul>
      ) : (
        <RatingEditor
          initial={null}
          onApply={(chip) => {
            onAdd(chip);
            openChange(false);
          }}
        />
      )}
    </ChipSheet>
  );
}

/**
 * A bottom sheet on a phone, where a thumb reaches it, and a popover on a
 * desktop, where the list it narrows stays in view.
 */
function ChipSheet({
  title,
  open,
  onOpenChange,
  trigger,
  children,
}: {
  title: string;
  open: boolean;
  onOpenChange: (open: boolean) => void;
  trigger: ReactNode;
  children: ReactNode;
}) {
  const desktop = useIsDesktop();

  if (desktop) {
    return (
      <Popover open={open} onOpenChange={onOpenChange}>
        <PopoverTrigger asChild>{trigger}</PopoverTrigger>
        <PopoverContent align="start" className="w-80" aria-label={title}>
          <h2 className="m-0 mb-3 text-sm font-semibold">{title}</h2>
          {children}
        </PopoverContent>
      </Popover>
    );
  }

  return (
    <Drawer open={open} onOpenChange={onOpenChange}>
      <DrawerTrigger asChild>{trigger}</DrawerTrigger>
      <DrawerContent>
        <DrawerHeader>
          <DrawerTitle>{title}</DrawerTitle>
        </DrawerHeader>
        <div className="px-4 pb-6">{children}</div>
      </DrawerContent>
    </Drawer>
  );
}
