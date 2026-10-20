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

type Request = Page["request"];

/**
 * The API as the signed-in page would call it. `page.request` shares the
 * page's cookies, but the API takes only a bearer token, so each call carries
 * a fresh one from the page's Clerk session: Clerk's tokens last about a
 * minute, and a journey can run longer than that.
 */
export function signedInApi(page: Page) {
  const withToken = async <O extends { headers?: Record<string, string> }>(options: O | undefined) => {
    // A journey may call this before it opens a page, when Clerk isn't loaded.
    if (page.url() === "about:blank") await page.goto("/");
    await clerk.loaded({ page });
    const token = await page.evaluate(() =>
      (window as unknown as { Clerk: { session: { getToken(): Promise<string | null> } | null } }).Clerk.session?.getToken(),
    );
    if (!token) throw new Error("The page has no signed-in Clerk session to call the API with.");
    return { ...options, headers: { ...options?.headers, Authorization: `Bearer ${token}` } };
  };
  return {
    get: async (url: string, options?: Parameters<Request["get"]>[1]) => page.request.get(url, await withToken(options)),
    post: async (url: string, options?: Parameters<Request["post"]>[1]) => page.request.post(url, await withToken(options)),
    delete: async (url: string, options?: Parameters<Request["delete"]>[1]) => page.request.delete(url, await withToken(options)),
  };
}

function required(name: string): string {
  const value = process.env[name];
  if (value === undefined || value === "") throw new Error(`${name} is required to run the journeys.`);
  return value;
}
