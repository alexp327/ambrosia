import { cn } from "@/lib/utils";
import { RatingBar } from "./RatingBar";

/**
 * A rating as the big number that sits beside its bar. It always takes two
 * digits' room, so reaching 10 doesn't squeeze the bar. What it is out of is
 * read out rather than drawn: the ten segments beside it already show that.
 */
export function RatingNumeral({ rating }: { rating: number }) {
  return (
    <p className="min-w-[1.15em] text-[4.25rem] leading-[0.9] font-strong tracking-[-0.05em] text-primary tabular-nums">
      {rating}
      <span className="sr-only">/10</span>
    </p>
  );
}

/** The two together, as a page about one Review shows them. */
export function Rating({ rating }: { rating: number }) {
  return (
    <div className="my-7.5 flex items-center gap-4.5">
      <RatingNumeral rating={rating} />
      <div className="max-w-105 flex-1">
        <RatingBar rating={rating} />
      </div>
    </div>
  );
}

/** A rating in a list, orange for the best of them: a 9 or a 10. */
export function Score({ id, rating, className }: { id: string; rating: number; className?: string }) {
  return (
    <p
      id={id}
      className={cn("text-2xl font-strong tracking-tight tabular-nums", rating >= 9 && "text-primary", className)}
    >
      {rating}
      <span className="sr-only">/10</span>
    </p>
  );
}
