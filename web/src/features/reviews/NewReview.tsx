import { useState, type FormEvent } from "react";
import { Link, useNavigate } from "react-router";
import { toast } from "sonner";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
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
      <Link className="text-primary underline underline-offset-4" to="/">
        ← All reviews
      </Link>
      <h1 className="my-3 font-display text-4xl font-normal tracking-wide">New review</h1>
      <form className="mb-3 flex gap-2" onSubmit={search}>
        <Input
          type="search"
          value={query}
          onChange={(event) => setQuery(event.target.value)}
          placeholder="Search by artist or title"
          aria-label="Search by artist or title"
        />
        <Button type="submit">Search</Button>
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

  if (query === "") return <p className="m-0">Search for something you have been listening to.</p>;
  // The API answers a catalogue outage with a message that says it is transient,
  // and this is the screen it was written for.
  if (error !== null) {
    return (
      <Alert variant="destructive">
        <AlertTitle>Search failed</AlertTitle>
        <AlertDescription>{error.message}</AlertDescription>
      </Alert>
    );
  }
  if (candidates === undefined || isFetching) return <p className="m-0">Searching…</p>;
  if (candidates.length === 0) {
    return <p className="m-0">Nothing matched “{query}”. Try different words.</p>;
  }

  return (
    <ul className="divide-y divide-border">
      {candidates.map((candidate) => (
        <li key={candidate.musicBrainzId}>
          {candidate.existingReviewId === null ? (
            <Button type="button" variant="ghost" className={rowClass} onClick={() => onPick(candidate)}>
              <CandidateRow candidate={candidate} />
            </Button>
          ) : (
            // Already reviewed: not an error and not a dead end. The chooser
            // offers the Review they wrote, which is the one they meant.
            <Button variant="ghost" className={rowClass} asChild>
              <Link to={`/reviews/${candidate.existingReviewId}`}>
                <CandidateRow candidate={candidate} note="Already reviewed" />
              </Link>
            </Button>
          )}
        </li>
      ))}
    </ul>
  );
}

// The chooser reuses the list's shape, so its rows have to look like rows
// rather than like buttons. The facts wrap on a phone; a long title truncates.
// The negative margin keeps the art aligned with the page while the hover
// highlight gets room around it.
const rowClass =
  "-mx-2 h-auto w-[calc(100%+1rem)] justify-start gap-3 rounded-sm px-2 py-3 text-left font-normal whitespace-normal no-underline";

function CandidateRow({ candidate, note }: { candidate: ProjectCandidate; note?: string }) {
  return (
    <>
      <CoverArt url={candidate.coverArtUrl} title={candidate.title} />
      <span className="flex min-w-0 flex-col">
        <span className="truncate font-display text-2xl leading-tight tracking-wide">
          {candidate.title}
        </span>
        <span className="text-sm text-muted-foreground">
          {[candidateFacts(candidate), note].filter(Boolean).join(" · ")}
        </span>
      </span>
    </>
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
      <Button type="button" variant="link" className="h-auto px-0 text-base" onClick={onBack}>
        ← Pick something else
      </Button>
      {/* Art beside the heading rather than above it, so the form still
          starts near the top of a phone screen. */}
      <header className="my-3 flex items-center gap-3">
        <CoverArt url={candidate.coverArtUrl} title={candidate.title} large />
        <div className="min-w-0">
          <h1 className="m-0 font-display text-4xl font-normal leading-tight tracking-wide">
            {candidate.title}
          </h1>
          <p className="m-0 text-muted-foreground">{candidateFacts(candidate)}</p>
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
            toast.success("Saved to the record");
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
