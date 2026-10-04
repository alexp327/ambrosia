import { defineConfig, devices } from "@playwright/test";

/**
 * End-to-end against the deployed artifact: the compose stack, with real Caddy,
 * real basic auth, real Postgres and the built frontend. Nothing here runs a
 * dev server — the point is to prove the thing that ships.
 *
 * `scripts/test-e2e.sh` boots the stack and supplies these variables.
 */
const baseURL = process.env.E2E_BASE_URL ?? "http://localhost:18081";

export default defineConfig({
  testDir: "./e2e",
  // The stack is one shared database, so journeys share it in order rather
  // than racing each other through it.
  workers: 1,
  fullyParallel: false,
  // A failure that only happens in CI has to be diagnosable from the artifacts.
  reporter: process.env.CI === undefined ? "list" : [["list"], ["html", { open: "never" }]],
  outputDir: "./test-results",
  use: {
    baseURL,
    // Basic auth the way a browser does it, because that is the deployed path.
    httpCredentials: {
      username: process.env.E2E_USER ?? "ambrosia",
      password: process.env.E2E_PASSWORD ?? "stack-test",
    },
    trace: "retain-on-failure",
    screenshot: "only-on-failure",
  },
  // Phone first, so a phone runs every journey too. The projects take turns
  // through the one database, which is why the journeys leave it as they
  // found it wherever a second run would trip over the first.
  projects: [
    { name: "chromium", use: { ...devices["Desktop Chrome"] } },
    { name: "phone", use: { ...devices["Pixel 7"] } },
  ],
});
