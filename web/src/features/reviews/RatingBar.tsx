import { cn } from "@/lib/utils";
import { ratings } from "./view";

/**
 * A rating as ten segments, filled up to it. It is decoration, hidden from
 * assistive technology: the rating is always said beside it, by the slider on
 * the form or the numeral on a Review.
 *
 * It fills whatever holds it, one equal slice per segment, so a slider's thumb
 * at a rating sits exactly over that rating's segment.
 */
export function RatingBar({ rating, segmentClassName }: { rating: number; segmentClassName?: string }) {
  return (
    <div className="flex size-full items-center" aria-hidden="true">
      {ratings.map((segment) => (
        <div key={segment} className="flex-1 px-0.5">
          <div
            className={cn(
              "h-3 rounded-sm transition-colors motion-reduce:transition-none",
              segment <= rating ? "bg-primary" : "bg-secondary",
              segmentClassName,
            )}
          />
        </div>
      ))}
    </div>
  );
}
