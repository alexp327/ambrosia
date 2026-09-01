import { useEffect, useState } from "react";
import { Link, useNavigate } from "react-router";
import { AlreadyReviewedError, createReview, fetchProjects, type Project } from "../api";
import { releaseYear } from "./format";
import { ReviewForm } from "./ReviewForm";
import { emptyReview } from "./values";

/**
 * Pick a Project, fill in the Review, save, and land back in a list that
 * already contains it.
 *
 * The chooser reads Projects already in the database, because this spec cannot
 * create one from user input: a MusicBrainz identifier is mandatory (ADR-0001).
 * The next spec replaces where the chooser's options come from, not the screen.
 */
export function NewReview() {
  const navigate = useNavigate();
  const [projects, setProjects] = useState<Project[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [chosen, setChosen] = useState<Project | null>(null);
  const [filter, setFilter] = useState("");

  useEffect(() => {
    const controller = new AbortController();
    fetchProjects(controller.signal)
      .then(setProjects)
      .catch((cause: unknown) => {
        if (controller.signal.aborted) return;
        setError(cause instanceof Error ? cause.message : String(cause));
      });
    return () => controller.abort();
  }, []);

  if (error !== null) return <p role="alert">Could not load projects: {error}</p>;
  if (projects === null) return <p>Loading…</p>;

  if (chosen !== null) {
    return (
      <article>
        <button type="button" className="link" onClick={() => setChosen(null)}>
          ← Pick something else
        </button>
        <h1>{chosen.title}</h1>
        <p className="detail-artist">{chosen.artistCredit}</p>
        <ReviewForm
          initial={emptyReview()}
          submitLabel="Save review"
          onSubmit={async (values) => {
            try {
              await createReview(chosen.id, values);
              // Back to the list, which refetches and so already contains it.
              await navigate("/");
            } catch (cause: unknown) {
              // Already reviewed: take them to the Review they wrote before,
              // which is the one they meant to revise.
              if (cause instanceof AlreadyReviewedError) {
                await navigate(`/reviews/${cause.existingReviewId}`);
                return;
              }
              throw cause;
            }
          }}
        />
      </article>
    );
  }

  const matching = projects.filter(({ artistCredit, title }) =>
    `${artistCredit} ${title}`.toLowerCase().includes(filter.trim().toLowerCase()),
  );

  return (
    <>
      <Link to="/">← All reviews</Link>
      <h1>New review</h1>
      <input
        className="filter-box"
        type="search"
        value={filter}
        onChange={(event) => setFilter(event.target.value)}
        placeholder="Find a project"
        aria-label="Find a project"
      />
      {projects.length === 0 && <p>No projects to review yet.</p>}
      <ul className="review-list">
        {matching.map((project) => (
          <li key={project.id}>
            <button type="button" className="chooser-row" onClick={() => setChosen(project)}>
              <span className="review-row-title">{project.title}</span>
              <span className="review-row-artist">
                {[project.artistCredit, project.type, releaseYear(project.firstReleaseDate)]
                  .filter(Boolean)
                  .join(" · ")}
              </span>
            </button>
          </li>
        ))}
      </ul>
    </>
  );
}
