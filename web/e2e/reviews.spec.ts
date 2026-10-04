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
// Flagged for a Redux Review; My Iron Lung is not.
const acidRap = { artist: "Chance the Rapper", title: "Acid Rap" };
const myIronLung = { artist: "Radiohead", title: "My Iron Lung" };
// Offered by the fixture catalogue, with no Project of its own until a journey
// below saves one. See Catalog/FixtureCatalog.cs.
const unreviewed = { artist: "Fixture Ensemble", title: "Something Nobody Has Reviewed" };

/** A row is its link, found by the name a screen reader announces for it. */
const rowFor = (page: Page, title: string) => page.getByRole("link", { name: title });

/** The bar's sections, by the names a screen reader announces for them. */
const bar = (page: Page) => page.getByRole("navigation", { name: "Sections" });
const reviewsTab = (page: Page) => bar(page).getByRole("link", { name: "Reviews", exact: true });
const newReviewButton = (page: Page) => bar(page).getByRole("link", { name: "New review" });
const crateTab = (page: Page) => bar(page).getByRole("link", { name: "Crate" });

test("the list shows the seeded reviews", async ({ page }) => {
  await page.goto("/");

  await expect(page.getByRole("banner")).toContainText("Ambrosia");
  await expect(page.getByRole("heading", { name: illmatic.title })).toBeVisible();
  await expect(page.getByRole("heading", { name: acidRap.title })).toBeVisible();
});

test("the bar moves between sections and shows where the reviewer is", async ({ page }) => {
  await page.goto("/");
  await expect(reviewsTab(page)).toHaveAttribute("aria-current", "page");

  await newReviewButton(page).click();
  await expect(page).toHaveURL(/\/reviews\/new$/);
  await expect(newReviewButton(page)).toHaveAttribute("aria-current", "page");
  await expect(reviewsTab(page)).not.toHaveAttribute("aria-current");

  await reviewsTab(page).click();
  await rowFor(page, acidRap.title).click();
  // A Review is part of Reviews.
  await expect(reviewsTab(page)).toHaveAttribute("aria-current", "page");
});

test("the Crate holds only what's flagged for a redux review", async ({ page }) => {
  await page.goto("/");

  await crateTab(page).click();
  await expect(page).toHaveURL(/\/redux$/);
  await expect(crateTab(page)).toHaveAttribute("aria-current", "page");
  await expect(rowFor(page, acidRap.title)).toBeVisible();
  await expect(rowFor(page, myIronLung.title)).toBeHidden();
});

test("the footer credits its sources and its author", async ({ page }) => {
  await page.goto("/");

  const footer = page.getByRole("contentinfo");
  await expect(footer).toContainText("Data from MusicBrainz · Cover art from Cover Art Archive");
  await expect(footer).toContainText(/Cat\. No\. AMB-\S+ · \S+/);
  await expect(footer).toContainText(/\d+ Reviews? · Average \d+\.\d/);
  await expect(footer).toContainText("Alex Perry");
  await expect(footer.getByRole("link", { name: "GitHub" })).toHaveAttribute(
    "href",
    "https://github.com/alexp327",
  );
  await expect(footer.getByRole("link", { name: "LinkedIn" })).toHaveAttribute(
    "href",
    "https://www.linkedin.com/in/alexp327",
  );
});

test("on a phone the bar steps aside while a field is being typed in", async ({ page }, testInfo) => {
  test.skip(testInfo.project.name !== "phone", "the keyboard it makes room for is a phone's");
  await page.goto("/");
  const filter = page.getByLabel("Filter by artist or title");

  await filter.focus();
  await expect(bar(page)).toBeHidden();

  await filter.blur();
  await expect(bar(page)).toBeVisible();
});

test("on a desktop the bar stays put while a field is being typed in", async ({ page }, testInfo) => {
  test.skip(testInfo.project.name === "phone", "a desktop has no on-screen keyboard to make room for");
  await page.goto("/");

  await page.getByLabel("Filter by artist or title").focus();
  await expect(bar(page)).toBeVisible();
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
  await reviewsTab(page).click();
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
  await page.goto("/");
  await newReviewButton(page).click();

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
