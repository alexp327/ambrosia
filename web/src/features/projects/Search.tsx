import { useState, type FormEvent } from "react";
import { Link } from "react-router";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import type { ProjectCandidate } from "../../lib/api";
import { AddToBacklog } from "../backlog/AddToBacklog";
import { WriteReview } from "../reviews/WriteReview";
import { candidateFacts } from "./candidate";
import { CoverArt } from "./CoverArt";
import { useProjectSearch, useRetryFailedSearch } from "./queries";

/**
 * Search the catalogue and do one of two things with a result: review it now,
 * or put it in the Backlog for later. Either way the picked candidate becomes a
 * Project at that moment; nothing about it is typed. ADR-0002, ADR-0012.
 */
export function Search() {
  const [query, setQuery] = useState("");
  const [searched, setSearched] = useState("");
  const [reviewing, setReviewing] = useState<ProjectCandidate | null>(null);
  const [backlogging, setBacklogging] = useState<ProjectCandidate | null>(null);
  const retryFailedSearch = useRetryFailedSearch();

  if (reviewing !== null) {
    return (
      <WriteReview candidate={reviewing} backlogEntry={reviewing.backlogEntry} onBack={() => setReviewing(null)} />
    );
  }

  function search(event: FormEvent) {
    // Searching on submit rather than on every keystroke: each one is a request
    // against a rate-limited free service, and half a word matches nothing.
    event.preventDefault();
    const text = query.trim();
    setSearched(text);
    // The same text again changes nothing above, so after a failure it has to
    // be asked for.
    void retryFailedSearch(text);
  }

  return (
    <>
      <h1 className="mt-0 mb-3 font-display text-4xl font-normal tracking-wide">Search</h1>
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
      <Results query={searched} onReview={setReviewing} onBacklog={setBacklogging} />
      <AddToBacklog candidate={backlogging} onClose={() => setBacklogging(null)} />
    </>
  );
}

/**
 * Every state a search can be in, said plainly: a reviewer has to be able to
 * tell "nothing matched" from "still loading", and an outage from a broken app.
 */
function Results({
  query,
  onReview,
  onBacklog,
}: {
  query: string;
  onReview: (candidate: ProjectCandidate) => void;
  onBacklog: (candidate: ProjectCandidate) => void;
}) {
  // Each result says whether it's in the Backlog, so marking costs no request
  // of its own; adding one patches the result rather than searching again.
  const { data: candidates, error, isFetching, refetch } = useProjectSearch(query);

  if (query === "") return <p className="m-0">Search for something you have been listening to.</p>;
  // Before the error, so trying again doesn't leave the old one on screen.
  if (isFetching) return <p className="m-0">Searching…</p>;
  // The API answers a catalogue outage with a message that says it is transient,
  // and this is the screen it was written for.
  if (error !== null) {
    return (
      <Alert variant="destructive">
        <AlertTitle>Search failed</AlertTitle>
        <AlertDescription>
          {error.message}
          <Button type="button" variant="outline" className="mt-2" onClick={() => void refetch()}>
            Try again
          </Button>
        </AlertDescription>
      </Alert>
    );
  }
  if (candidates === undefined) return <p className="m-0">Searching…</p>;
  if (candidates.length === 0) {
    return <p className="m-0">Nothing matched “{query}”. Try different words.</p>;
  }

  return (
    <ul className="divide-y divide-border">
      {candidates.map((candidate) => (
        <li key={candidate.musicBrainzId} className="flex items-center gap-3 py-3">
          <CoverArt url={candidate.coverArtUrl} title={candidate.title} />
          <span className="flex min-w-0 flex-1 flex-col">
            <span className="truncate font-display text-2xl leading-tight tracking-wide">
              {candidate.title}
            </span>
            <span className="text-sm text-muted-foreground">
              {[candidateFacts(candidate), candidate.existingReviewId !== null && "Already reviewed"]
                .filter(Boolean)
                .join(" · ")}
            </span>
          </span>
          <span className="flex flex-none flex-col items-stretch gap-1.5">
            {candidate.existingReviewId === null ? (
              <Button type="button" onClick={() => onReview(candidate)}>
                Review
              </Button>
            ) : (
              // Already reviewed: not an error and not a dead end. Review
              // offers the Review they wrote, which is the one they meant.
              <Button asChild>
                <Link to={`/reviews/${candidate.existingReviewId}`}>Review</Link>
              </Button>
            )}
            {candidate.backlogEntry !== null ? (
              <span className="px-2 text-center text-sm text-muted-foreground">In Backlog</span>
            ) : (
              <Button type="button" variant="outline" onClick={() => onBacklog(candidate)}>
                Backlog
              </Button>
            )}
          </span>
        </li>
      ))}
    </ul>
  );
}
