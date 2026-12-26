import type { ReactNode } from "react";
import { AddFilter, FilterChips } from "./FilterChips";
import { SearchField } from "../components/SearchField";
import { SortControl } from "./SortControl";
import type { TextOptions } from "./TextEditor";
import { changeView, type ListView, type Vocabulary } from "./view";

/**
 * Everything that changes which rows a list shows and in what order: the
 * search, the sort, "+ Filter" and the filters it has added. The search has a
 * line of its own on a phone and shares one on a desktop; the filters always
 * have their own, so a long row of them scrolls without the rest.
 *
 * `children` are the list's own controls, at the end of the line.
 */
export function ListToolbar<K extends string, Row>({
  list,
  view,
  onChange,
  searchLabel,
  placeholder,
  children,
}: {
  list: Vocabulary<K, Row> & { useTextOptions: () => TextOptions };
  view: ListView<K>;
  onChange: (view: ListView<K>, replace?: boolean) => void;
  searchLabel: string;
  placeholder: string;
  children?: ReactNode;
}) {
  const { chips } = view;

  return (
    <div className="mb-3 flex flex-col gap-2.5 md:mb-5">
      <div className="flex flex-col gap-2.5 lg:flex-row">
        <SearchField
          className="lg:flex-1"
          inputClassName="lg:h-11"
          value={view.q ?? ""}
          onChange={(event) => onChange(changeView(view, { q: event.target.value }), true)}
          placeholder={placeholder}
          aria-label={searchLabel}
        />
        <div className="flex items-center gap-2 lg:gap-2.5">
          <SortControl list={list} sort={view.sort} onChange={(sort) => onChange(changeView(view, { sort }))} />
          <AddFilter
            list={list}
            chips={chips}
            onAdd={(chip) => onChange(changeView(view, { chips: [...chips, chip] }))}
          />
          {children !== undefined && <div className="ml-auto shrink-0">{children}</div>}
        </div>
      </div>
      {chips.length > 0 && (
        <FilterChips list={list} chips={chips} onChange={(chips) => onChange(changeView(view, { chips }))} />
      )}
    </div>
  );
}
