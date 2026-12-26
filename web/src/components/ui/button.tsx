import * as React from "react";
import { cva, type VariantProps } from "class-variance-authority";
import { Slot } from "radix-ui";
import { cn } from "@/lib/utils";

const buttonVariants = cva(
  "inline-flex shrink-0 items-center justify-center gap-2 rounded-xl text-[0.9375rem] font-semibold whitespace-nowrap transition-colors motion-reduce:transition-none disabled:pointer-events-none disabled:opacity-50 [&_svg]:pointer-events-none [&_svg]:shrink-0 [&_svg:not([class*='size-'])]:size-4.5",
  {
    variants: {
      variant: {
        default: "bg-primary text-primary-foreground hover:bg-primary-hover",
        destructive: "bg-destructive text-destructive-foreground hover:bg-destructive/90",
        // A form control that opens something, outlined like the fields beside it.
        outline: "border border-input bg-card font-normal hover:bg-secondary",
        secondary: "bg-secondary text-secondary-foreground hover:bg-border",
        // A list's toolbar and lone icons: quieter than anything with a colour.
        chip: "rounded-chip bg-card text-sm font-medium hover:bg-secondary [&_svg]:text-muted-foreground",
        ghost: "text-muted-foreground hover:bg-accent hover:text-accent-foreground",
        link: "text-primary underline-offset-4 hover:underline",
      },
      size: {
        // None under 44px: comfortably tappable on a phone, which comes first.
        default: "h-11.5 px-5",
        chip: "h-11 px-3.5",
        // The height of an input, for a control in a row of them.
        field: "h-12.5 px-3.5 text-base",
        icon: "size-11.5 [&_svg]:text-foreground",
      },
    },
    defaultVariants: {
      variant: "default",
      size: "default",
    },
  },
);

function Button({
  className,
  variant = "default",
  size = "default",
  asChild = false,
  ...props
}: React.ComponentProps<"button"> &
  VariantProps<typeof buttonVariants> & {
    asChild?: boolean;
  }) {
  const Comp = asChild ? Slot.Root : "button";

  return (
    <Comp
      data-slot="button"
      data-variant={variant}
      data-size={size}
      className={cn(buttonVariants({ variant, size, className }))}
      {...props}
    />
  );
}

export { Button };
