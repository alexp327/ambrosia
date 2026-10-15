import { ChevronUpIcon } from "lucide-react";

/** Marks a priority entry wherever it's listed or opened, whatever the sort. */
export function PriorityChip() {
  return (
    <span role="img" aria-label="Priority" title="Priority" className="inline-flex align-middle text-primary">
      <ChevronUpIcon className="size-5" strokeWidth={3} />
    </span>
  );
}
