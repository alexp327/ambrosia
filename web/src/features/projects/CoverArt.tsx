import { useState } from "react";
import { DiscIcon } from "lucide-react";
import { Skeleton } from "@/components/ui/skeleton";
import { cn } from "@/lib/utils";

/**
 * Not every Project has art, and a URL that is present can still fail to load
 * — a search result's is a guess that may lead nowhere. Both cases fall back
 * to a plain tile of the same size, which keeps rows and headers aligned.
 *
 * Art arrives slowly: the archive answers with two uncacheable redirects
 * before the image, a second or more per cover. Until it lands a skeleton
 * pulses, so a wait reads as loading rather than missing, and the image fades
 * in. The skeleton sits beside the image rather than being its background
 * because a browser paints its broken-image placeholder over a pending image.
 *
 * `className` sizes it, and sets its corners. `eager` is for the one cover a
 * page is about.
 */
export function CoverArt({
  url,
  title,
  className,
  eager = false,
}: {
  url: string | null;
  title: string;
  className?: string;
  eager?: boolean;
}) {
  if (url === null) return <NoArt className={className} />;

  // A new URL is a new image: remount so it starts loading again rather than
  // inheriting the last one's loaded or missing state.
  return <LoadingCoverArt key={url} url={url} title={title} className={className} eager={eager} />;
}

const tileClass = "relative block aspect-square flex-none overflow-hidden bg-secondary";

function LoadingCoverArt({
  url,
  title,
  className,
  eager,
}: {
  url: string;
  title: string;
  className?: string;
  eager: boolean;
}) {
  const [status, setStatus] = useState<"loading" | "loaded" | "missing">("loading");

  if (status === "missing") return <NoArt className={className} />;

  return (
    <span className={cn(tileClass, className)}>
      {status === "loading" && <Skeleton className="absolute inset-0 rounded-none bg-border" />}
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
        loading={eager ? "eager" : "lazy"}
        fetchPriority={eager ? "high" : "auto"}
        onLoad={() => setStatus("loaded")}
        onError={() => setStatus("missing")}
      />
    </span>
  );
}

/** Decorative: the title is always written out beside it. */
function NoArt({ className }: { className?: string }) {
  return (
    <span className={cn(tileClass, "grid place-items-center text-input", className)} aria-hidden="true">
      <DiscIcon className="size-[32%] *:[vector-effect:non-scaling-stroke]" strokeWidth={1.5} />
    </span>
  );
}
