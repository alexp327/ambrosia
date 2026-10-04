import type { Review } from "../../lib/api";
import { CoverArt } from "../projects/CoverArt";
import { releaseYear } from "./format";

/**
 * One row of the list, made recognisable at a glance: cover art, artist,
 * title, year, rating, and the Project's type as a single word.
 */
export function ReviewRow({ review }: { review: Review }) {
  const { project } = review;

  return (
    <article className="review-row">
      <CoverArt url={project.coverArtUrl} title={project.title} />
      <div className="review-row-text">
        <p className="review-row-artist">{project.artist}</p>
        <h2 className="review-row-title">{project.title}</h2>
        <p className="review-row-facts">
          {[project.type, releaseYear(project.firstReleaseDate)].filter(Boolean).join(" · ")}
        </p>
      </div>
      <p className="review-row-rating">
        {review.rating}
        <span className="review-row-rating-scale">/10</span>
      </p>
    </article>
  );
}

