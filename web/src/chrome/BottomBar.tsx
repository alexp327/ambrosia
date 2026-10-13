import { Inbox, ListMusic, Search } from "lucide-react";
import type { ReactNode } from "react";
import { Link, useLocation } from "react-router";
import { cn } from "@/lib/utils";
import { activeTab, type Tab } from "./tabs";
import { useTextEntryFocus } from "./useTextEntryFocus";

/**
 * The persistent navigation, floating where a thumb reaches it. On a phone it
 * steps aside while the reader is typing, so it never sits between the keyboard
 * and the field — or the Save button under it. A desktop has no on-screen
 * keyboard to make room for, so there it stays. Pages leave room for it at the
 * bottom (see App), so it never hides the end of one either.
 */
export function BottomBar() {
  const { pathname, state } = useLocation();
  const typing = useTextEntryFocus();
  const active = activeTab(pathname, state);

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
        <BarLink to="/" tab="reviews" active={active}>
          <ListMusic aria-hidden className="size-6" />
          Reviews
        </BarLink>
        <BarLink to="/search" tab="search" active={active}>
          <Search aria-hidden className="size-6" />
          Search
        </BarLink>
        <BarLink to="/backlog" tab="backlog" active={active}>
          <Inbox aria-hidden className="size-6" />
          Backlog
        </BarLink>
      </nav>
    </div>
  );
}

/** An icon over a small label, marked as the current page when it is. */
function BarLink({
  to,
  tab,
  active,
  children,
}: {
  to: string;
  tab: Tab;
  active: Tab;
  children: ReactNode;
}) {
  return (
    <Link
      to={to}
      aria-current={tab === active ? "page" : undefined}
      className="flex flex-col items-center gap-0.5 rounded-sm px-2 pt-1 text-xs text-muted-foreground hover:text-foreground aria-[current=page]:text-primary"
    >
      {children}
    </Link>
  );
}
