import { clerkSetup } from "@clerk/testing/playwright";

/**
 * Fetches a Clerk testing token once for the run, from the publishable and
 * secret keys in the environment, so the development instance's bot
 * protection lets the journeys' sign-ins through.
 */
export default async function globalSetup(): Promise<void> {
  await clerkSetup();
}
