import { useEffect, useRef } from "react";
import { PageTitle } from "../../chrome/PageTitle";
import { CoverArt } from "../projects/CoverArt";
import { candidateFacts, type Reviewable } from "../projects/candidate";

/**
 * What a Review form is for and which Project it is about, small, so the form
 * starts near the top of a phone. A form replaces the page it was opened from
 * without a new address, so it starts the reader at its top itself: the screen,
 * and the keyboard with it, since the button they pressed has gone.
 */
export function FormHeading({ title, project }: { title: string; project: Reviewable }) {
  const heading = useRef<HTMLHeadingElement>(null);

  useEffect(() => {
    window.scrollTo(0, 0);
    heading.current?.focus({ preventScroll: true });
  }, []);

  return (
    <>
      <PageTitle ref={heading} tabIndex={-1} className="outline-none">
        {title}
      </PageTitle>
      <div className="mb-6.5 flex items-center gap-3.5">
        <CoverArt url={project.coverArtUrl} title={project.title} className="size-15 rounded-lg" eager />
        <div className="min-w-0">
          <h2 className="truncate font-semibold">{project.title}</h2>
          <p className="truncate text-sm text-muted-foreground">{candidateFacts(project)}</p>
        </div>
      </div>
    </>
  );
}
