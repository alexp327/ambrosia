import type { ComponentProps, ReactNode } from "react";
import { SearchIcon } from "lucide-react";
import { Input } from "@/components/ui/input";
import { cn } from "@/lib/utils";

/**
 * A search box, wherever there is one: borderless on the surface until it has
 * the focus, with room at its end for a button of its own.
 */
export function SearchField({
  className,
  inputClassName,
  children,
  ...props
}: Omit<ComponentProps<typeof Input>, "type"> & { inputClassName?: string; children?: ReactNode }) {
  return (
    <div className={cn("relative", className)}>
      <SearchIcon
        aria-hidden="true"
        className="pointer-events-none absolute inset-y-0 left-4 my-auto size-5 text-muted-foreground"
        strokeWidth={1.8}
      />
      <Input type="search" className={cn("h-12 border-transparent pl-11.5", children !== undefined && "pr-26", inputClassName)} {...props} />
      {children !== undefined && <div className="absolute inset-y-0 right-0.5 flex items-center">{children}</div>}
    </div>
  );
}
