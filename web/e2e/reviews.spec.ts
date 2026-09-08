import { expect, test, type Page } from "@playwright/test";

/**
 * The journeys a reviewer actually performs, against seeded fixture data: the
 * database is not empty when these start, and they must not assume it is.
 *
 * Serial and in one file on purpose. The stack has one database, and these
 * steps hand state to each other the way a person's session does — deleting a
 * fixture Review is what frees its Project up to be reviewed again.
 */
test.describe.configure({ mode: "serial" });

// Seeded by the migrator. See Ambrosia.Api/Data/FixtureData.cs.
const illmatic = { artist: "Nas", title: "Illmatic" };
const acidRap = { artist: "Chance the Rapper", title: "Acid Rap" };

/**
 * A row is found by the title a reviewer reads, not by the link's accessible
 * name: the link wraps an `<article>`, and a browser computes no name for it.
 * That is worth fixing in the app; until it is, naming the link here would be
 * asserting something no screen reader can see either.
 */
const rowFor = (page: Page, title: string) =>
  page.getByRole("link").filter({ has: page.getByRole("heading", { name: title }) });

test("the list shows the seeded reviews", async ({ page }) => {
  await page.goto("/");

  await expect(page.getByRole("heading", { name: "Ambrosia" })).toBeVisible();
  await expect(page.getByRole("heading", { name: illmatic.title })).toBeVisible();
  await expect(page.getByRole("heading", { name: acidRap.title })).toBeVisible();
});

test("filtering narrows the list to what was typed", async ({ page }) => {
  await page.goto("/");

  await page.getByLabel("Filter by artist or title").fill(illmatic.artist);

  await expect(page.getByRole("heading", { name: illmatic.title })).toBeVisible();
  await expect(page.getByRole("heading", { name: acidRap.title })).toBeHidden();
});

test("editing a review shows the new rating straight away", async ({ page }) => {
  await page.goto("/");
  await rowFor(page, illmatic.title).click();

  await page.getByRole("button", { name: "Edit" }).click();
  await page.getByLabel("Rating").fill("7");
  await page.getByRole("button", { name: "Save" }).click();

  await expect(page.getByText("7/10")).toBeVisible();

  // And the list it came from, which the edit invalidated.
  await page.getByRole("link", { name: "← All reviews" }).click();
  await expect(rowFor(page, illmatic.title)).toContainText("7");
});

test("deleting a review asks first, then removes it from the list", async ({ page }) => {
  await page.goto("/");
  await rowFor(page, illmatic.title).click();

  await page.getByRole("button", { name: "Delete" }).click();
  await expect(page.getByRole("alert")).toContainText("This cannot be undone.");
  await page.getByRole("button", { name: "Yes, delete it" }).click();

  await expect(page).toHaveURL(/\/$/);
  await expect(page.getByRole("heading", { name: illmatic.title })).toBeHidden();
});

test("creating a review lands back in a list that already contains it", async ({ page }) => {
  await page.goto("/reviews/new");

  // Free again, because the journey above deleted its Review.
  await page.getByRole("button", { name: new RegExp(illmatic.title) }).click();
  await page.getByLabel("Rating").fill("10");
  await page.getByRole("button", { name: "Save review" }).click();

  await expect(page).toHaveURL(/\/$/);
  await expect(rowFor(page, illmatic.title)).toContainText("10");
});

test("reviewing something twice takes the reviewer to the review they wrote", async ({ page }) => {
  await page.goto("/reviews/new");

  await page.getByRole("button", { name: new RegExp(acidRap.title) }).click();
  await page.getByRole("button", { name: "Save review" }).click();

  // Not a dead end: the conflict names the existing Review, and the app goes
  // there rather than reporting a failure.
  await expect(page).toHaveURL(/\/reviews\/[0-9a-f-]{36}$/);
  await expect(page.getByRole("heading", { name: acidRap.title })).toBeVisible();
});
