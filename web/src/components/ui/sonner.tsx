import type { CSSProperties } from "react";
import { Toaster as Sonner, type ToasterProps } from "sonner";

/**
 * Dark always, because the app is (ADR-0010), so no theme provider to ask. The
 * toast itself is the app inverted, light with dark text, so it stands off any
 * page or cover it lands on. Sonner's own stylesheet drops its slide for
 * nothing under `prefers-reduced-motion`.
 */
function Toaster(props: ToasterProps) {
  return (
    <Sonner
      theme="dark"
      className="toaster group font-sans!"
      style={
        {
          "--normal-bg": "var(--color-foreground)",
          "--normal-text": "var(--color-background)",
          "--normal-border": "var(--color-foreground)",
          "--border-radius": "var(--radius-xl)",
        } as CSSProperties
      }
      toastOptions={{ classNames: { title: "text-sm font-semibold", description: "text-background!" } }}
      {...props}
    />
  );
}

export { Toaster };
