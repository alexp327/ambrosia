import { useEffect, useState } from "react";
import { Link, useNavigate, useParams } from "react-router";
import { deleteReview, fetchReview, updateReview, type Review } from "../api";
import { releaseYear } from "./format";
import { ReviewForm } from "./ReviewForm";
import { valuesOf } from "./values";

/** Everything the reviewer recorded about one Project, so they can re-read it. */
export function ReviewDetail() {
  const { id } = useParams();
  const navigate = useNavigate();
  const [review, setReview] = useState<Review | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [editing, setEditing] = useState(false);

  useEffect(() => {
    if (id === undefined) return;
    const controller = new AbortController();
    fetchReview(id, controller.signal)
      .then(setReview)
      .catch((cause: unknown) => {
        if (controller.signal.aborted) return;
        setError(cause instanceof Error ? cause.message : String(cause));
      });
    return () => controller.abort();
  }, [id]);

  if (error !== null) return <p role="alert">Could not load this review: {error}</p>;
  if (review === null) return <p>Loading…</p>;

  const { project } = review;

  return (
    <article>
      <Link to="/">← All reviews</Link>
      <h1>{project.title}</h1>
      <p className="detail-artist">{project.artistCredit}</p>
      <p className="detail-facts">
        {[project.type, releaseYear(project.firstReleaseDate), ...project.genres]
          .filter(Boolean)
          .join(" · ")}
      </p>

      {editing ? (
        <ReviewForm
          initial={valuesOf(review)}
          submitLabel="Save"
          onCancel={() => setEditing(false)}
          onSubmit={async (values) => {
            setReview(await updateReview(review.id, values));
            setEditing(false);
          }}
        />
      ) : (
        <>
          <p className="detail-rating">
            {review.rating}
            <span className="review-row-rating-scale">/10</span>
          </p>

          <dl className="detail-fields">
            <Field label="Notes" value={review.notes} />
            <Field label="Highlights" value={review.highlights} />
            <Field label="Recommended by" value={review.recommender} />
            <Field label="Reviewed on" value={review.dateReviewed} />
            <Field label="On vinyl" value={review.ownsVinyl ? "Yes" : "No"} />
            <Field label="Needs a redux review" value={review.needsReduxReview ? "Yes" : "No"} />
          </dl>

          <DeleteOrEdit
            review={review}
            onEdit={() => setEditing(true)}
            onDeleted={async () => {
              await navigate("/");
            }}
          />
        </>
      )}
    </article>
  );
}

/**
 * A Review can hold a long set of notes, so deleting asks first: the buttons
 * are replaced by an explicit confirmation rather than acting on a stray tap.
 */
function DeleteOrEdit({
  review,
  onEdit,
  onDeleted,
}: {
  review: Review;
  onEdit: () => void;
  onDeleted: () => Promise<void>;
}) {
  const [confirming, setConfirming] = useState(false);
  const [error, setError] = useState<string | null>(null);

  if (!confirming) {
    return (
      <div className="actions">
        <button type="button" onClick={onEdit}>
          Edit
        </button>
        <button type="button" onClick={() => setConfirming(true)}>
          Delete
        </button>
      </div>
    );
  }

  return (
    <>
      <p role="alert">Delete this review of {review.project.title}? This cannot be undone.</p>
      {error !== null && <p className="error">Not deleted: {error}</p>}
      <div className="actions">
        <button
          type="button"
          onClick={() => {
            deleteReview(review.id)
              .then(onDeleted)
              .catch((cause: unknown) =>
                setError(cause instanceof Error ? cause.message : String(cause)),
              );
          }}
        >
          Yes, delete it
        </button>
        <button type="button" onClick={() => setConfirming(false)}>
          Keep it
        </button>
      </div>
    </>
  );
}

function Field({ label, value }: { label: string; value: string }) {
  return (
    <>
      <dt>{label}</dt>
      <dd>{value === "" ? <span className="detail-empty">Nothing recorded</span> : value}</dd>
    </>
  );
}
