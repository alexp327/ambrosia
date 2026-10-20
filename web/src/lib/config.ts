/**
 * Configuration read when the page loads, not baked in at build: one web image
 * ships to staging and production, which sign in against different Clerk
 * instances. `/config.js` sets it before the app's own script runs; nginx
 * writes it from the container's environment, and `npm run dev` from the
 * shell's.
 */
declare global {
  interface Window {
    __AMBROSIA_CONFIG__?: { clerkPublishableKey?: string };
  }
}

export const clerkPublishableKey = window.__AMBROSIA_CONFIG__?.clerkPublishableKey ?? "";
