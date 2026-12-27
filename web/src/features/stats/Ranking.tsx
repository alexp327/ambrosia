import { useId, useState } from "react";
import { Link, type To } from "react-router";
import { Button } from "@/components/ui/button";
import { oneDecimal, reviewCount } from "./view";

/** One row: who or when, how many Reviews, and what they average. */
export type Standing = { name: string; reviews: number; averageRating: number; to: To };

/** How many rows a ranking opens with. */
const shownAtFirst = 5;

const rowClass = "grid grid-cols-[minmax(0,1fr)_30%_1.75rem_2.5rem] items-center gap-2.5";

/**
 * One pattern for every ranking: the bar is how many, the number is the
 * average, and the row opens those Reviews. `whole` lists every row from the
 * start; the rest open with the first five. `note` stands under the rows, or in
 * place of them when there are none, to say why.
 */
export function Ranking({
  title,
  standings,
  note,
  whole = false,
}: {
  title: string;
  standings: Standing[];
  note: string;
  whole?: boolean;
}) {
  const id = useId();
  const [open, setOpen] = useState(false);
  const shown = whole || open ? standings : standings.slice(0, shownAtFirst);
  const most = Math.max(...standings.map(({ reviews }) => reviews));

  return (
    <section aria-labelledby={id} className="min-w-0">
      <div className={`${rowClass} mb-1 text-[0.8125rem] text-muted-foreground`}>
        <h3 id={id} className="text-lg leading-[1.3] font-semibold tracking-tight whitespace-nowrap text-foreground">
          {title}
        </h3>
        {standings.length > 0 && (
          // Every row says both in words.
          <>
            <span aria-hidden="true" className="col-span-2 text-right">
              Reviews
            </span>
            <span aria-hidden="true" className="text-right">
              Avg
            </span>
          </>
        )}
      </div>

      {shown.length > 0 && (
        <ul aria-labelledby={id} className="-mx-2">
          {shown.map(({ name, reviews, averageRating, to }) => (
            <li key={name}>
              <Link
                to={to}
                aria-label={`${name}, ${reviewCount(reviews)}, average ${oneDecimal(averageRating)}`}
                className={`${rowClass} min-h-11 rounded-chip px-2 text-[0.9375rem] tabular-nums hover:bg-card`}
              >
                <span className="truncate font-medium">{name}</span>
                <span className="h-2 rounded-xs bg-chart" style={{ width: `${(reviews / most) * 100}%` }} />
                <span className="text-right text-sm text-muted-foreground">{reviews}</span>
                <span className="text-right font-strong">{oneDecimal(averageRating)}</span>
              </Link>
            </li>
          ))}
        </ul>
      )}

      {note !== "" && <p className="pt-1.5 text-[0.8125rem] text-muted-foreground">{note}</p>}

      {!whole && standings.length > shownAtFirst && (
        <Button
          type="button"
          variant="ghost"
          size="chip"
          aria-expanded={open}
          // Its text, not its edge, lines up with the rows.
          className="-ml-3.5 rounded-chip text-sm font-medium"
          onClick={() => setOpen(!open)}
        >
          <span>
            {open ? "Show fewer" : `Show all ${standings.length}`}
            <span className="sr-only"> {title.toLowerCase()}</span>
          </span>
        </Button>
      )}
    </section>
  );
}
