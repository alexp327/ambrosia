import { ChevronUpIcon } from "lucide-react";

/** Marks a priority entry wherever it's listed or opened, whatever the sort. */
export function PriorityChip() {
  return (
    <span
      role="img"
      aria-label="Priority"
      title="Priority"
      className="inline-flex size-6 shrink-0 items-center justify-center rounded-full bg-primary align-middle text-primary-foreground"
    >
      <ChevronUpIcon className="size-4" strokeWidth={3} />
    </span>
  );
}
