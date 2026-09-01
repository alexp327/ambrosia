import { useEffect, useState } from "react";

/**
 * Loads something from the API once and holds it: the value, or the message to
 * show instead. Every screen loads exactly the same way, and a screen the
 * reviewer navigates away from mid-request must not report the abort as a
 * failed load.
 *
 * `load` has to be stable — a module-level function, or one from `useCallback`
 * — or the effect reloads on every render.
 */
export function useLoaded<T>(load: (signal: AbortSignal) => Promise<T>) {
  const [value, setValue] = useState<T | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    load(controller.signal)
      .then(setValue)
      .catch((cause: unknown) => {
        if (controller.signal.aborted) return;
        setError(cause instanceof Error ? cause.message : String(cause));
      });
    return () => controller.abort();
  }, [load]);

  return { value, error, setValue };
}
