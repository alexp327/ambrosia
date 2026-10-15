import { useId, useState, type FormEvent, type ReactNode } from "react";
import { Link, useNavigate, useParams, useSearchParams } from "react-router";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { DatePicker } from "../../components/DatePicker";
import { RecommenderInput } from "../../components/RecommenderInput";
import { Toggle } from "../../components/Toggle";
import type { BacklogEntry } from "../../lib/api";
import { shortDate } from "../../lib/date";
import { RecordInSleeve } from "../projects/RecordInSleeve";
import { releaseYear } from "../reviews/format";
import { WriteReview } from "../reviews/WriteReview";
import { addedOn } from "./backlog";
import { PriorityChip } from "./PriorityChip";
import { useBacklog, useBacklogEntry, useUpdateBacklogEntry } from "./queries";
import { roll, rollParameter } from "./random";
import { useTakeOffBacklog } from "./useTakeOffBacklog";

/**
 * One Project in the Backlog, with what's known about it — who recommended it
 * and when, how long it has waited, whether it's a priority, and what the reviewer
 * thought last time if they've reviewed it — and the three things to do next: review it, revise the Review
 * already written, or take it out of the Backlog.
 *
 * Addressed by its Project, so it keeps one address however often the Project
 * leaves the Backlog and comes back. Reached through Random, its address also
 * carries the Backlog query it was picked from, and it offers to roll again.
 */
export function BacklogEntryDetail() {
  const { projectId = "" } = useParams();
  const [searchParams] = useSearchParams();
  const rolledFrom = searchParams.get(rollParameter);
  const [reviewing, setReviewing] = useState(false);
  const { data: entry, error } = useBacklogEntry(projectId);

  if (error !== null) {
    return (
      <Alert variant="destructive">
        <AlertTitle>Could not load this Backlog entry</AlertTitle>
        <AlertDescription>{error.message}</AlertDescription>
      </Alert>
    );
  }
  if (entry === undefined) return <p className="m-0">Loading…</p>;

  // The same form Search opens, so the Recommender is carried over the same way.
  if (reviewing) return <WriteReview candidate={entry.project} onBack={() => setReviewing(false)} />;

  const { project, review } = entry;

  return (
    <article>
      <header className="mb-3 flex items-center gap-3">
        <RecordInSleeve url={project.coverArtUrl} title={project.title} />
        <div className="min-w-0">
          <h1 className="m-0 font-display text-4xl font-normal leading-tight tracking-wide">
            {project.title}
          </h1>
          <p className="m-0 text-lg">{project.artist}</p>
          <p className="m-0 text-sm text-muted-foreground">
            {[project.type, releaseYear(project.firstReleaseDate), ...project.genres]
              .filter(Boolean)
              .join(" · ")}
          </p>
          {entry.priority && (
            <p className="m-0 mt-1">
              <PriorityChip />
            </p>
          )}
        </div>
      </header>

      <dl className="m-0 flex flex-col gap-3">
        <Field label="Added">{addedOn(entry.dateAdded)}</Field>
        <Recommender entry={entry} />
        <DateRecommended entry={entry} />
        <Priority entry={entry} />
        {review !== null && (
          <>
            <Field label="Rated">
              <span className="tabular-nums">{review.rating}/10</span>
            </Field>
            <Field label="Reviewed on">{shortDate(review.dateReviewed)}</Field>
          </>
        )}
      </dl>

      <div className="my-4 flex flex-wrap gap-3">
        {review === null ? (
          <Button type="button" onClick={() => setReviewing(true)}>
            Review it
          </Button>
        ) : (
          // Straight into the edit form: a Redux Review starts from what was
          // written last time. The Backlog stays lit while it's open.
          <Button asChild>
            <Link to={`/reviews/${review.id}`} state={{ from: "backlog", edit: true }}>
              Revise Review
            </Link>
          </Button>
        )}
        {rolledFrom !== null && <RollAgain projectId={project.id} query={rolledFrom} />}
        <Remove projectId={project.id} />
      </div>
    </article>
  );
}

/**
 * Edited where it's read, because it's the one thing on an entry the reviewer
 * wrote, and often only remembered later.
 */
