import { useMemo } from "react";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { useReviews } from "./queries";
import { reduxQueue } from "./reduxQueue";
import { ReviewRow } from "./ReviewRow";

/**
 * What's waiting to be relistened to, longest-waiting first. Shares the list's
 * query, so flagging a Review shows up here as soon as the list refetches.
 */
export function ReduxQueue() {
  const { data: reviews, error } = useReviews();
  const queue = useMemo(() => reduxQueue(reviews ?? []), [reviews]);

  if (error !== null) {
    return (
      <Alert variant="destructive">
        <AlertTitle>Could not load the Crate</AlertTitle>
        <AlertDescription>{error.message}</AlertDescription>
      </Alert>
    );
  }
  if (reviews === undefined) return <p className="m-0">Loading…</p>;

  return (
    <>
      <h1 className="mt-0 mb-3 font-display text-4xl font-normal tracking-wide">Crate</h1>
      {queue.length === 0 ? (
        <p className="m-0">The Crate's empty: everything's been spun.</p>
      ) : (
        <ul className="divide-y divide-border">
          {queue.map((review) => (
            <li key={review.id}>
              <ReviewRow review={review} origin={{ from: "reduxQueue" }} />
            </li>
          ))}
        </ul>
      )}
    </>
  );
}
