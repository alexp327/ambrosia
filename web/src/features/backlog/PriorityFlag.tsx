import { ArrowUpIcon } from "lucide-react";
import { cn } from "@/lib/utils";

/** Marks a priority entry wherever it's listed or opened, whatever the sort. */
export function PriorityFlag({ id, className }: { id?: string; className?: string }) {
  return (
    <span
      id={id}
      role="img"
      aria-label="Priority"
      className={cn("inline-flex shrink-0 items-center gap-1 text-[0.8125rem] font-semibold text-primary", className)}
    >
      <ArrowUpIcon aria-hidden="true" className="size-3.5" strokeWidth={2.2} />
      Priority
    </span>
  );
}
