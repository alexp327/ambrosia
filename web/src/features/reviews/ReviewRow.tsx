import { InboxIcon } from "lucide-react";
import type { Review } from "../../lib/api";
import { ProjectSummary, rowClass, rowTitleClass } from "../projects/ProjectRow";
import { releaseYear } from "./format";
import { Score } from "./RatingNumeral";
import { ReviewLink } from "./ReviewLink";

/**
 * One row of the list, made recognisable at a glance: cover, title, artist,
 * type, year and rating, marked when the Project is Owned Physically or In
 * Backlog. The In Backlog icon is the Backlog section's, since that's where
 * the Project is listed.
 *
 * A sorted list passes the field it's sorted on as `detail`, when the row
 * doesn't already show it, so the order makes sense. The title is a heading a
 * level below whatever heads the list.
 */
export function ReviewRow({
  review,
  detail,
  heading: Heading,
}: {
  review: Review;
  detail?: string;
  heading: "h2" | "h3";
}) {
  const { project } = review;

  return (
    <ReviewLink review={review} className={rowClass}>
      {(id) => (
        <>
          <ProjectSummary project={project} detail={detail}>
            <Heading id={id.title} className={rowTitleClass}>
              {project.title}
            </Heading>
            <p id={id.artist}>{project.artist}</p>
            <p>
              {[project.type, releaseYear(project.firstReleaseDate)].filter(Boolean).join(" · ")}
              {review.ownedPhysically && (
                <>
                  {" · "}
                  <span id={id.owned} role="img" aria-label="Owned physically">
                    Owned
                  </span>
                </>
              )}
              {review.inBacklog && (
                <>
                  {" · "}
                  <InboxIcon id={id.backlog} role="img" aria-label="In Backlog" className="inline size-4 align-[-0.2em]" />
                </>
              )}
            </p>
          </ProjectSummary>
          <Score id={id.rating} rating={review.rating} className="min-w-9 text-right" />
        </>
      )}
    </ReviewLink>
  );
}
