import { expect, test as setup } from "@playwright/test";
import { signedInState, signInAsTestUser } from "./clerk";

/**
 * Signs in once and hands the session to every journey, which start signed in
 * the way a returning User does.
 */
setup("sign in as the e2e test User", async ({ page }) => {
  await signInAsTestUser(page);

  await page.goto("/");
  await expect(page.getByRole("navigation", { name: "Sections" })).toBeVisible();
  await page.context().storageState({ path: signedInState });
});
