import { useState } from "react";
import { CalendarIcon } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Calendar } from "@/components/ui/calendar";
import {
  Drawer,
  DrawerContent,
  DrawerHeader,
  DrawerTitle,
  DrawerTrigger,
} from "@/components/ui/drawer";
import { Popover, PopoverContent, PopoverTrigger } from "@/components/ui/popover";
import { fromIsoDate, linerNoteDate, localToday, toIsoDate } from "../lib/date";
import { useIsDesktop } from "../lib/useIsDesktop";

/**
 * A past date, picked from a calendar: in a bottom sheet on a phone, where a
 * thumb reaches it, and in a popover on a desktop, where a sheet would cover
 * the form it belongs to. Nothing after today can be picked — a Review is of a
 * listen that already happened.
 *
 * The trigger is named by the field's label and then the date, so a screen
 * reader hears both, and is only as wide as the date it shows.
 *
 * `optional` where no date is an answer, like a Date Recommended nobody
 * remembers: an empty value shows as "None", and the picker can clear it.
 */
export function DatePicker({
  id,
  label,
  value,
  onChange,
  optional = false,
}: {
  id: string;
  label: string;
  value: string;
  onChange: (value: string) => void;
  optional?: boolean;
}) {
  const [open, setOpen] = useState(false);
  const desktop = useIsDesktop();

  const pick = (date: string) => {
    onChange(date);
    setOpen(false);
  };

  const trigger = (
    <Button
      id={id}
      type="button"
      variant="outline"
      aria-labelledby={`${id}-label ${id}-value`}
      className="self-start text-base font-normal"
    >
      <CalendarIcon aria-hidden="true" className="text-muted-foreground" />
      <span id={`${id}-value`} className={value === "" ? "text-muted-foreground" : undefined}>
        {value === "" ? "None" : linerNoteDate(value)}
      </span>
    </Button>
  );

  const picker = <Picker value={value} onPick={pick} optional={optional} />;

  if (desktop) {
    return (
      <Popover open={open} onOpenChange={setOpen}>
        <PopoverTrigger asChild>{trigger}</PopoverTrigger>
        <PopoverContent align="start" className="w-auto p-0">
          {picker}
        </PopoverContent>
      </Popover>
    );
  }

  return (
    <Drawer open={open} onOpenChange={setOpen}>
      <DrawerTrigger asChild>{trigger}</DrawerTrigger>
      <DrawerContent>
        <DrawerHeader>
          <DrawerTitle>{label}</DrawerTitle>
        </DrawerHeader>
        {picker}
      </DrawerContent>
    </Drawer>
  );
}

/** Cells are tap-sized in the sheet; the popover has a pointer to aim with. */
function Picker({
  value,
  onPick,
  optional,
}: {
  value: string;
  onPick: (value: string) => void;
  optional: boolean;
}) {
  const today = fromIsoDate(localToday());
  // With nothing picked yet, the calendar opens on this month.
  const selected = value === "" ? undefined : fromIsoDate(value);
  return (
    <div className="mx-auto flex flex-col items-stretch gap-2 pb-4 md:pb-3">
      <Calendar
        mode="single"
        required
        selected={selected}
        defaultMonth={selected ?? today}
        onSelect={(date) => onPick(toIsoDate(date))}
        disabled={{ after: today }}
        className="bg-transparent [--cell-size:--spacing(11)] md:[--cell-size:--spacing(9)]"
      />
      <Button type="button" variant="ghost" className="mx-3" onClick={() => onPick(localToday())}>
        Today
      </Button>
      {optional && value !== "" && (
        <Button type="button" variant="ghost" className="mx-3" onClick={() => onPick("")}>
          Clear
        </Button>
      )}
    </div>
  );
}

