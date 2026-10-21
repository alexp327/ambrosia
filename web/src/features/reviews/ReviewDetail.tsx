import { useState } from "react";
import { useLocation, useNavigate, useParams } from "react-router";
import { toast } from "sonner";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import {
  AlertDialog,
  AlertDialogCancel,
  AlertDialogContent,
  AlertDialogDescription,
  AlertDialogFooter,
  AlertDialogHeader,
  AlertDialogTitle,
  AlertDialogTrigger,
} from "@/components/ui/alert-dialog";
import { Button } from "@/components/ui/button";
import type { Review } from "../../lib/api";
import { AddToBacklog } from "../backlog/AddToBacklog";
import { useTakeOffBacklog } from "../backlog/useTakeOffBacklog";
import { RecordInSleeve } from "../projects/RecordInSleeve";
import { linerNoteDate } from "../../lib/date";
import { releaseYear } from "./format";
import { useDeleteReview, useReview, useUpdateReview } from "./queries";
import { ReviewForm } from "./ReviewForm";
import { valuesOf } from "./values";
import { LevelBar, LevelWell } from "./LevelBar";
import { RatingNumeral } from "./RatingNumeral";

/**
 * Everything the reviewer recorded about one Project, so they can re-read it.
 * A link that means to revise it — Revise Review on a Backlog entry — says so
 * in its router state, and the form opens straight away.
 */
export function ReviewDetail() {
  const { id } = useParams();
  const navigate = useNavigate();
  const location = useLocation();
  const [editing, setEditing] = useState(() => opensForEditing(location.state));
  const { data: review, error } = useReview(id ?? "");
  const update = useUpdateReview(id ?? "");

  if (error !== null) {
    return (
      <Alert variant="destructive">
        <AlertTitle>Could not load this review</AlertTitle>
        <AlertDescription>{error.message}</AlertDescription>
      </Alert>
    );
  }
  if (review === undefined) return <p className="m-0">Loading…</p>;

  const { project } = review;

  return (
    <article>
      {/* Art beside the heading rather than above it, so the form still
          starts near the top of a phone screen. */}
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
        </div>
      </header>

      {editing ? (
        <ReviewForm
          initial={valuesOf(review)}
          submitLabel="Save"
          inBacklog={review.inBacklog}
          onCancel={() => setEditing(false)}
          onSubmit={async (values, removeFromBacklog) => {
            await update.mutateAsync({ ...values, removeFromBacklog });
            setEditing(false);
            toast.success(
              removeFromBacklog ? "Review saved, removed from the backlog" : "Review saved",
            );
          }}
        />
      ) : (
        <>
          {/* The rating is the centrepiece: the level bar lit up to it, and
              the numeral beside it saying the same in words a reader can find. */}
          <div className="my-4 flex items-center gap-4">
            <LevelWell className="max-w-sm flex-1">
              <div className="h-10">
                <LevelBar level={review.rating} />
              </div>
            </LevelWell>
            <RatingNumeral rating={review.rating} />
          </div>

          <dl className="m-0 flex flex-col gap-3">
            <Field label="Notes" value={review.notes} />
            <Field label="Highlights" value={review.highlights} />
            <Field label="Recommended by" value={review.recommender} />
            <Field
              label="Date recommended"
              value={review.dateRecommended === null ? "" : linerNoteDate(review.dateRecommended)}
            />
            <Field label="Reviewed on" value={review.dateReviewed} />
            <Field label="Owned physically" value={review.ownedPhysically ? "Yes" : "No"} />
          </dl>

          <BacklogControl review={review} />
          <div className="my-4 flex gap-3">
            <Button type="button" onClick={() => setEditing(true)}>
              Edit
            </Button>
            <ConfirmDelete
              review={review}
              onDeleted={async () => {
                await navigate("/");
                toast.success("Review deleted");
              }}
            />
          </div>
        </>
      )}
    </article>
  );
}

/**
 * Marking a Review for redux is putting its Project in the Backlog (ADR-0012),
 * through the same modal Search uses, so the Recommender can be noted on the
 * way in. Once it's there, it says so and offers to take it out again; the
 * Review itself is untouched either way.
 */
function BacklogControl({ review }: { review: Review }) {
  const [adding, setAdding] = useState(false);
  const { takeOff, isPending } = useTakeOffBacklog();

  return (
    <div className="my-4 flex min-h-11 items-center gap-2">
      {review.inBacklog ? (
        <>
          <span>In Backlog</span>
          <span aria-hidden="true" className="text-muted-foreground">
            ·
          </span>
          <Button
            type="button"
            variant="link"
            className="px-0"
            aria-label="Remove from Backlog"
            disabled={isPending}
            onClick={() => void takeOff(review.project.id)}
          >
            {isPending ? "Removing…" : "Remove"}
          </Button>
        </>
      ) : (
        <Button type="button" variant="outline" onClick={() => setAdding(true)}>
          Add to Backlog
        </Button>
      )}
      <AddToBacklog candidate={adding ? review.project : null} onClose={() => setAdding(false)} />
    </div>
  );
}

/**
 * A Review can hold a long set of notes, so deleting asks first, in a dialog
 * rather than acting on a stray tap. The dialog stays open until the delete
 * has landed, so a failure is said where the reviewer is looking.
 */
function ConfirmDelete({
  review,
  onDeleted,
}: {
  review: Review;
  onDeleted: () => Promise<void>;
}) {
  const remove = useDeleteReview();
  const [error, setError] = useState<string | null>(null);

  return (
    <AlertDialog onOpenChange={() => setError(null)}>
      <AlertDialogTrigger asChild>
        <Button type="button" variant="outline">
          Delete
        </Button>
      </AlertDialogTrigger>
      <AlertDialogContent>
        <AlertDialogHeader>
          <AlertDialogTitle>Delete this review?</AlertDialogTitle>
          <AlertDialogDescription>
            Your review of {review.project.title} goes for good. This cannot be undone.
          </AlertDialogDescription>
        </AlertDialogHeader>
        {error !== null && (
          <Alert variant="destructive">
            <AlertTitle>Not deleted</AlertTitle>
            <AlertDescription>{error}</AlertDescription>
          </Alert>
        )}
        <AlertDialogFooter>
          <AlertDialogCancel disabled={remove.isPending}>Keep it</AlertDialogCancel>
          {/* A plain button rather than the dialog's Action, which would close
              the dialog before the delete had a chance to fail. */}
          <Button
            type="button"
            variant="destructive"
            disabled={remove.isPending}
            onClick={() => {
              setError(null);
              remove
                .mutateAsync(review.id)
                .then(onDeleted)
                .catch((cause: unknown) =>
                  setError(cause instanceof Error ? cause.message : String(cause)),
                );
            }}
          >
            {remove.isPending ? "Deleting…" : "Yes, delete it"}
          </Button>
        </AlertDialogFooter>
      </AlertDialogContent>
    </AlertDialog>
  );
}

/** History state can hold anything, so only an explicit `edit: true` counts. */
function opensForEditing(state: unknown): boolean {
  return typeof state === "object" && state !== null && "edit" in state && state.edit === true;
}

function Field({ label, value }: { label: string; value: string }) {
  return (
    <div>
      <dt className="text-xs tracking-wider text-muted-foreground uppercase">{label}</dt>
      {/* Notes are prose and can be long: wrap them rather than truncating. */}
      <dd className="m-0 mt-0.5 whitespace-pre-wrap">
        {value === "" ? <span className="text-muted-foreground">Nothing recorded</span> : value}
      </dd>
    </div>
  );
}
