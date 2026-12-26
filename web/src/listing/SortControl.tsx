import { useState } from "react";
import { ArrowDownWideNarrowIcon, ArrowUpNarrowWideIcon } from "lucide-react";
import { Button } from "@/components/ui/button";
import { ToggleGroup, ToggleGroupItem } from "@/components/ui/toggle-group";
import { ControlSheet } from "./ControlSheet";
import { sortBy, sortKeyOf, sortLabel, type Sort, type Vocabulary } from "./view";

/**
 * The list's one sort: a key, then which end of it comes first. Unlike a
 * chip's editor there is no Apply: a sort is one tap to change and one to
 * change back, so each tap reorders the list straight away, and the sheet
 * stays open for the direction after the key.
 */
export function SortControl<K extends string, Row>({
  list,
  sort,
  onChange,
}: {
  list: Vocabulary<K, Row>;
  sort: Sort<K>;
  onChange: (sort: Sort<K>) => void;
}) {
  const [open, setOpen] = useState(false);
  const active = sortKeyOf(list, sort);
  const direction = sort.descending ? active.descending : active.ascending;
  const Icon = sort.descending ? ArrowDownWideNarrowIcon : ArrowUpNarrowWideIcon;

  return (
    <ControlSheet
      title="Sort by"
      open={open}
      onOpenChange={setOpen}
      trigger={
        <Button
          type="button"
          variant="chip"
          size="chip"
          // Gives way before the controls beside it do: some keys have long names.
          className="min-w-0 shrink"
          aria-label={`Sort: ${active.label}, ${direction.toLowerCase()}`}
        >
          <Icon aria-hidden="true" />
          <span className="truncate">{sortLabel(list, sort)}</span>
        </Button>
      }
    >
      <div className="flex flex-col gap-4">
        <ToggleGroup
          type="single"
          aria-label="Sort by"
          value={sort.key}
          // Tapping the chosen key again would clear it; the list is always sorted by something.
          onValueChange={(value) => value !== "" && onChange(sortBy(list, value as K))}
        >
          {list.sorts.map(({ key, label }) => (
            <ToggleGroupItem key={key} value={key}>
              {label}
            </ToggleGroupItem>
          ))}
        </ToggleGroup>
        <ToggleGroup
          type="single"
          aria-label="Direction"
          value={sort.descending ? "descending" : "ascending"}
          onValueChange={(value) => value !== "" && onChange({ ...sort, descending: value === "descending" })}
        >
          <ToggleGroupItem value="descending">{active.descending}</ToggleGroupItem>
          <ToggleGroupItem value="ascending">{active.ascending}</ToggleGroupItem>
        </ToggleGroup>
      </div>
    </ControlSheet>
  );
}
