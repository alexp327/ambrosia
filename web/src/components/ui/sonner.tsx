import type { CSSProperties } from "react";
import { Toaster as Sonner, type ToasterProps } from "sonner";

/**
 * Dark always, because the app is (ADR-0010) — so no theme provider to ask.
 * Toasts sit on the popover surface, and Sonner's own stylesheet drops its
 * slide for nothing under `prefers-reduced-motion`.
 */
function Toaster(props: ToasterProps) {
  return (
    <Sonner
      theme="dark"
      className="toaster group"
      style={
        {
          "--normal-bg": "var(--color-popover)",
          "--normal-text": "var(--color-popover-foreground)",
          "--normal-border": "var(--color-border)",
          "--border-radius": "var(--radius-md)",
        } as CSSProperties
      }
      toastOptions={{ classNames: { title: "font-display text-lg font-normal tracking-wide" } }}
      {...props}
    />
  );
}

export { Toaster };
