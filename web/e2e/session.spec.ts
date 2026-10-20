import { expect, test, type Page } from "@playwright/test";
import { signInAsTestUser } from "./clerk";

/**
 * Signing in and out. Run after every other journey, in a browser of its own:
 * signing out ends the session the other journeys share.
 */
test.describe.configure({ mode: "serial" });

const signInScreen = (page: Page) => page.getByRole("heading", { name: /sign in/i });
const sections = (page: Page) => page.getByRole("navigation", { name: "Sections" });

test("signed out, the app shows only sign-in", async ({ page }) => {
  await page.goto("/");

  await expect(signInScreen(page)).toBeVisible();
  await expect(sections(page)).toBeHidden();
  // Not even the list's request: the app never asks the API for a library
  // it has no token for.
  await expect(page.getByRole("list", { name: "Reviews" })).toBeHidden();
});

test("signing out from the header's account menu returns to sign-in", async ({ page }) => {
  await signInAsTestUser(page);
  await page.goto("/");
  await expect(sections(page)).toBeVisible();

  await page.getByRole("button", { name: /open user/i }).click();
  await page
    .getByRole("menuitem", { name: "Sign out" })
    .or(page.getByRole("button", { name: "Sign out" }))
    .click();

  await expect(signInScreen(page)).toBeVisible();
  await expect(sections(page)).toBeHidden();
});
