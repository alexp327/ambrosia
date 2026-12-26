import { useId, type ReactNode } from "react";
import { Link } from "react-router";
import type { Review } from "../../lib/api";

/** The ids a {@link ReviewLink}'s parts carry, so it can be named from them. */
type Parts = { title: string; artist: string; rating: string; owned: string; backlog: string };

/**
 * The whole of a row or a cover is the link to its Review. Named from all of
 * its text, it would open with the art's alt text and wade through the type
 * and year, so it is named from the three parts a reader picks one by, plus
 * whichever flags it is marked with: "Illmatic Nas 7/10 Owned physically".
 */
export function ReviewLink({
  review,
  className,
  children,
}: {
  review: Review;
  className: string;
  children: (parts: Parts) => ReactNode;
}) {
  const id = useId();
  const parts: Parts = {
    title: `${id}-title`,
    artist: `${id}-artist`,
    rating: `${id}-rating`,
    owned: `${id}-owned`,
    backlog: `${id}-backlog`,
  };

  return (
    <Link
      className={className}
      to={`/reviews/${review.id}`}
      aria-labelledby={[
        parts.title,
        parts.artist,
        parts.rating,
        ...(review.ownedPhysically ? [parts.owned] : []),
        ...(review.inBacklog ? [parts.backlog] : []),
      ].join(" ")}
    >
      {children(parts)}
    </Link>
  );
}
