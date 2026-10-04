/** A rating as the big "7/10" that sits beside its level bar. */
export function RatingNumeral({ rating }: { rating: number }) {
  return (
    <p className="m-0 font-display text-7xl leading-none tracking-wide tabular-nums">
      {rating}
      <span className="text-3xl text-muted-foreground">/10</span>
    </p>
  );
}
