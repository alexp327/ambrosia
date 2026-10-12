import { useNavigate } from "react-router";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { backlogRecommender } from "../backlog/backlog";
import { useBacklog, useRemoveFromBacklog } from "../backlog/queries";
import { candidateFacts, pickedCandidate, type Reviewable } from "../projects/candidate";
import { CoverArt } from "../projects/CoverArt";
import { AlreadyReviewedError } from "../../lib/problem";
import { useCreateReview } from "./queries";
import { ReviewForm } from "./ReviewForm";
import { emptyReview } from "./values";

/**
 * Write the Review of a picked search result. No metadata is typed: the picked
 * candidate is posted with the Review and stored as a Project at that moment,
 * which is what lets every other screen work while the catalogue is down.
 * ADR-0002.
 *
 * Opened from Search or from a Backlog entry, it's the same form: either way,
 * a backlogged Project's Recommender is carried into the Review.
 */
export function WriteReview({
  candidate,
  onBack,
}: {
  candidate: Reviewable;
  onBack: () => void;
}) {
  const navigate = useNavigate();
  const create = useCreateReview();
  const removeFromBacklog = useRemoveFromBacklog();
  const { data: backlog, isPending } = useBacklog();
  const entry = backlog?.find((each) => each.project.musicBrainzId === candidate.musicBrainzId);

  // Leaving the Backlog is the reviewer's call, never a side effect of
  // reviewing: it may be kept for a redux listen. So it's offered, in a toast
  // that doesn't block the list, and ignoring it keeps the entry.
  function offerRemoval(projectId: string) {
    toast("Remove from Backlog?", {
      duration: 10_000,
      action: {
        label: "Remove",
        onClick: () => {
          removeFromBacklog.mutateAsync(projectId).then(
            () => toast.success("Taken off the Backlog"),
            (cause: unknown) => toast.error(cause instanceof Error ? cause.message : String(cause)),
          );
        },
      },
      cancel: { label: "Keep", onClick: () => undefined },
    });
  }

  // The form takes its starting values once, so it waits for the Backlog
  // rather than starting blank and missing the Recommender. A Backlog that
  // won't load costs the pre-fill, not the Review.
  if (isPending) return <p className="m-0">Loading…</p>;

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
        initial={{
          ...emptyReview(),
          recommender: backlogRecommender(backlog ?? [], candidate.musicBrainzId),
        }}
        submitLabel="Save review"
        onSubmit={async (values) => {
          try {
            await create.mutateAsync({ project: pickedCandidate(candidate), values });
            // Back to the list, which the mutation has already invalidated.
            await navigate("/");
            toast.success("Saved to the record");
            if (entry !== undefined) offerRemoval(entry.project.id);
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
