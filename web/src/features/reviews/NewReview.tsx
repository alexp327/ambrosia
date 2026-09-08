import { useState } from "react";
import { Link, useNavigate } from "react-router";
import { useProjects } from "../projects/queries";
import type { Project } from "../../lib/api";
import { AlreadyReviewedError } from "../../lib/problem";
import { releaseYear } from "./format";
import { matchesText } from "../../lib/matches";
import { useCreateReview } from "./queries";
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
  const { data: projects, error } = useProjects();
  const create = useCreateReview();
  const [chosen, setChosen] = useState<Project | null>(null);
  const [filter, setFilter] = useState("");

  if (error !== null) return <p role="alert">Could not load projects: {error.message}</p>;
  if (projects === undefined) return <p>Loading…</p>;

  if (chosen !== null) {
    return (
      <article>
        <button type="button" className="link" onClick={() => setChosen(null)}>
          ← Pick something else
        </button>
        <h1>{chosen.title}</h1>
        <p className="detail-artist">{chosen.artist}</p>
        <ReviewForm
          initial={emptyReview()}
          submitLabel="Save review"
          onSubmit={async (values) => {
            try {
              await create.mutateAsync({ projectId: chosen.id, values });
              // Back to the list, which the mutation has already invalidated.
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

  const matching = projects.filter((project) => matchesText(project, filter));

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
                {[project.artist, project.type, releaseYear(project.firstReleaseDate)]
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
