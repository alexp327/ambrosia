import { useId } from "react";
import { Link } from "react-router";
import type { Stats } from "../../lib/api";
import type { Origin } from "../../chrome/tabs";
import { CoverArt } from "../projects/CoverArt";
import { Score } from "../reviews/RatingNumeral";

/** The best of the period as covers, each opening its Review. The Stats tab stays lit while it's open. */
export function TopRated({ reviews, labelledBy }: { reviews: Stats["topRated"]; labelledBy: string }) {
  return (
    <ul aria-labelledby={labelledBy} className="grid grid-cols-3 gap-x-3 gap-y-4 md:grid-cols-6 md:gap-4">
      {reviews.map((review) => (
        <li key={review.id} className="min-w-0">
          <Cover review={review} />
        </li>
      ))}
    </ul>
  );
}

function Cover({ review: { id, title, artist, coverArtUrl, rating } }: { review: Stats["topRated"][number] }) {
  const name = useId();

  return (
    <Link
      to={`/reviews/${id}`}
      state={{ from: "stats" } satisfies Origin}
      aria-labelledby={`${name}-title ${name}-artist ${name}-rating`}
      className="group block rounded-xl"
    >
      <CoverArt
        url={coverArtUrl}
        title={title}
        className="mb-2 rounded-xl transition-transform duration-200 motion-safe:group-hover:-translate-y-0.75 motion-reduce:transition-none"
      />
      <span className="flex justify-between gap-1.5 text-sm leading-[1.35]">
        <span id={`${name}-title`} className="truncate font-semibold">
          {title}
        </span>
        <Score id={`${name}-rating`} rating={rating} className="text-sm leading-[1.35] tracking-normal normal-nums" />
      </span>
      <span id={`${name}-artist`} className="block truncate text-[0.8125rem] leading-normal text-muted-foreground">
        {artist}
      </span>
    </Link>
  );
}
