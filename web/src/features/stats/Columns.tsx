import type { MouseEvent } from "react";
import { Link, type To } from "react-router";
import { cn } from "@/lib/utils";

/**
 * One column: how many, and what is written under it. `name` is what a screen
 * reader says for it, "Rated 9: 20 reviews".
 */
export type Column = { key: number; label: string; name: string; count: number; to: To; best?: boolean };

/** More than a year of months has less than a finger's width each on a phone. */
const crowded = 12;

/** One function for every render, so it runs once, and doesn't undo the reader's own scrolling. */
function toEnd(scroller: HTMLElement | null) {
  if (scroller !== null) scroller.scrollLeft = scroller.scrollWidth;
}

/**
 * Counts as columns, each a link to what it counts. One with nothing in it is a
 * mark on the baseline and leads nowhere.
 *
 * Columns share the width, and may be narrower than 44px because they are tall
 * (docs/standards.md). Past the width three digits need they stop shrinking and
 * the chart scrolls inside itself, opening at its end, the latest.
 */
export function Columns({
  columns,
  labelledBy,
  onFollow,
}: {
  columns: Column[];
  labelledBy: string;
  onFollow?: (event: MouseEvent) => void;
}) {
  return (
    <div ref={toEnd} className="@container overflow-x-auto overflow-y-hidden">
      <ul
        aria-labelledby={labelledBy}
        className={cn(
          "flex h-49 text-center text-[0.8125rem] leading-5 tabular-nums",
          columns.length > crowded && "@max-md:text-[0.6875rem]",
        )}
      >
        {columns.map(({ key, label, name, count, to, best }) => (
          <li key={key} className="min-w-[1.4375rem] flex-1">
            {count === 0 ? (
              <div className={columnClass}>
                <span className="sr-only">{name}</span>
                <Bar label={label} height={0} className="bg-secondary" />
              </div>
            ) : (
              <Link
                to={to}
                onClick={onFollow}
                aria-label={name}
                // Inside the column, or the scroller would cut the ring off.
                className={cn(columnClass, "group rounded-md -outline-offset-2")}
              >
                <Bar
                  label={label}
                  count={count}
                  height={count / Math.max(...columns.map((column) => column.count))}
                  className={best ? "bg-primary group-hover:bg-primary-hover" : "bg-chart group-hover:bg-input"}
                />
              </Link>
            )}
          </li>
        ))}
      </ul>
    </div>
  );
}

const columnClass = "relative flex h-full flex-col px-0.5";

function Bar({
  label,
  count,
  height,
  className,
}: {
  label: string;
  count?: number;
  height: number;
  className: string;
}) {
  return (
    <>
      <span aria-hidden="true" className="h-5 font-medium">
        {count}
      </span>
      <span aria-hidden="true" className="flex flex-1 items-end">
        <span
          className={cn(
            "min-h-0.5 w-full rounded-t-sm transition-[height] duration-300 motion-reduce:transition-none",
            className,
          )}
          style={{ height: `${height * 100}%` }}
        />
      </span>
      <span aria-hidden="true" className="h-6.5 pt-1.5 text-muted-foreground">
        {label}
      </span>
    </>
  );
}
