import { DiscAlbumIcon, InboxIcon } from "lucide-react";
import type { Review } from "../../lib/api";
import { CoverArt } from "../projects/CoverArt";
import { rowTitleClass } from "../projects/ProjectRow";
import { Score } from "./RatingNumeral";
import { ReviewLink } from "./ReviewLink";

/**
 * One Review in the grid of covers: what a row says, less the type and year,
 * under art as wide as its column. `detail` is as a row's.
 */
export function ReviewTile({ review, detail }: { review: Review; detail?: string }) {
  const { project } = review;

  return (
    <ReviewLink review={review} className="group grid grid-cols-[minmax(0,1fr)_auto] gap-x-2 rounded-xl">
      {(id) => (
        <>
          <CoverArt
            url={project.coverArtUrl}
            title={project.title}
            className="col-span-2 mb-2.5 rounded-xl transition-transform duration-200 motion-safe:group-hover:-translate-y-0.75 motion-reduce:transition-none"
          />
          <div className="text-sm leading-[1.45] text-muted-foreground">
            <h2 id={id.title} className={`truncate ${rowTitleClass}`}>
              {project.title}
            </h2>
            <p className="flex items-center gap-1.5">
              <span id={id.artist} className="truncate">
                {project.artist}
              </span>
              {review.ownedPhysically && (
                <DiscAlbumIcon id={id.owned} role="img" aria-label="Owned physically" className="size-4 shrink-0" />
              )}
              {review.inBacklog && (
                <InboxIcon id={id.backlog} role="img" aria-label="In Backlog" className="size-4 shrink-0" />
              )}
            </p>
            {detail !== undefined && <p className="truncate tabular-nums">{detail}</p>}
          </div>
          <Score id={id.rating} rating={review.rating} className="text-xl leading-[1.35]" />
        </>
      )}
    </ReviewLink>
  );
}
