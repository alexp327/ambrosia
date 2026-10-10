import { useNavigate } from "react-router";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { candidateFacts, pickedCandidate } from "../projects/candidate";
import { CoverArt } from "../projects/CoverArt";
import type { ProjectCandidate } from "../../lib/api";
import { AlreadyReviewedError } from "../../lib/problem";
import { useCreateReview } from "./queries";
import { ReviewForm } from "./ReviewForm";
import { emptyReview } from "./values";

/**
 * Write the Review of a picked search result. No metadata is typed: the picked
 * candidate is posted with the Review and stored as a Project at that moment,
 * which is what lets every other screen work while the catalogue is down.
 * ADR-0002.
 */
export function WriteReview({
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
            await create.mutateAsync({ project: pickedCandidate(candidate), values });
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
