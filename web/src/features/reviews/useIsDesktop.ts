import { useSyncExternalStore } from "react";

// The same breakpoint the bottom bar treats as a phone's.
const desktopQuery = "(min-width: 768px)";

/**
 * Whether the screen is wide enough for a popover. Pickers open in a bottom
 * sheet on a phone, where a thumb reaches it, and in a popover on a desktop,
 * where a sheet would cover what it belongs to.
 */
export function useIsDesktop(): boolean {
  return useSyncExternalStore(
    (onChange) => {
      const query = window.matchMedia(desktopQuery);
      query.addEventListener("change", onChange);
      return () => query.removeEventListener("change", onChange);
    },
    () => window.matchMedia(desktopQuery).matches,
  );
}
