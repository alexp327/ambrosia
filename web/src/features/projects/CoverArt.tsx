import { useState } from "react";
import { Skeleton } from "@/components/ui/skeleton";
import { cn } from "@/lib/utils";

/**
 * Not every Project has art, and a URL that is present can still fail to load
 * — a search result's is a guess that may lead nowhere. Both cases fall back
 * to a sleeve of the same size, which keeps rows and headers aligned.
 *
 * Art arrives slowly: the archive answers with two uncacheable redirects
 * before the image, a second or more per cover. Until it lands a skeleton
 * pulses, so a wait reads as loading rather than missing, and the image fades
 * in. The skeleton sits beside the image rather than being its background
 * because a browser paints its broken-image placeholder over a pending image.
 */
export function CoverArt({
  url,
  title,
  large = false,
}: {
  url: string | null;
  title: string;
  large?: boolean;
}) {
  if (url === null) return <Sleeve title={title} large={large} />;

  // A new URL is a new image: remount so it starts loading again rather than
  // inheriting the last one's loaded or missing state.
  return <LoadingCoverArt key={url} url={url} title={title} large={large} />;
}

const tileClass = (large: boolean) =>
  cn("relative block flex-none overflow-hidden rounded-sm", large ? "size-28" : "size-14");

function LoadingCoverArt({ url, title, large }: { url: string; title: string; large: boolean }) {
  const [status, setStatus] = useState<"loading" | "loaded" | "missing">("loading");

  if (status === "missing") return <Sleeve title={title} large={large} />;

  return (
    <span className={tileClass(large)}>
      {status === "loading" && <Skeleton className="absolute inset-0 rounded-none" />}
      <img
        // Transparent text hides the alt text some browsers draw while loading.
        className={cn(
          "relative block size-full object-cover text-transparent transition-opacity duration-200 ease-out motion-reduce:transition-none",
          status === "loaded" ? "opacity-100" : "opacity-0",
        )}
        src={url}
        alt={`Cover art for ${title}`}
        // A header's art is the one thing on its page, so it goes first rather
        // than waiting its turn; a list's rows can wait until they are near.
        loading={large ? "eager" : "lazy"}
        fetchPriority={large ? "high" : "auto"}
        onLoad={() => setStatus("loaded")}
        onError={() => setStatus("missing")}
      />
    </span>
  );
}

/**
 * What a record without a picture sleeve comes in: a plain paper sleeve with a
 * die-cut hole, the label showing through it, and the title stamped across
 * the top. Decorative — the title is always written out beside it.
 */
function Sleeve({ title, large }: { title: string; large: boolean }) {
  return (
    <span className={cn(tileClass(large), "bg-sleeve text-ink shadow-sm")} aria-hidden="true">
      <span
        className={cn(
          "absolute inset-x-1 top-0.5 truncate text-center font-display leading-tight",
          large ? "top-1.5 text-base" : "text-[0.5rem]",
        )}
      >
        {title}
      </span>
      {/* The hole: the label inside, its edge shadowed by the paper's cut. */}
      <span className="absolute top-1/2 left-1/2 grid size-1/2 -translate-1/2 place-items-center rounded-full bg-oxblood shadow-[inset_0_1px_3px_rgb(0_0_0/0.6)]">
        <span className="size-1/6 rounded-full bg-ink" />
      </span>
    </span>
  );
}
