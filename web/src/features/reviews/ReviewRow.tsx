import { useId } from "react";
import { DiscAlbumIcon, InboxIcon } from "lucide-react";
import { Link } from "react-router";
import { Badge } from "@/components/ui/badge";
import type { Origin } from "../../chrome/tabs";
import type { Review } from "../../lib/api";
import { CoverArt } from "../projects/CoverArt";
import { releaseYear } from "./format";

/**
 * One row of the list, made recognisable at a glance: cover art, artist,
 * title, year, rating, the Project's type as a badge, and an icon each for
 * Owned Physically and In Backlog when they're so. The In Backlog icon is the
 * Backlog tab's, since that's where the Project is listed.
 *
 * The whole row is the link to the Review. Named from all of its text, it
 * would open with the art's alt text and wade through the type and year, so it
 * is named from the three parts a reader picks a row by, plus whichever flags
 * it is marked with: "Illmatic Nas 7/10 Owned physically".
 *
 * A screen listing Reviews under a tab other than Reviews passes its origin, so
 * that tab stays lit on the Review it opens. A sorted list passes the field
 * it's sorted on as `detail`, when the row doesn't already show it, so the
 * order makes sense.
 */
export function ReviewRow({
  review,
  origin,
  detail,
}: {
  review: Review;
  origin?: Origin;
  detail?: string;
}) {
  const { project } = review;
  const year = releaseYear(project.firstReleaseDate);
  const id = useId();

  return (
    <Link
      className="flex items-center gap-3 rounded-sm py-3 no-underline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring"
      to={`/reviews/${review.id}`}
      state={origin}
      aria-labelledby={[
        `${id}-title`,
        `${id}-artist`,
        `${id}-rating`,
        ...(review.ownedPhysically ? [`${id}-owned`] : []),
        ...(review.inBacklog ? [`${id}-backlog`] : []),
      ].join(" ")}
    >
      <CoverArt url={project.coverArtUrl} title={project.title} />
      {/* Long titles truncate rather than pushing the rating off a narrow screen. */}
      <div className="min-w-0 *:truncate">
        <p id={`${id}-artist`} className="m-0 text-sm text-muted-foreground">
          {project.artist}
        </p>
        <h2 id={`${id}-title`} className="font-display text-2xl leading-tight tracking-wide">
          {project.title}
        </h2>
        <p className="m-0 flex items-center gap-2 text-sm text-muted-foreground">
          {project.type !== null && <Badge variant="secondary">{project.type}</Badge>}
          {year}
          {review.ownedPhysically && <DiscAlbumIcon id={`${id}-owned`} role="img" aria-label="Owned physically" className="size-4" />}
          {review.inBacklog && <InboxIcon id={`${id}-backlog`} role="img" aria-label="In Backlog" className="size-4" />}
        </p>
        {detail !== undefined && <p className="m-0 text-sm text-muted-foreground">{detail}</p>}
      </div>
      <p id={`${id}-rating`} className="m-0 ml-auto pl-3 font-display text-3xl tracking-wide tabular-nums">
        {review.rating}
        <span className="text-base text-muted-foreground">/10</span>
      </p>
    </Link>
  );
}
