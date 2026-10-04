/**
 * A rating as the big "7/10" that sits beside its level bar. The number always
 * takes two digits' room, so reaching 10 doesn't squeeze the bar beside it.
 */
export function RatingNumeral({ rating }: { rating: number }) {
  return (
    <p className="m-0 font-display text-7xl leading-none tracking-wide tabular-nums">
      <span className="inline-block w-[2ch] text-right">{rating}</span>
      <span className="text-3xl text-muted-foreground">/10</span>
    </p>
  );
}
