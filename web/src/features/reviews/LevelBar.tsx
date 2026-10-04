import type { ReactNode } from "react";
import { cn } from "@/lib/utils";
import { RATINGS, segmentColour, type SegmentColour } from "./level";

// Spelled out in full so Tailwind finds every class.
const LIT: Record<SegmentColour, string> = {
  green: "bg-led-green shadow-[0_0_6px_var(--color-led-green)]",
  yellow: "bg-led-yellow shadow-[0_0_6px_var(--color-led-yellow)]",
  red: "bg-led-red shadow-[0_0_6px_var(--color-led-red)]",
};
const UNLIT: Record<SegmentColour, string> = {
  green: "bg-led-green/15",
  yellow: "bg-led-yellow/15",
  red: "bg-led-red/15",
};

/**
 * A rating as a mixer's level bar: ten segments from the bottom, lit up to the
 * rating. It is decoration, hidden from assistive technology: the rating is
 * always said beside it, by the slider on the form or the numeral on detail.
 *
 * It fills whatever holds it, one equal slice per segment, so a slider's thumb
 * at a rating sits exactly over that rating's segment.
 */
export function LevelBar({ level }: { level: number }) {
  return (
    <div className="flex size-full flex-col-reverse" aria-hidden="true">
      {RATINGS.map((segment) => (
        <div key={segment} className="flex-1 py-0.5">
          <div
            className={cn(
              "size-full rounded-[2px] transition-colors motion-reduce:transition-none",
              (segment <= level ? LIT : UNLIT)[segmentColour(segment)],
            )}
          />
        </div>
      ))}
    </div>
  );
}

/** The dark recessed panel a level bar is mounted in, like a mixer strip's. */
export function LevelWell({ className, children }: { className?: string; children: ReactNode }) {
  return (
    <div
      className={cn(
        "shrink-0 rounded-md border border-walnut bg-black/50 p-1.5 shadow-[inset_0_2px_6px_rgb(0_0_0/0.6)]",
        className,
      )}
    >
      {children}
    </div>
  );
}
