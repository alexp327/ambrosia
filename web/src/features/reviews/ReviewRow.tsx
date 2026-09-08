import type { Review } from "../../lib/api";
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

/**
 * Cover art is fetched by a later spec, so most Projects have none yet, and a
 * URL that is present can still fail to load. Both cases fall back to a tile
 * of the same size, which keeps the rows aligned.
 */
function CoverArt({ url, title }: { url: string | null; title: string }) {
  if (url === null) return <div className="cover-art cover-art-missing" aria-hidden="true" />;

  return (
    <img
      className="cover-art"
      src={url}
      alt={`Cover art for ${title}`}
      loading="lazy"
      onError={(event) => {
        event.currentTarget.classList.add("cover-art-missing");
        event.currentTarget.removeAttribute("src");
      }}
    />
  );
}

