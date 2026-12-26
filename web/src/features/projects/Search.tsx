import { useId, useState, type FormEvent, type ReactNode } from "react";
import { CheckIcon, PlusIcon, SearchIcon, SearchXIcon } from "lucide-react";
import { Link } from "react-router";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { cn } from "@/lib/utils";
import { PageTitle } from "../../chrome/PageTitle";
import { EmptyState } from "../../components/EmptyState";
import type { ProjectCandidate } from "../../lib/api";
import { SearchField } from "../../listing/SearchField";
import { AddToBacklog } from "../backlog/AddToBacklog";
import { WriteReview } from "../reviews/WriteReview";
import { releaseYear } from "../reviews/format";
import { ProjectSummary, rowClass, RowsSkeleton, rowTitleClass } from "./ProjectRow";
import { useProjectSearch, useRetryFailedSearch } from "./queries";

/**
 * Search the catalogue and do one of two things with a result: tap it to
 * review it now, or put it in the Backlog for later. Either way the picked candidate becomes a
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
      <WriteReview candidate={reviewing} backlogEntry={reviewing.backlogEntry} onCancel={() => setReviewing(null)} />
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
      <PageTitle>Search</PageTitle>
      <form className="mb-3" onSubmit={search}>
        <SearchField
          value={query}
          onChange={(event) => setQuery(event.target.value)}
          placeholder="Search by artist or title"
          aria-label="Search by artist or title"
        >
          <Button type="submit" className="h-11 rounded-[0.6875rem] px-4">
            Search
          </Button>
        </SearchField>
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

  if (query === "") {
    return <EmptyState Icon={SearchIcon} title="Search for something you have been listening to." />;
  }
  // Before the error, so trying again doesn't leave the old one on screen.
  if (isFetching || (candidates === undefined && error === null)) {
    return (
      <div role="status">
        <p className="mt-5 mb-2 text-sm text-muted-foreground">Searching…</p>
        <RowsSkeleton />
      </div>
    );
  }
  // The API answers a catalogue outage with a message that says it is transient,
  // and this is the screen it was written for.
  if (error !== null) {
    return (
      <Alert variant="destructive">
        <AlertTitle>Search failed</AlertTitle>
        <AlertDescription>
          {error.message}
          <Button type="button" variant="secondary" className="mt-2" onClick={() => void refetch()}>
            Try again
          </Button>
        </AlertDescription>
      </Alert>
    );
  }
  if (candidates === undefined || candidates.length === 0) {
    return (
      <EmptyState Icon={SearchXIcon} title={`Nothing matched “${query}”.`}>
        <p>Try different words.</p>
      </EmptyState>
    );
  }

  return (
    <ul aria-label="Results">
      {candidates.map((candidate) => (
        <li key={candidate.musicBrainzId}>
          <Result candidate={candidate} onReview={onReview} onBacklog={onBacklog} />
        </li>
      ))}
    </ul>
  );
}

/**
 * The whole row starts a Review, by its title's control being stretched over
 * it; the button to add it to the Backlog sits on top. Already reviewed is not
 * an error and not a dead end: the row opens the Review they wrote, which is
 * the one they meant.
 */
function Result({
  candidate,
  onReview,
  onBacklog,
}: {
  candidate: ProjectCandidate;
  onReview: (candidate: ProjectCandidate) => void;
  onBacklog: (candidate: ProjectCandidate) => void;
}) {
  const id = useId();
  const { title, artist, existingReviewId, backlogEntry } = candidate;
  const facts = [candidate.type, releaseYear(candidate.firstReleaseDate)].filter(Boolean).join(" · ");
  const stretched =
    "max-w-full truncate outline-none after:absolute after:inset-0 after:z-1 after:rounded-panel after:outline-offset-2 after:outline-ring focus-visible:after:outline-2";

  return (
    <div className={cn(rowClass, "relative")}>
      <ProjectSummary project={candidate}>
        <h2 className={rowTitleClass}>
          {existingReviewId === null ? (
            <button
              type="button"
              className={stretched}
              aria-label={`Review ${title}`}
              aria-describedby={`${id}-facts`}
              onClick={() => onReview(candidate)}
            >
              {title}
            </button>
          ) : (
            <Link
              to={`/reviews/${existingReviewId}`}
              className={stretched}
              aria-label={`Open your review of ${title}`}
              aria-describedby={`${id}-facts`}
            >
              {title}
            </Link>
          )}
        </h2>
        <div id={`${id}-facts`} className="*:truncate">
          <p>{artist}</p>
          {/* A mark that doesn't fit starts a line of its own, and its dot is
              cut off with the edge it then hangs over. */}
          <p className="flex flex-wrap gap-x-3 overflow-hidden">
            {facts !== "" && <Fact>{facts}</Fact>}
            {existingReviewId !== null && <Fact className="text-primary">Already reviewed</Fact>}
            {backlogEntry !== null && <Fact className="text-primary">In Backlog</Fact>}
          </p>
        </div>
      </ProjectSummary>
      {backlogEntry === null ? (
        <Button
          type="button"
          variant="chip"
          size="icon"
          className="relative z-1 rounded-xl"
          aria-label={`Add ${title} to Backlog`}
          onClick={() => onBacklog(candidate)}
        >
          <PlusIcon aria-hidden="true" />
        </Button>
      ) : (
        <span aria-hidden="true" className="grid size-11.5 shrink-0 place-items-center text-primary">
          <CheckIcon className="size-5" />
        </span>
      )}
    </div>
  );
}

function Fact({ className, children }: { className?: string; children: ReactNode }) {
  return (
    <span
      className={cn(
        "relative before:absolute before:-left-2 before:text-muted-foreground before:content-['·'/'']",
        className,
      )}
    >
      {children}
    </span>
  );
}
