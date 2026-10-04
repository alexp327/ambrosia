import { cn } from "@/lib/utils";
import { NEEDLE_SWEEP, RATINGS, needleAngle } from "./needle";

// The needle's pivot, low and centred on the face, and the scale's radius.
const PIVOT = { x: 100, y: 112 };
const SCALE_RADIUS = 80;

// Where the red zone starts, as on a real meter: the top of the scale.
const RED_ZONE = 8;

/** A point on the dial, `radius` out from the pivot along `angle` degrees. */
function at(angle: number, radius: number) {
  const radians = (angle * Math.PI) / 180;
  return {
    x: PIVOT.x + radius * Math.sin(radians),
    y: PIVOT.y - radius * Math.cos(radians),
  };
}

function arc(from: number, to: number, radius: number) {
  const start = at(from, radius);
  const end = at(to, radius);
  return `M ${start.x} ${start.y} A ${radius} ${radius} 0 0 1 ${end.x} ${end.y}`;
}

/**
 * A brass-bezelled analog VU meter whose needle points at a rating. It is
 * decoration, hidden from assistive technology: the rating is always said
 * beside it, by the preset keys on the form or the numeral on detail.
 *
 * The needle swings, overshooting a touch like a real movement, when the
 * rating changes. A reader who asked for less motion sees it jump straight
 * there instead.
 */
export function VuMeter({ rating, className }: { rating: number; className?: string }) {
  return (
    <div
      className={cn(
        "rounded-lg border-4 border-brass bg-cream p-1 shadow-[inset_0_2px_6px_rgb(0_0_0/0.35)]",
        className,
      )}
    >
      <svg viewBox="10 0 180 124" className="block w-full" aria-hidden="true">
        <path
          d={arc(-NEEDLE_SWEEP, NEEDLE_SWEEP, SCALE_RADIUS)}
          className="fill-none stroke-ink"
          strokeWidth={1.5}
        />
        <path
          d={arc(needleAngle(RED_ZONE), NEEDLE_SWEEP, SCALE_RADIUS - 3)}
          className="fill-none stroke-oxblood"
          strokeWidth={5}
        />
        {RATINGS.map((n) => {
          const angle = needleAngle(n);
          const red = n >= RED_ZONE;
          // Ticks and figures stand outside the scale, beyond the needle's
          // reach, so it never crosses a number.
          const inner = at(angle, SCALE_RADIUS);
          const outer = at(angle, SCALE_RADIUS + 6);
          const label = at(angle, SCALE_RADIUS + 17);
          return (
            <g key={n}>
              <line
                x1={inner.x}
                y1={inner.y}
                x2={outer.x}
                y2={outer.y}
                className={red ? "stroke-oxblood" : "stroke-ink"}
                strokeWidth={1.5}
              />
              <text
                x={label.x}
                y={label.y}
                textAnchor="middle"
                dominantBaseline="central"
                className={cn("font-display", red ? "fill-oxblood" : "fill-ink")}
                fontSize={14}
              >
                {n}
              </text>
            </g>
          );
        })}
        <text
          x={PIVOT.x}
          y={PIVOT.y - 30}
          textAnchor="middle"
          className="fill-ink font-display"
          fontSize={18}
          letterSpacing={2}
        >
          VU
        </text>
        <g
          className="transition-transform duration-700 ease-[cubic-bezier(0.34,1.4,0.64,1)] motion-reduce:transition-none"
          style={{
            transform: `rotate(${needleAngle(rating)}deg)`,
            transformOrigin: `${PIVOT.x}px ${PIVOT.y}px`,
          }}
        >
          <line
            x1={PIVOT.x}
            y1={PIVOT.y}
            x2={PIVOT.x}
            y2={PIVOT.y - SCALE_RADIUS - 4}
            className="stroke-ink"
            strokeWidth={2}
            strokeLinecap="round"
          />
        </g>
        <circle cx={PIVOT.x} cy={PIVOT.y} r={6} className="fill-brass stroke-walnut" />
      </svg>
    </div>
  );
}
