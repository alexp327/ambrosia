import { useState, type ReactNode } from "react";
import { Skeleton } from "@/components/ui/skeleton";
import { cn } from "@/lib/utils";
import { BackButton } from "../../chrome/BackButton";
import type { Project } from "../../lib/api";
import { releaseYear } from "../reviews/format";
import { CoverArt } from "./CoverArt";

/** Past this a title is set smaller, so one that runs to a sentence still leaves room for the page. */
const longTitle = 40;

const artClass = "w-[min(62vw,15rem)] rounded-panel md:w-65";

/**
 * The top of a page about one Project: its cover, large, with a soft glow of
 * the same art behind it, then what it is and what can be done with it, given
 * as `children`. `home` is the list it belongs to, for a reader who opened the
 * page directly.
 */
export function ProjectHero({
  project,
  home,
  children,
}: {
  project: Project;
  home: string;
  children: ReactNode;
}) {
  const { title, artist, coverArtUrl } = project;

  return (
    <>
      {coverArtUrl !== null && <Glow key={coverArtUrl} url={coverArtUrl} />}
      <BackButton home={home} />
      <header className="mt-4 flex flex-col gap-4.5 md:flex-row md:items-end md:gap-8">
        {/* Behind the text, so that its shadow falls on the page and not on the title. */}
        <CoverArt url={coverArtUrl} title={title} className={cn(artClass, "-z-1 shadow-[0_18px_50px_#0009]")} eager />
        <div className="min-w-0 md:flex-1">
          <h1
            className={cn(
              "leading-[1.1] font-strong tracking-tight wrap-anywhere",
              title.length > longTitle ? "text-2xl md:text-4xl" : "text-[2.125rem] md:text-[3.25rem]",
            )}
          >
            {title}
          </h1>
          <p className="mt-1 text-lg wrap-anywhere">{artist}</p>
          <p className="text-sm text-muted-foreground">
            {[project.type, releaseYear(project.firstReleaseDate), ...project.genres].filter(Boolean).join(" · ")}
          </p>
          {children}
        </div>
      </header>
    </>
  );
}

/**
 * The cover again, blurred past recognition, fading into the page. Decoration:
 * it waits for the art rather than flashing in, and is simply absent without
 * any. Dim enough that the grey text over it stays readable on a white cover.
 */
function Glow({ url }: { url: string }) {
  const [loaded, setLoaded] = useState(false);

  return (
    <div
      aria-hidden="true"
      className="pointer-events-none absolute inset-x-0 top-0 -z-10 h-115 overflow-hidden after:absolute after:inset-0 after:bg-linear-to-b after:from-transparent after:to-background after:to-96% md:left-sidebar md:h-130"
    >
      <img
        src={url}
        alt=""
        className={cn(
          "size-full scale-130 object-cover blur-[70px] saturate-130 transition-opacity duration-500 motion-reduce:transition-none",
          loaded ? "opacity-38" : "opacity-0",
        )}
        onLoad={() => setLoaded(true)}
      />
    </div>
  );
}

/** The same page on its way. */
export function ProjectHeroSkeleton() {
  return (
    <div role="status">
      <span className="sr-only">Loading…</span>
      <div className="mt-15.5 flex flex-col gap-4.5 md:flex-row md:items-end md:gap-8">
        <Skeleton className={cn(artClass, "aspect-square")} />
        <div className="flex flex-col gap-3">
          <Skeleton className="h-9 w-56" />
          <Skeleton className="h-5 w-32" />
          <Skeleton className="h-11.5 w-64" />
        </div>
      </div>
    </div>
  );
}
