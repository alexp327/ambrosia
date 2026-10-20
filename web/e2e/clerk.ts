import { createClerkClient } from "@clerk/backend";
import { clerk } from "@clerk/testing/playwright";
import type { Page } from "@playwright/test";

/** Where the browser keeps the test User's session between the setup and the journeys. */
export const signedInState = "playwright/.auth/test-user.json";

/**
 * The journeys sign in as one dedicated User on Clerk's development instance,
 * named by ID: the same ID the stack's fixtures were seeded into, so the
 * library they see is the seeded one. No password: the secret key mints a
 * one-off sign-in ticket for that User, which the page redeems the way an
 * emailed sign-in link would.
 */
export async function signInAsTestUser(page: Page): Promise<void> {
  const backend = createClerkClient({ secretKey: required("CLERK_SECRET_KEY") });
  const { token } = await backend.signInTokens.createSignInToken({
    userId: required("E2E_CLERK_USER_ID"),
    expiresInSeconds: 120,
  });

  // The helper needs Clerk loaded, and signed out the app renders only the
  // sign-in screen, which loads it.
  await page.goto("/");
  await clerk.signIn({ page, signInParams: { strategy: "ticket", ticket: token } });
}

function required(name: string): string {
  const value = process.env[name];
  if (value === undefined || value === "") throw new Error(`${name} is required to run the journeys.`);
  return value;
}