function Recommender({ entry }: { entry: BacklogEntry }) {
  const update = useUpdateBacklogEntry(entry.project.id);
  const [editing, setEditing] = useState(false);
  const [value, setValue] = useState(entry.recommender);
  const [error, setError] = useState<string | null>(null);

  if (!editing) {
    return (
      <Field label="Recommended by">
        <span className="flex items-baseline gap-3">
          {entry.recommender === "" ? (
            <span className="text-muted-foreground">Nobody noted</span>
          ) : (
            entry.recommender
          )}
          <Button
            type="button"
            variant="link"
            className="h-auto px-0"
            onClick={() => {
              setValue(entry.recommender);
              setError(null);
              setEditing(true);
            }}
          >
            Edit
          </Button>
        </span>
      </Field>
    );
  }

  async function save(event: FormEvent) {
    event.preventDefault();
    setError(null);
    try {
      await update.mutateAsync({ recommender: value.trim() });
      setEditing(false);
    } catch (cause: unknown) {
      setError(cause instanceof Error ? cause.message : String(cause));
    }
  }

  return (
    <form className="flex flex-col gap-3" onSubmit={save}>
      <RecommenderInput value={value} onChange={setValue} />
      {error !== null && (
        <Alert variant="destructive">
          <AlertTitle>Not saved</AlertTitle>
          <AlertDescription>{error}</AlertDescription>
        </Alert>
      )}
      <div className="flex gap-3">
        <Button type="submit" disabled={update.isPending}>
          {update.isPending ? "Saving…" : "Save"}
        </Button>
        <Button type="button" variant="ghost" onClick={() => setEditing(false)} disabled={update.isPending}>
          Cancel
        </Button>
      </div>
    </form>
  );
}

/**
 * Set, corrected or cleared where it's read, often once the reviewer
 * remembers. Each pick is saved at once, as Priority is: a date picked from a
 * calendar has no draft worth a Save button.
 */
function DateRecommended({ entry }: { entry: BacklogEntry }) {
  const id = useId();
  const update = useUpdateBacklogEntry(entry.project.id);
  const [error, setError] = useState<string | null>(null);

  async function pick(dateRecommended: string) {
    setError(null);
    try {
      await update.mutateAsync({ dateRecommended });
    } catch (cause: unknown) {
      setError(cause instanceof Error ? cause.message : String(cause));
    }
  }

  return (
    <div>
      <dt id={`${id}-label`} className="text-xs tracking-wider text-muted-foreground uppercase">
        Date recommended
      </dt>
      <dd className="m-0 mt-0.5 flex flex-col gap-2">
        <DatePicker
          id={id}
          label="Date recommended"
          value={entry.dateRecommended ?? ""}
          onChange={(date) => void pick(date)}
          optional
        />
        {error !== null && (
          <Alert variant="destructive">
            <AlertTitle>Not saved</AlertTitle>
            <AlertDescription>{error}</AlertDescription>
          </Alert>
        )}
      </dd>
    </div>
  );
}

/**
 * Marked and unmarked where it's read, as interests shift. Each flip is saved
 * at once: a switch has no draft worth a Save button.
 */
function Priority({ entry }: { entry: BacklogEntry }) {
  const update = useUpdateBacklogEntry(entry.project.id);
  const [error, setError] = useState<string | null>(null);

  async function flip(priority: boolean) {
    setError(null);
    try {
      await update.mutateAsync({ priority });
    } catch (cause: unknown) {
      setError(cause instanceof Error ? cause.message : String(cause));
    }
  }

  return (
    <div>
      <Toggle
        label="Priority"
        description="Listed first in the Backlog"
        checked={entry.priority}
        onCheckedChange={(checked) => void flip(checked)}
      />
      {error !== null && (
        <Alert variant="destructive">
          <AlertTitle>Not saved</AlertTitle>
          <AlertDescription>{error}</AlertDescription>
        </Alert>
      )}
    </div>
  );
}

/**
 * Another pick from the Backlog query this entry was picked from, never this
 * entry. Off once there's nothing else in it to pick.
 */
function RollAgain({ projectId, query }: { projectId: string; query: string }) {
  const navigate = useNavigate();
  const { data: entries } = useBacklog(query);
  const somewhereElse = entries?.some(({ project }) => project.id !== projectId) ?? false;

  return (
    <Button
      type="button"
      variant="outline"
      disabled={!somewhereElse}
      onClick={() => {
        const path = roll(entries, query, projectId);
        if (path !== undefined) void navigate(path);
      }}
    >
      Roll again
    </Button>
  );
}

/**
 * Asked for in so many words, so nothing leaves the Backlog that the reviewer
 * didn't take out. The Project and any Review of it stay.
 */
function Remove({ projectId }: { projectId: string }) {
  const navigate = useNavigate();
  const { takeOff, isPending } = useTakeOffBacklog();

  return (
    <Button
      type="button"
      variant="outline"
      disabled={isPending}
      onClick={() => void takeOff(projectId, () => navigate("/backlog"))}
    >
      {isPending ? "Removing…" : "Remove from Backlog"}
    </Button>
  );
}

function Field({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div>
      <dt className="text-xs tracking-wider text-muted-foreground uppercase">{label}</dt>
      <dd className="m-0 mt-0.5">{children}</dd>
    </div>
  );
}
