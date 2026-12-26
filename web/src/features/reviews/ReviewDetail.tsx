import { useState } from "react";
import { CheckIcon, PlusIcon, Trash2Icon } from "lucide-react";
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
import { PageTitle } from "../../chrome/PageTitle";
import type { Review } from "../../lib/api";
import { AddToBacklog } from "../backlog/AddToBacklog";
import { useTakeOffBacklog } from "../backlog/useTakeOffBacklog";
import { ProjectHero, ProjectHeroSkeleton } from "../projects/ProjectHero";
import { longDate } from "../../lib/date";
import { FormHeading } from "./FormHeading";
import { useDeleteReview, useReview, useUpdateReview } from "./queries";
import { ReviewForm } from "./ReviewForm";
import { valuesOf } from "./values";
import { Rating } from "./RatingNumeral";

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
      <>
        <PageTitle>Review</PageTitle>
        <Alert variant="destructive">
          <AlertTitle>Could not load this review</AlertTitle>
          <AlertDescription>{error.message}</AlertDescription>
        </Alert>
      </>
    );
  }
  if (review === undefined) return <ProjectHeroSkeleton />;

  const { project } = review;

  if (editing) {
    return (
      <article>
        <FormHeading title="Edit review" project={project} />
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
      </article>
    );
  }

  return (
    <article>
      <ProjectHero project={project} home="/">
        <div className="mt-4.5 flex flex-wrap gap-2.5">
          <Button type="button" onClick={() => setEditing(true)}>
            Edit
          </Button>
          <BacklogControl review={review} />
          <ConfirmDelete
            review={review}
            onDeleted={async () => {
              await navigate("/");
              toast.success("Review deleted");
            }}
          />
        </div>
      </ProjectHero>

      <Rating rating={review.rating} />

      {review.notes !== "" && (
        // Prose, and can be long: wrapped as it was written, never truncated.
        <section aria-label="Notes" className="max-w-[62ch] text-lg leading-[1.6] wrap-anywhere whitespace-pre-wrap">
          {review.notes}
        </section>
      )}

      <dl className="mt-7 grid grid-cols-2 gap-x-4 gap-y-5 border-t pt-6 md:flex md:flex-wrap md:gap-x-14">
        <Field label="Highlights" value={review.highlights} wide />
        <Field label="Recommended by" value={review.recommender} />
        <Field
          label="Date recommended"
          value={review.dateRecommended === null ? "" : longDate(review.dateRecommended)}
        />
        <Field label="Reviewed on" value={longDate(review.dateReviewed)} />
        <Field label="Owned physically" value={review.ownedPhysically ? "Yes" : "No"} />
      </dl>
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
    <>
      {review.inBacklog ? (
        <div className="flex h-11.5 items-center rounded-xl bg-secondary pl-4 text-[0.9375rem] font-semibold">
          <CheckIcon aria-hidden="true" className="mr-2 size-4.5 text-primary" />
          In Backlog
          <Button
            type="button"
            variant="ghost"
            className="ml-1 px-3"
            aria-label="Remove from Backlog"
            disabled={isPending}
            onClick={() => void takeOff(review.project.id)}
          >
            {isPending ? "Removing…" : "Remove"}
          </Button>
        </div>
      ) : (
        <Button type="button" variant="secondary" aria-label="Add to Backlog" onClick={() => setAdding(true)}>
          <PlusIcon aria-hidden="true" />
          Backlog
        </Button>
      )}
      <AddToBacklog candidate={adding ? review.project : null} onClose={() => setAdding(false)} />
    </>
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
        <Button type="button" variant="chip" size="icon" className="rounded-xl" aria-label="Delete">
          <Trash2Icon aria-hidden="true" />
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

/** A field the reviewer left empty isn't shown: nothing recorded is nothing to say. */
function Field({ label, value, wide = false }: { label: string; value: string; wide?: boolean }) {
  if (value === "") return null;

  return (
    <div className={wide ? "col-span-2 md:w-full" : undefined}>
      <dt className="text-sm text-muted-foreground">{label}</dt>
      <dd className="font-medium wrap-anywhere whitespace-pre-wrap">{value}</dd>
    </div>
  );
}
