import { useState, type FormEvent } from "react";
import { Link, useNavigate } from "react-router";
import { candidateFacts, reviewedProject } from "../projects/candidate";
import { CoverArt } from "../projects/CoverArt";
import { useProjectSearch } from "../projects/queries";
import type { ProjectCandidate } from "../../lib/api";
import { AlreadyReviewedError } from "../../lib/problem";
import { useCreateReview } from "./queries";
import { ReviewForm } from "./ReviewForm";
import { emptyReview } from "./values";

/**
 * Search the catalogue, pick the right result, write the review. No metadata is
 * typed: the picked candidate is posted with the Review and stored as a Project
 * at that moment, which is what lets every other screen work while the
 * catalogue is down. ADR-0002.
 */
export function NewReview() {
  const [query, setQuery] = useState("");
  const [searched, setSearched] = useState("");
  const [chosen, setChosen] = useState<ProjectCandidate | null>(null);

  if (chosen !== null) {
    return <WriteReview candidate={chosen} onBack={() => setChosen(null)} />;
  }

  function search(event: FormEvent) {
    // Searching on submit rather than on every keystroke: each one is a request
    // against a rate-limited free service, and half a word matches nothing.
    event.preventDefault();
    setSearched(query.trim());
  }

  return (
    <>
      <Link to="/">← All reviews</Link>
      <h1>New review</h1>
      <form onSubmit={search}>
        <input
          className="filter-box"
          type="search"
          value={query}
          onChange={(event) => setQuery(event.target.value)}
          placeholder="Search by artist or title"
          aria-label="Search by artist or title"
        />
        <button type="submit">Search</button>
      </form>
      <Results query={searched} onPick={setChosen} />
    </>
  );
}

/**
 * Every state a search can be in, said plainly: a reviewer has to be able to
 * tell "nothing matched" from "still loading", and an outage from a broken app.
 */
function Results({
  query,
  onPick,
}: {
  query: string;
  onPick: (candidate: ProjectCandidate) => void;
}) {
  const { data: candidates, error, isFetching } = useProjectSearch(query);

  if (query === "") return <p>Search for something you have been listening to.</p>;
  // The API answers a catalogue outage with a message that says it is transient,
  // and this is the screen it was written for.
  if (error !== null) return <p role="alert">{error.message}</p>;
  if (candidates === undefined || isFetching) return <p>Searching…</p>;
  if (candidates.length === 0) return <p>Nothing matched “{query}”. Try different words.</p>;

  return (
    <ul className="review-list">
      {candidates.map((candidate) => (
        <li key={candidate.musicBrainzId}>
          {candidate.existingReviewId === null ? (
            <button type="button" className="chooser-row" onClick={() => onPick(candidate)}>
              <CoverArt url={candidate.coverArtUrl} title={candidate.title} />
              <span className="chooser-row-text">
                <span className="review-row-title">{candidate.title}</span>
                <span className="review-row-artist">{candidateFacts(candidate)}</span>
              </span>
            </button>
          ) : (
            // Already reviewed: not an error and not a dead end. The chooser
            // offers the Review they wrote, which is the one they meant.
            <Link className="chooser-row" to={`/reviews/${candidate.existingReviewId}`}>
              <CoverArt url={candidate.coverArtUrl} title={candidate.title} />
              <span className="chooser-row-text">
                <span className="review-row-title">{candidate.title}</span>
                <span className="review-row-artist">
                  {candidateFacts(candidate)} · Already reviewed
                </span>
              </span>
            </Link>
          )}
        </li>
      ))}
    </ul>
  );
}

function WriteReview({
  candidate,
  onBack,
}: {
  candidate: ProjectCandidate;
  onBack: () => void;
}) {
  const navigate = useNavigate();
  const create = useCreateReview();

  return (
    <article>
      <button type="button" className="link" onClick={onBack}>
        ← Pick something else
      </button>
      <header className="detail-header">
        <CoverArt url={candidate.coverArtUrl} title={candidate.title} large />
        <div>
          <h1>{candidate.title}</h1>
          <p className="detail-artist">{candidateFacts(candidate)}</p>
        </div>
      </header>
      <ReviewForm
        initial={emptyReview()}
        submitLabel="Save review"
        onSubmit={async (values) => {
          try {
            await create.mutateAsync({ project: reviewedProject(candidate), values });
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
