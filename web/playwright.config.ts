import { defineConfig, devices } from "@playwright/test";
import { signedInState } from "./e2e/clerk";

/**
 * End-to-end against the deployed artifact: the compose stack, with real Caddy,
 * real Clerk sign-in against the development instance, real Postgres and the
 * built frontend. Nothing here runs a dev server — the point is to prove the
 * thing that ships.
 *
 * `scripts/test-e2e.sh` boots the stack and supplies these variables, and the
 * Clerk keys and test User's ID the sign-in needs (see e2e/clerk.ts).
 */
const baseURL = process.env.E2E_BASE_URL ?? "http://localhost:18081";

export default defineConfig({
  testDir: "./e2e",
  globalSetup: "./e2e/global.setup.ts",
  // The stack is one shared database, so journeys share it in order rather
  // than racing each other through it.
  workers: 1,
  fullyParallel: false,
  // A failure that only happens in CI has to be diagnosable from the artifacts.
  reporter: process.env.CI === undefined ? "list" : [["list"], ["html", { open: "never" }]],
  outputDir: "./test-results",
  use: {
    baseURL,
    trace: "retain-on-failure",
    screenshot: "only-on-failure",
  },
  // Phone first, so a phone runs every journey too. The projects take turns
  // through the one database, which is why the journeys leave it as they
  // found it wherever a second run would trip over the first. Both start
  // signed in as the test User; signing out comes last, because it ends the
  // session they share.
  projects: [
    { name: "sign-in", testMatch: /sign-in\.setup\.ts/ },
    {
      name: "chromium",
      testMatch: /reviews\.spec\.ts/,
      use: { ...devices["Desktop Chrome"], storageState: signedInState },
      dependencies: ["sign-in"],
    },
    {
      name: "phone",
      testMatch: /reviews\.spec\.ts/,
      use: { ...devices["Pixel 7"], storageState: signedInState },
      dependencies: ["sign-in"],
    },
    {
      name: "session",
      testMatch: /session\.spec\.ts/,
      use: { ...devices["Desktop Chrome"] },
      dependencies: ["chromium", "phone"],
    },
  ],
});
