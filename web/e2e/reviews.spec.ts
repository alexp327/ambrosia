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
// Offered by the fixture catalogue, with no Project of its own until a journey
// below saves one. See Catalog/FixtureCatalog.cs.
const unreviewed = { artist: "Fixture Ensemble", title: "Something Nobody Has Reviewed" };

/** A row is its link, found by the name a screen reader announces for it. */
const rowFor = (page: Page, title: string) => page.getByRole("link", { name: title });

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
  await page.getByRole("switch", { name: "Needs a redux review" }).check();
  await page.getByRole("button", { name: "Save" }).click();

  await expect(page.getByText("Saved to the record")).toBeVisible();
  await expect(page.getByText("7/10")).toBeVisible();
  const redux = page.getByRole("term").filter({ hasText: "Needs a redux review" });
  await expect(redux.locator("xpath=following-sibling::dd[1]")).toHaveText("Yes");

  // And the list it came from, which the edit invalidated.
  await page.getByRole("link", { name: "← All reviews" }).click();
  await expect(rowFor(page, illmatic.title)).toContainText("7");
});

test("deleting a review asks first, then removes it from the list", async ({ page }) => {
  await page.goto("/");
  await rowFor(page, illmatic.title).click();

  await page.getByRole("button", { name: "Delete" }).click();
  const dialog = page.getByRole("alertdialog");
  await expect(dialog).toContainText("This cannot be undone.");
  await dialog.getByRole("button", { name: "Yes, delete it" }).click();

  await expect(page).toHaveURL(/\/$/);
  await expect(page.getByText("Pulled from the shelf")).toBeVisible();
  await expect(page.getByRole("heading", { name: illmatic.title })).toBeHidden();
});

/**
 * The stack answers searches from the fixture catalogue, not MusicBrainz: a
 * journey that depended on a service failing one call in four would fail at
 * random. See ADR-0009 and AMBROSIA_CATALOG_SOURCE in docker-compose.yml.
 */
const search = async (page: Page, text: string) => {
  await page.getByLabel("Search by artist or title").fill(text);
  await page.getByRole("button", { name: "Search" }).click();
};

test("creating a review lands back in a list that already contains it", async ({ page }) => {
  await page.goto("/reviews/new");

  // Free again, because the journey above deleted its Review.
  await search(page, illmatic.title);
  // Art helps pick the right release, and confirms it once picked.
  const art = page.getByRole("img", { name: `Cover art for ${illmatic.title}` });
  await expect(art).toBeVisible();
  await page.getByRole("button", { name: new RegExp(illmatic.title) }).click();
  await expect(art).toBeVisible();
  await page.getByLabel("Rating").fill("10");
  await page.getByRole("button", { name: "Save review" }).click();

  await expect(page).toHaveURL(/\/$/);
  await expect(page.getByText("Saved to the record")).toBeVisible();
  await expect(rowFor(page, illmatic.title)).toContainText("10");
});

test("reviewing something the catalogue has no project for creates one", async ({ page }) => {
  await page.goto("/reviews/new");

  await search(page, unreviewed.title);
  await page.getByRole("button", { name: new RegExp(unreviewed.title) }).click();
  await page.getByLabel("Rating").fill("6");
  await page.getByRole("button", { name: "Save review" }).click();

  // No Project existed for this until the first time it was saved: the
  // metadata on the row is the candidate's, copied at save time.
  await expect(rowFor(page, unreviewed.title)).toContainText(unreviewed.artist);

  // Unreviewed again, so the next project's run can review it as well.
  await rowFor(page, unreviewed.title).click();
  await page.getByRole("button", { name: "Delete" }).click();
  await page.getByRole("alertdialog").getByRole("button", { name: "Yes, delete it" }).click();
  await expect(rowFor(page, unreviewed.title)).toBeHidden();
});

test("something already reviewed is offered as the review that exists", async ({ page }) => {
  await page.goto("/reviews/new");

  await search(page, acidRap.title);

  // Not a dead end and not an error: the chooser says so while the reviewer can
  // still change their mind, and takes them to what they already wrote.
  const existing = page.getByRole("link", { name: new RegExp(acidRap.title) });
  await expect(existing).toContainText("Already reviewed");
  await existing.click();

  await expect(page).toHaveURL(/\/reviews\/[0-9a-f-]{36}$/);
  await expect(page.getByRole("heading", { name: acidRap.title })).toBeVisible();
});
