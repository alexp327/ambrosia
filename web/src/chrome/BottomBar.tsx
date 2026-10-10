import { Archive, Inbox, ListMusic, Search } from "lucide-react";
import type { ReactNode } from "react";
import { Link, useLocation } from "react-router";
import { Badge } from "@/components/ui/badge";
import { cn } from "@/lib/utils";
import { backlogCount } from "../features/backlog/backlog";
import { useBacklog } from "../features/backlog/queries";
import { useReviews } from "../features/reviews/queries";
import { reduxQueue } from "../features/reviews/reduxQueue";
import { activeTab, type Tab } from "./tabs";
import { useTextEntryFocus } from "./useTextEntryFocus";

/**
 * The persistent navigation, floating where a thumb reaches it. On a phone it
 * steps aside while the reader is typing, so it never sits between the keyboard
 * and the field — or the Save button under it. A desktop has no on-screen
 * keyboard to make room for, so there it stays. Pages leave room for it at the
 * bottom (see App), so it never hides the end of one either.
 *
 * The Backlog and Redux Queue tabs' badges count them from queries other
 * screens share, so they cost no extra fetch and follow a change as soon as
 * those refetch.
 */
export function BottomBar() {
  const { pathname, state } = useLocation();
  const typing = useTextEntryFocus();
  const active = activeTab(pathname, state);
  const { data: reviews } = useReviews();
  const reduxQueueSize = reviews === undefined ? 0 : reduxQueue(reviews).length;
  const { data: backlog } = useBacklog();
  const backlogSize = backlog?.length ?? 0;

  return (
    <div className="pointer-events-none fixed inset-x-0 bottom-[max(1rem,env(safe-area-inset-bottom))] z-40 flex justify-center">
      <nav
        aria-label="Sections"
        className={cn(
          "pointer-events-auto flex items-end gap-6 rounded-full border border-brass bg-card/95 px-6 pt-1 pb-1.5 shadow-lg shadow-black/50 backdrop-blur",
          // Under reduced motion it fades where it would have slid. Visibility
          // goes last, so a hidden bar is also out of the tab order.
          "transition-[opacity,visibility] duration-300 motion-safe:transition-[translate,opacity,visibility]",
          typing && "max-md:invisible max-md:opacity-0 max-md:motion-safe:translate-y-[calc(100%+2rem)]",
        )}
      >
        <BarLink to="/" tab="reviews" active={active} className="pt-1">
          <ListMusic aria-hidden className="size-6" />
          Reviews
        </BarLink>
        {/* Where everything starts: the one action raised above the rest. */}
        <BarLink to="/search" tab="search" active={active} className="group">
          <span className="-mt-5 flex size-12 items-center justify-center rounded-full bg-primary text-primary-foreground ring-4 ring-background shadow-lg shadow-black/50 group-aria-[current=page]:shadow-[0_0_20px_--alpha(var(--color-primary)/60%)]">
            <Search aria-hidden className="size-6" />
          </span>
          Search
        </BarLink>
        <BarLink to="/backlog" tab="backlog" active={active} className="pt-1">
          <span className="relative">
            <Inbox aria-hidden className="size-6" />
            <CountBadge count={backlogSize} />
          </span>
          {/* Heard as "Backlog (3 in the Backlog)", in the footer's words. */}
          Backlog{backlogSize > 0 && <span className="sr-only"> ({backlogCount(backlogSize)})</span>}
        </BarLink>
        <BarLink to="/redux" tab="reduxQueue" active={active} className="pt-1">
          <span className="relative">
            <Archive aria-hidden className="size-6" />
            <CountBadge count={reduxQueueSize} />
          </span>
          {/* The badge sits before the name in the markup, so a screen reader
              hears the count here instead: "Crate (2)". */}
          Crate{reduxQueueSize > 0 && <span className="sr-only"> ({reduxQueueSize})</span>}
        </BarLink>
      </nav>
    </div>
  );
}

/**
 * How many are waiting, over a tab's icon, and nothing when none are. Hidden
 * from a screen reader, which hears the count in the tab's name instead.
 */
function CountBadge({ count }: { count: number }) {
  if (count === 0) return null;
  return (
    <Badge aria-hidden className="absolute -top-1.5 -right-3 h-4 min-w-4 px-1 tabular-nums">
      {count}
    </Badge>
  );
}

/** An icon over a small label, marked as the current page when it is. */
function BarLink({
  to,
  tab,
  active,
  className,
  children,
}: {
  to: string;
  tab: Tab;
  active: Tab;
  className?: string;
  children: ReactNode;
}) {
  return (
    <Link
      to={to}
      aria-current={tab === active ? "page" : undefined}
      className={cn(
        "flex flex-col items-center gap-0.5 rounded-sm px-2 text-xs text-muted-foreground hover:text-foreground aria-[current=page]:text-primary",
        className,
      )}
    >
      {children}
    </Link>
  );
}
