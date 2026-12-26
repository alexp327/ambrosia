import type { ComponentProps } from "react";
import { cn } from "@/lib/utils";

/**
 * The width and side margins every screen's content shares, and the save bar
 * with it, so what is docked lines up with what scrolls.
 */
export function Column({ className, ...props }: ComponentProps<"div">) {
  return (
    <div
      className={cn(
        "mx-auto w-full max-w-280 pr-[max(1rem,env(safe-area-inset-right))] pl-[max(1rem,env(safe-area-inset-left))] md:px-10",
        className,
      )}
      {...props}
    />
  );
}
