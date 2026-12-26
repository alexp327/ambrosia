import type { ReactNode } from "react";
import type { LucideIcon } from "lucide-react";

/** Where a list would be, when there is nothing to list: what that means, and what to do about it. */
export function EmptyState({ Icon, title, children }: { Icon: LucideIcon; title: string; children?: ReactNode }) {
  return (
    <div className="flex flex-col items-center gap-2 py-14 text-center text-muted-foreground">
      <Icon aria-hidden="true" className="mb-2 size-9 text-input" strokeWidth={1.4} />
      <p className="text-lg font-semibold tracking-tight text-foreground">{title}</p>
      {children}
    </div>
  );
}
