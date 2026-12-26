import type { ComponentProps } from "react";
import type { ClerkProvider } from "@clerk/react";

/**
 * Clerk's sign-in and account menu in the app's own theme, through the theming
 * it supports: the tokens in index.css by name, so they still live once. The
 * account button is drawn at 32px and takes a 44px tap.
 */
export const appearance: ComponentProps<typeof ClerkProvider>["appearance"] = {
  variables: {
    colorPrimary: "var(--color-primary)",
    colorPrimaryForeground: "var(--color-primary-foreground)",
    colorBackground: "var(--color-card)",
    colorForeground: "var(--color-foreground)",
    colorMuted: "var(--color-secondary)",
    colorMutedForeground: "var(--color-muted-foreground)",
    colorNeutral: "var(--color-foreground)",
    colorInput: "var(--color-background)",
    colorInputForeground: "var(--color-foreground)",
    colorBorder: "var(--color-input)",
    colorRing: "var(--color-ring)",
    colorDanger: "var(--color-destructive)",
    fontFamily: "var(--font-sans)",
    // A length, because Clerk does arithmetic on it: --radius-chip.
    borderRadius: "0.625rem",
  },
  elements: {
    userButtonTrigger: { width: "2.75rem", height: "2.75rem", borderRadius: "9999px" },
    userButtonAvatarBox: { width: "2rem", height: "2rem" },
  },
};
