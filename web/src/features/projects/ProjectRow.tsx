import type { ReactNode } from "react";
import { Skeleton } from "@/components/ui/skeleton";
import { cn } from "@/lib/utils";
import type { Project } from "../../lib/api";
import { CoverArt } from "./CoverArt";

/** A row of any list of Projects, reaching past its text so a hovered one has room around it. */
export const rowClass = "-mx-2 flex items-center gap-3.5 rounded-panel px-2 py-2.5 hover:bg-card";

/**
 * What every such row starts with: the cover, then the title over a line or
 * two of facts, given as `children`. Long ones truncate rather than pushing
 * what the row ends with off a narrow screen.
 *
 * `detail` is what the list is sorted by, where the row doesn't already show
 * it. It has a line of its own on a phone, and the empty middle of the row on
 * a desktop.
 */
export function ProjectSummary({
  project,
  detail,
  children,
}: {
  project: Pick<Project, "coverArtUrl" | "title">;
  detail?: string;
  children: ReactNode;
}) {
  return (
    <>
      <CoverArt url={project.coverArtUrl} title={project.title} className="size-16 rounded-lg" />
      <div className="min-w-0 flex-1 text-sm leading-[1.45] text-muted-foreground lg:flex lg:items-center lg:gap-6">
        <div className="min-w-0 *:truncate lg:flex-1">{children}</div>
        {detail !== undefined && <p className="truncate tabular-nums lg:max-w-1/3 lg:flex-none">{detail}</p>}
      </div>
    </>
  );
}

export const rowTitleClass = "text-base leading-[1.35] font-semibold tracking-[-0.01em] text-foreground";

/** Rows on their way, the size of the ones that will replace them. */
export function RowsSkeleton() {
  return (
    <ul aria-hidden="true">
      {[0, 1, 2, 3, 4, 5].map((row) => (
        <li key={row} className={cn(rowClass, "hover:bg-transparent")}>
          <Skeleton className="size-16" />
          <div className="flex flex-1 flex-col gap-2">
            <Skeleton className="h-4 w-2/5" />
            <Skeleton className="h-3 w-1/4" />
          </div>
        </li>
      ))}
    </ul>
  );
}
