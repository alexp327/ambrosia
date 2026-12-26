import { clsx, type ClassValue } from "clsx";
import { extendTailwindMerge } from "tailwind-merge";

/** Tells the merge about the theme's own names (index.css), so they override as Tailwind's do. */
const twMerge = extendTailwindMerge({
  extend: {
    theme: {
      "font-weight": ["strong"],
      radius: ["chip", "panel"],
      spacing: ["bar", "sidebar"],
    },
  },
});

/** Merges class names, letting a later Tailwind utility override an earlier one. */
export function cn(...inputs: ClassValue[]) {
  return twMerge(clsx(inputs));
}
