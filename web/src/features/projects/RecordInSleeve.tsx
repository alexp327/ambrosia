import { CoverArt } from "./CoverArt";

/**
 * Opening a Review is pulling the record: it slides half out of the sleeve
 * and turns a little before it settles. The sleeve is the ordinary cover art,
 * so it keeps its accessible name and falls back to the die-cut sleeve the
 * same way; the record behind it is decoration.
 *
 * A reader who asked for reduced motion gets the record already out and still.
 * The box is wide enough for the record once out, so nothing beside it moves
 * as it slides.
 */
export function RecordInSleeve({ url, title }: { url: string | null; title: string }) {
  return (
    <span className="relative block h-28 w-42 flex-none">
      <span
        className="absolute top-1 left-1 block size-26 translate-x-1/2 animate-pull-record motion-reduce:animate-none"
        aria-hidden="true"
      >
        <span
          className="grid size-full animate-spin-down place-items-center rounded-full bg-ink bg-[repeating-radial-gradient(circle,rgb(255_255_255/0.07)_0_1px,transparent_1px_3px)] shadow-md ring-1 ring-black motion-reduce:animate-none"
        >
          {/* The label, with a printed line off-centre so the turning shows. */}
          <span className="relative grid size-2/5 place-items-center rounded-full bg-oxblood">
            <span className="absolute top-1.5 h-0.5 w-1/2 rounded-full bg-cream/70" />
            <span className="size-1.5 rounded-full bg-ink" />
          </span>
        </span>
      </span>
      {/* After the record, so the sleeve is in front of it. Backed, because a
          loading skeleton pulses and the record would show through it. */}
      <span className="absolute inset-y-0 left-0 rounded-sm bg-background">
        <CoverArt url={url} title={title} large />
      </span>
    </span>
  );
}
