import type { ComponentProps } from "react";
import { cn } from "@/lib/utils";

/**
 * A screen's heading, on the line the account menu ends: it keeps clear of the
 * menu on the right, and is as tall as it.
 */
export function PageTitle({ className, ...props }: ComponentProps<"h1">) {
  return (
    <h1
      className={cn(
        "mb-4 flex min-h-11 items-center pr-14 text-[1.75rem] leading-[1.15] font-strong tracking-tight md:text-[2.125rem]",
        className,
      )}
      {...props}
    />
  );
}
