import { ChartNoAxesColumnIcon, InboxIcon, ListMusicIcon, SearchIcon, type LucideIcon } from "lucide-react";
import { Link, useLocation } from "react-router";
import { cn } from "@/lib/utils";
import { activeTab, type Tab } from "./tabs";
import { useTextEntryFocus } from "./useTextEntryFocus";

const sections: { to: string; tab: Tab; label: string; Icon: LucideIcon }[] = [
  { to: "/", tab: "reviews", label: "Reviews", Icon: ListMusicIcon },
  { to: "/search", tab: "search", label: "Search", Icon: SearchIcon },
  { to: "/backlog", tab: "backlog", label: "Backlog", Icon: InboxIcon },
  { to: "/stats", tab: "stats", label: "Stats", Icon: ChartNoAxesColumnIcon },
];

/**
 * The persistent navigation: a bar docked to the bottom of a phone, where a
 * thumb reaches it, and a sidebar on a desktop. On a phone it steps aside
 * while the reader is typing, so it never sits between the keyboard and the
 * field, and gives its place up to a form's own bar (`SaveBar`). A desktop has
 * room for both, so there it stays. Pages leave room for it at the bottom (see
 * App), so it never hides the end of one either.
 */
export function Sections() {
  const { pathname, state } = useLocation();
  const typing = useTextEntryFocus();
  const active = activeTab(pathname, state);

  return (
    <nav
      aria-label="Sections"
      className={cn(
        "fixed inset-x-0 bottom-0 z-30 flex h-bar border-t bg-background px-[env(safe-area-inset-left)] pb-[env(safe-area-inset-bottom)]",
        "md:top-0 md:right-auto md:h-auto md:w-sidebar md:flex-col md:gap-1 md:border-t-0 md:border-r md:pt-19 md:pr-3 md:pl-[calc(0.75rem+env(safe-area-inset-left))]",
        // Under reduced motion it fades where it would have slid. Visibility
        // goes last, so a hidden bar is also out of the tab order.
        "transition-[opacity,visibility] duration-300 motion-safe:transition-[translate,opacity,visibility]",
        "max-md:group-has-data-[slot=save-bar]/app:hidden",
        typing && "max-md:invisible max-md:opacity-0 max-md:motion-safe:translate-y-full",
      )}
    >
      {sections.map(({ to, tab, label, Icon }) => (
        <Link
          key={tab}
          to={to}
          aria-current={tab === active ? "page" : undefined}
          className="flex flex-1 flex-col items-center justify-center gap-1 text-xs font-medium text-muted-foreground -outline-offset-2 hover:text-foreground aria-[current=page]:text-primary md:h-11 md:flex-none md:flex-row md:justify-start md:gap-3 md:rounded-chip md:px-3 md:text-[0.9375rem] md:hover:bg-card md:aria-[current=page]:bg-primary-tint"
        >
          <Icon aria-hidden="true" className="size-5" strokeWidth={1.8} />
          {label}
        </Link>
      ))}
    </nav>
  );
}
