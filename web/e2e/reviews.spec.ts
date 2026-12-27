import { expect, test, type Locator, type Page } from "@playwright/test";
import { longDate, toIsoDate } from "../src/lib/date";
import { signedInApi } from "./clerk";

/**
 * The journeys a reviewer actually performs, against seeded fixture data: the
 * database is not empty when these start, and they must not assume it is.
 *
 * Serial and in one file on purpose. The stack has one database, and these
 * steps hand state to each other the way a person's session does — deleting a
 * fixture Review is what frees its Project up to be reviewed again.
 */
test.describe.configure({ mode: "serial" });

// Seeded with --seed-fixtures. See Ambrosia.Api/Data/FixtureData.cs. None is
// seeded into the Backlog; journeys below add them.
const illmatic = { artist: "Nas", title: "Illmatic" };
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
const searchTab = (page: Page) => bar(page).getByRole("link", { name: "Search" });
const backlogTab = (page: Page) => bar(page).getByRole("link", { name: "Backlog" });
const statsTab = (page: Page) => bar(page).getByRole("link", { name: "Stats" });

/**
 * Sets the form's rating through its slider, from the keyboard: a step up from
 * the left per point. Steadier than dragging to a pixel, and the same control.
 */
const rate = async (page: Page, rating: number) => {
  const slider = page.getByRole("slider", { name: "Rating" });
  await slider.press("Home");
  for (let step = 1; step < rating; step++) await slider.press("ArrowRight");
  await expect(slider).toHaveAttribute("aria-valuenow", String(rating));
};

/** The Reviews on the screen, once the list has loaded: not the pager's pages. */
const rows = (page: Page) => page.getByRole("list", { name: "Reviews" }).getByRole("listitem");

/** The Backlog's entries on the screen, once it has loaded. */
const backlogRows = (page: Page) => page.getByRole("list", { name: "Backlog" }).getByRole("listitem");

/**
 * Marks a Review for redux from its own screen, which is adding its Project to
 * the Backlog through the same modal Search uses.
 */
const addToBacklogFromReview = async (page: Page, recommender = "") => {
  await page.getByRole("button", { name: "Add to Backlog" }).click();
  const modal = page.getByRole("dialog");
  await modal.getByLabel("Recommended by").fill(recommender);
  await modal.getByRole("button", { name: "Add" }).click();
  await expect(modal).toBeHidden();
  await expect(page.getByRole("button", { name: "Remove from Backlog" })).toBeVisible();
};

/** Takes a Review's Project back out of the Backlog, from the Review's screen. */
const removeFromBacklogOnReview = async (page: Page) => {
  await page.getByRole("button", { name: "Remove from Backlog" }).click();
  await expect(page.getByRole("button", { name: "Add to Backlog" })).toBeVisible();
};

/** Everything on the screen fits its width, so a phone never pans to read it. */
const expectNoSidewaysScroll = async (page: Page) =>
  expect(await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth)).toBeLessThanOrEqual(0);

test("the list shows the seeded reviews", async ({ page }) => {
  await page.goto("/");

  await expect(page.getByRole("banner")).toContainText("Ambrosia");
  await expect(page.getByRole("heading", { name: illmatic.title })).toBeVisible();
  await expect(page.getByRole("heading", { name: acidRap.title })).toBeVisible();
});

/**
 * The sheet or popover a chip is edited in, or the sort is set in: one dialog
 * on a phone or a desktop.
 */
const chipEditor = (page: Page) => page.getByRole("dialog");

/**
 * One rating in the editor's grid: a toggle among many for exact ratings, a
 * radio for one end of a range, so found by its text rather than its role.
 */
const ratingToggle = (page: Page, rating: number) =>
  chipEditor(page).getByLabel("Ratings").getByText(String(rating), { exact: true });

/** Adds a Rating chip through "+ Filter", picking the comparison and its ratings. */
const addRatingChip = async (
  page: Page,
  { compare, ratings, negated = false }: { compare: string; ratings: number[]; negated?: boolean },
) => {
  await page.getByRole("button", { name: "Filter", exact: true }).click();
  await chipEditor(page).getByRole("button", { name: "Rating" }).click();
  if (negated) await chipEditor(page).getByRole("radio", { name: "is not" }).click();
  await chipEditor(page).getByRole("radio", { name: compare }).click();
  for (const rating of ratings) await ratingToggle(page, rating).click();
  await chipEditor(page).getByRole("button", { name: "Apply" }).click();
  await expect(chipEditor(page)).toBeHidden();
};

/** The rating a row shows, read off it: journeys below re-rate the fixtures. */
const ratingOf = async (page: Page, title: string) =>
  Number(/^(\d+)\/10$/.exec((await rowFor(page, title).locator("p").last().textContent()) ?? "")![1]);

test("a Rating chip narrows the list, and the view survives reload and back", async ({ page }) => {
  await page.goto("/");
  const rating = await ratingOf(page, illmatic.title);
  const onlyThat = async () => {
    await expect(rowFor(page, illmatic.title)).toBeVisible();
    await expect(rows(page).filter({ hasNotText: `${rating}/10` })).toHaveCount(0);
  };

  await addRatingChip(page, { compare: "Exactly", ratings: [rating] });
  await expect(page).toHaveURL(new RegExp(`\\?rating=${rating}$`));
  await expect(page.getByRole("button", { name: `Rating is ${rating}`, exact: true })).toBeVisible();
  await onlyThat();
  await expect(page.getByText(/^\d+ Reviews?$/)).toBeVisible();

  await page.reload();
  await expect(page.getByRole("button", { name: `Rating is ${rating}`, exact: true })).toBeVisible();
  await onlyThat();

  await rowFor(page, illmatic.title).click();
  await expect(page).toHaveURL(/\/reviews\/[0-9a-f-]{36}$/);
  await page.goBack();
  await expect(page.getByRole("button", { name: `Rating is ${rating}`, exact: true })).toBeVisible();
  await onlyThat();

  // Edited in place: still one chip, now a range.
  await page.getByRole("button", { name: `Rating is ${rating}`, exact: true }).click();
  await chipEditor(page).getByRole("radio", { name: "At most" }).click();
  await ratingToggle(page, rating).click();
  await chipEditor(page).getByRole("button", { name: "Apply" }).click();
  await expect(page.getByRole("button", { name: `Rating is ≤ ${rating}`, exact: true })).toBeVisible();
  await expect(page).toHaveURL(new RegExp(`\\?rating=\\.\\.${rating}$`));
  await expect(rowFor(page, illmatic.title)).toBeVisible();

  await page.getByRole("button", { name: `Remove Rating is ≤ ${rating}` }).click();
  await expect(page).toHaveURL(/\/$/);
  await expect(page.getByText(/^\d+ Reviews?$/)).toBeHidden();
});

test("a filter nothing matches says so, and Clear filters brings everything back", async ({ page }) => {
  await page.goto("/");

  // Every rating is at least 1, so this excludes them all.
  await addRatingChip(page, { compare: "At least", ratings: [1], negated: true });
  // Written the way it reads, not percent-encoded, so a bookmark is legible.
  await expect(page).toHaveURL(/\?rating=!1\.\.$/);
  await expect(page.getByText(/^0 Reviews$/)).toBeVisible();
  await expect(rows(page)).toHaveCount(0);

  await page.getByRole("main").getByRole("button", { name: "Clear filters" }).last().click();
  await expect(page.getByRole("button", { name: /^Rating is/ })).toHaveCount(0);
  await expect(rowFor(page, illmatic.title)).toBeVisible();
});

test("a chip switched off stays put but stops filtering, through reload", async ({ page }) => {
  await page.goto("/");
  const rating = await ratingOf(page, illmatic.title);
  const toggle = page.getByRole("switch", { name: `Rating is not ${rating}`, exact: true });

  await addRatingChip(page, { compare: "Exactly", ratings: [rating], negated: true });
  await expect(rowFor(page, illmatic.title)).toBeHidden();

  await toggle.click();
  await expect(page).toHaveURL(new RegExp(`\\?~rating=!${rating}$`));
  await expect(toggle).not.toBeChecked();
  await expect(rowFor(page, illmatic.title)).toBeVisible();
  await expect(page.getByText(/^\d+ Reviews?$/)).toBeHidden();

  await page.reload();
  await expect(toggle).not.toBeChecked();
  await expect(rowFor(page, illmatic.title)).toBeVisible();

  await toggle.click();
  await expect(page).toHaveURL(new RegExp(`\\?rating=!${rating}$`));
  await expect(rowFor(page, illmatic.title)).toBeHidden();

  // Clear filters takes switched-off chips with it.
  await toggle.click();
  await page.getByRole("main").getByRole("button", { name: "Clear filters" }).click();
  await expect(page).toHaveURL(/\/$/);
  await expect(toggle).toHaveCount(0);
});

/**
 * Waits for the rows' ratings, top to bottom, to be in the given order. Polled,
 * because the last list stays on screen while the re-sorted one loads.
 */
const expectRatingsOrdered = async (page: Page, compare: (a: number, b: number) => number) =>
  await expect
    .poll(async () => {
      // Each row's own rating, not the row's text, which runs the year into it.
      const listed = (await rows(page).locator("a > p:last-child").allTextContents()).map((text) =>
        Number(/^(\d+)\/10$/.exec(text)![1]),
      );
      return listed.length > 1 && listed.join() === [...listed].sort(compare).join();
    })
    .toBe(true);

/** "Sat · 3 Jan 2026". */
const longDay = /^\w{3} · \d{1,2} \w{3} \d{4}$/;

/** Picks a sort key, then a direction, in the sort control's sheet or popover. */
const pickSort = async (page: Page, key: string, direction: string) => {
  await page.getByRole("button", { name: /^Sort: / }).click();
  await chipEditor(page).getByRole("radio", { name: key }).click();
  await chipEditor(page).getByRole("radio", { name: direction }).click();
  await page.keyboard.press("Escape");
  await expect(chipEditor(page)).toBeHidden();
};

test("the list sorts by rating either way, and the sort survives reload", async ({ page }) => {
  await page.goto("/");
  // Newest reviewed first, with each row saying when it was reviewed.
  await expect(page.getByRole("button", { name: "Sort: Date reviewed, newest first" })).toBeVisible();
  await expect(rowFor(page, illmatic.title)).toContainText(/\w{3} · \d{1,2} \w{3} \d{4}/);

  await pickSort(page, "Rating", "Highest first");
  await expect(page).toHaveURL(/\?sort=-rating$/);
  await expect(page.getByRole("button", { name: "Sort: Rating, highest first" })).toBeVisible();
  await expectRatingsOrdered(page, (a, b) => b - a);
  // The rating is already on every row, so the date makes way.
  await expect(rowFor(page, illmatic.title)).not.toContainText(/\w{3} · \d{1,2} \w{3} \d{4}/);

  await pickSort(page, "Rating", "Lowest first");
  await expect(page).toHaveURL(/\?sort=rating$/);
  await page.reload();
  await expect(page.getByRole("button", { name: "Sort: Rating, lowest first" })).toBeVisible();
  await expectRatingsOrdered(page, (a, b) => a - b);

  // Back to the default, which the URL leaves out.
  await pickSort(page, "Date reviewed", "Newest first");
  await expect(page).toHaveURL(/\/$/);
});

/** Adds an Artist, Recommender or Type chip through "+ Filter", picking from what was entered. */
const addTextChip = async (page: Page, field: string, values: string[]) => {
  await page.getByRole("button", { name: "Filter", exact: true }).click();
  await chipEditor(page).getByRole("button", { name: field }).click();
  for (const value of values) {
    await chipEditor(page).getByLabel(`${field}s`).getByRole("button", { name: value, exact: true }).click();
  }
  await chipEditor(page).getByRole("button", { name: "Apply" }).click();
  await expect(chipEditor(page)).toBeHidden();
};

/** Waits for the fixture Reviews, top to bottom, to be in the given order, whatever else is listed. */
const expectFixturesOrdered = async (page: Page, titles: string[]) =>
  await expect
    .poll(async () =>
      (await rows(page).getByRole("heading").allTextContents()).filter((title) => titles.includes(title)),
    )
    .toEqual(titles);

test("Artist and Recommender chips pick from what was entered, and both sort", async ({ page }) => {
  await page.goto("/");

  await addTextChip(page, "Artist", [illmatic.artist]);
  await expect(page).toHaveURL(/\?artist=Nas$/);
  await expect(rowFor(page, illmatic.title)).toBeVisible();
  await expect(rowFor(page, acidRap.title)).toBeHidden();

  // Flipped in place to "is not".
  await page.getByRole("button", { name: "Artist is Nas", exact: true }).click();
  await chipEditor(page).getByRole("radio", { name: "is not" }).click();
  await chipEditor(page).getByRole("button", { name: "Apply" }).click();
  await expect(page).toHaveURL(/\?artist=!Nas$/);
  await expect(rowFor(page, illmatic.title)).toBeHidden();
  await expect(rowFor(page, acidRap.title)).toBeVisible();
  await page.getByRole("button", { name: "Remove Artist is not Nas" }).click();

  // My Iron Lung was reviewed with no recommender, Acid Rap with one. Illmatic
  // is left out: a later journey re-reviews it, and the next project sees that.
  await addTextChip(page, "Recommender", ["none"]);
  await expect(page).toHaveURL(/\?recommender=$/);
  await page.reload();
  await expect(page.getByRole("button", { name: "Recommender is none", exact: true })).toBeVisible();
  await expect(rowFor(page, myIronLung.title)).toBeVisible();
  await expect(rowFor(page, acidRap.title)).toBeHidden();
  await page.getByRole("button", { name: "Remove Recommender is none" }).click();

  await pickSort(page, "Artist", "A to Z");
  await expect(page).toHaveURL(/\?sort=artist$/);
  await expectFixturesOrdered(page, [acidRap.title, illmatic.title, myIronLung.title]);

  // The recommender isn't otherwise on a row, so sorting by it shows it.
  await pickSort(page, "Recommender", "A to Z");
  await expect(page).toHaveURL(/\?sort=recommender$/);
  await expectFixturesOrdered(page, [myIronLung.title, acidRap.title]);
  await expect(rowFor(page, myIronLung.title)).toContainText("No recommender");
});

// The fixtures are an Album (Illmatic), an album MusicBrainz classifies as a
// mixtape (Acid Rap) and an EP (My Iron Lung).
test("a Type chip matches the type a row shows, and the list sorts by it", async ({ page }) => {
  await page.goto("/");

  await addTextChip(page, "Type", ["Mixtape"]);
  await expect(page).toHaveURL(/\?type=Mixtape$/);
  await expect(rowFor(page, acidRap.title)).toBeVisible();
  await expect(rowFor(page, illmatic.title)).toBeHidden();

  await page.getByRole("button", { name: "Type is Mixtape", exact: true }).click();
  await chipEditor(page).getByRole("radio", { name: "is not" }).click();
  await chipEditor(page).getByRole("button", { name: "Apply" }).click();
  await expect(page).toHaveURL(/\?type=!Mixtape$/);
  await expect(rowFor(page, acidRap.title)).toBeHidden();
  await expect(rowFor(page, illmatic.title)).toBeVisible();
  await page.getByRole("button", { name: "Remove Type is not Mixtape" }).click();

  await pickSort(page, "Type", "A to Z");
  await expect(page).toHaveURL(/\?sort=type$/);
  await expectFixturesOrdered(page, [illmatic.title, myIronLung.title, acidRap.title]);
  await pickSort(page, "Type", "Z to A");
  await expectFixturesOrdered(page, [acidRap.title, myIronLung.title, illmatic.title]);
});

// The fixtures were released in 1994 (Illmatic), 2013 (Acid Rap) and on no
// known date (My Iron Lung), and reviewed on 3, 2 and 1 January 2026.
test("Title, Release year and Date reviewed chips narrow the list, and both new sorts order it", async ({ page }) => {
  await page.goto("/");

  await page.getByRole("button", { name: "Filter", exact: true }).click();
  await chipEditor(page).getByRole("button", { name: "Title", exact: true }).click();
  await chipEditor(page).getByRole("textbox", { name: "Title contains" }).fill("RAP");
  await chipEditor(page).getByRole("button", { name: "Apply" }).click();
  await expect(page).toHaveURL(/\?title=RAP$/);
  await expect(rowFor(page, acidRap.title)).toBeVisible();
  await expect(rowFor(page, illmatic.title)).toBeHidden();

  await page.getByRole("button", { name: "Title contains RAP", exact: true }).click();
  await chipEditor(page).getByRole("radio", { name: "does not contain" }).click();
  await chipEditor(page).getByRole("button", { name: "Apply" }).click();
  await expect(page).toHaveURL(/\?title=!RAP$/);
  await expect(rowFor(page, acidRap.title)).toBeHidden();
  await expect(rowFor(page, illmatic.title)).toBeVisible();
  await page.getByRole("button", { name: "Remove Title does not contain RAP" }).click();

  await page.getByRole("button", { name: "Filter", exact: true }).click();
  await chipEditor(page).getByRole("button", { name: "Release year", exact: true }).click();
  await chipEditor(page).getByRole("radio", { name: "Until" }).click();
  await chipEditor(page).getByRole("textbox", { name: "Until" }).fill("2000");
  await chipEditor(page).getByRole("button", { name: "Apply" }).click();
  await expect(page).toHaveURL(/\?released=\.\.2000$/);
  await page.reload();
  await expect(page.getByRole("button", { name: "Release year is ≤ 2000", exact: true })).toBeVisible();
  await expect(rowFor(page, illmatic.title)).toBeVisible();
  await expect(rowFor(page, acidRap.title)).toBeHidden();
  // No release date is no year, so in no range.
  await expect(rowFor(page, myIronLung.title)).toBeHidden();
  await page.getByRole("button", { name: "Remove Release year is ≤ 2000" }).click();

  // Whole days, each end included. Opened as a bookmark: the calendar would
  // otherwise have to be paged back to January from wherever today is.
  await page.goto("/?reviewed=2026-01-01..2026-01-02");
  await expect(
    page.getByRole("button", { name: "Date reviewed is 1 Jan 2026–2 Jan 2026", exact: true }),
  ).toBeVisible();
  await expect(rowFor(page, acidRap.title)).toBeVisible();
  await expect(rowFor(page, myIronLung.title)).toBeVisible();
  await expect(rowFor(page, illmatic.title)).toBeHidden();
  await page.getByRole("button", { name: "Remove Date reviewed is 1 Jan 2026–2 Jan 2026" }).click();
  await expect(page).toHaveURL(/\/$/);

  await pickSort(page, "Title", "A to Z");
  await expect(page).toHaveURL(/\?sort=title$/);
  await expectFixturesOrdered(page, [acidRap.title, illmatic.title, myIronLung.title]);

  // The year is on every row; sorting by release date adds the rest of the
  // date, or says there is none.
  await pickSort(page, "Release date", "Oldest first");
  await expect(page).toHaveURL(/\?sort=released$/);
  await expectFixturesOrdered(page, [myIronLung.title, illmatic.title, acidRap.title]);
  await expect(rowFor(page, myIronLung.title)).toContainText("No release date");
  await expect(rowFor(page, illmatic.title)).toContainText("15 Apr 1994");
});

/** Sets whether the Review on screen is owned physically, and saves. */
const setOwnedPhysically = async (page: Page, owned: boolean) => {
  await page.getByRole("button", { name: "Edit" }).click();
  await page.getByRole("switch", { name: "I own a physical copy" }).setChecked(owned);
  await page.getByRole("button", { name: "Save" }).click();
  await expect(page.getByRole("button", { name: "Edit" })).toBeVisible();
};

// Acid Rap is never owned. My Iron Lung is neither owned nor in the Backlog
// until this journey makes it both, which it undoes at the end for the next
// project's run. Illmatic is never in the Backlog; whether it is owned depends
// on the run, so it is only compared on the Backlog. Acid Rap's Backlog
// depends on the run too, so it is only compared on ownership.
test("Owned Physically and In Backlog chips narrow the list, both sort yes first, and rows mark them", async ({ page }) => {
  await page.goto("/");
  await rowFor(page, myIronLung.title).click();
  await setOwnedPhysically(page, true);
  await addToBacklogFromReview(page);
  await reviewsTab(page).click();

  await expect(rowFor(page, myIronLung.title).getByRole("img", { name: "Owned physically" })).toBeVisible();
  await expect(rowFor(page, myIronLung.title).getByRole("img", { name: "In Backlog" })).toBeVisible();
  await expect(rowFor(page, acidRap.title).getByRole("img", { name: "Owned physically" })).toBeHidden();
  await expect(rowFor(page, illmatic.title).getByRole("img", { name: "In Backlog" })).toBeHidden();

  await page.getByRole("button", { name: "Filter", exact: true }).click();
  await chipEditor(page).getByRole("button", { name: "Owned physically", exact: true }).click();
  await chipEditor(page).getByRole("button", { name: "Apply" }).click();
  await expect(page).toHaveURL(/\?ownedPhysically=yes$/);
  await expect(rowFor(page, myIronLung.title)).toBeVisible();
  await expect(rowFor(page, acidRap.title)).toBeHidden();

  // Combined with another chip, each narrows further.
  await page.getByRole("button", { name: "Filter", exact: true }).click();
  await chipEditor(page).getByRole("button", { name: "In Backlog", exact: true }).click();
  await chipEditor(page).getByRole("radio", { name: "No" }).click();
  await chipEditor(page).getByRole("button", { name: "Apply" }).click();
  await expect(page).toHaveURL(/\?ownedPhysically=yes&inBacklog=no$/);
  await expect(rowFor(page, myIronLung.title)).toBeHidden();
  await page.getByRole("button", { name: "In Backlog is no", exact: true }).click();
  await chipEditor(page).getByRole("radio", { name: "Yes" }).click();
  await chipEditor(page).getByRole("button", { name: "Apply" }).click();
  await expect(page).toHaveURL(/\?ownedPhysically=yes&inBacklog=yes$/);
  await expect(rowFor(page, myIronLung.title)).toBeVisible();
  await expect(rowFor(page, acidRap.title)).toBeHidden();
  await page.goto("/");

  await pickSort(page, "Owned physically", "Yes first");
  await expect(page).toHaveURL(/\?sort=-ownedPhysically$/);
  await expectFixturesOrdered(page, [myIronLung.title, acidRap.title]);
  await pickSort(page, "In Backlog", "Yes first");
  await expect(page).toHaveURL(/\?sort=-inBacklog$/);
  await expectFixturesOrdered(page, [myIronLung.title, illmatic.title]);
  await pickSort(page, "In Backlog", "No first");
  await expectFixturesOrdered(page, [illmatic.title, myIronLung.title]);

  // Out of the Backlog first, so saving the edit has nothing to ask.
  await rowFor(page, myIronLung.title).click();
  await removeFromBacklogOnReview(page);
  await setOwnedPhysically(page, false);
});

test("a Review's own screen shows its cover art", async ({ page }) => {
  await page.goto("/");

  await rowFor(page, illmatic.title).click();
  // The list's row has the same title and art, so be sure the list has gone.
  await expect(page).toHaveURL(/\/reviews\/[0-9a-f-]{36}$/);
  await expect(page.getByRole("heading", { level: 1, name: illmatic.title })).toBeVisible();
  await expect(page.getByRole("img", { name: `Cover art for ${illmatic.title}` })).toBeVisible();
});

test("the bar moves between sections and shows where the reviewer is", async ({ page }) => {
  await page.goto("/");
  await expect(reviewsTab(page)).toHaveAttribute("aria-current", "page");

  await searchTab(page).click();
  await expect(page).toHaveURL(/\/search$/);
  await expect(searchTab(page)).toHaveAttribute("aria-current", "page");
  await expect(reviewsTab(page)).not.toHaveAttribute("aria-current");

  await backlogTab(page).click();
  await expect(page).toHaveURL(/\/backlog$/);
  await expect(backlogTab(page)).toHaveAttribute("aria-current", "page");
  await expect(searchTab(page)).not.toHaveAttribute("aria-current");

  await reviewsTab(page).click();
  // Acid Rap is on the Backlog too, so wait for the page to change before opening it.
  await expect(reviewsTab(page)).toHaveAttribute("aria-current", "page");
  await rowFor(page, acidRap.title).click();
  await expect(page).toHaveURL(/\/reviews\/[0-9a-f-]{36}$/);
  // A Review is part of Reviews.
  await expect(reviewsTab(page)).toHaveAttribute("aria-current", "page");
});

// Marking for redux is adding to the Backlog (ADR-0012). My Iron Lung is out
// again at the end, so the next project's run starts where this one did.
test("a Review added to the Backlog from its own screen is on the Backlog page, and Remove takes it off", async ({ page }) => {
  const recommender = "A second listen";
  await page.goto("/");
  await rowFor(page, myIronLung.title).click();

  await addToBacklogFromReview(page, recommender);
  await expect(page.getByRole("main")).toContainText("In Backlog");

  await backlogTab(page).click();
  const row = backlogRows(page).filter({ hasText: myIronLung.title });
  await row.click();
  await expect(page.getByRole("main")).toContainText(recommender);

  await reviewsTab(page).click();
  await rowFor(page, myIronLung.title).click();
  await removeFromBacklogOnReview(page);
  // The Review is untouched: leaving the Backlog only leaves the Backlog.
  await expect(page.getByRole("heading", { level: 1, name: myIronLung.title })).toBeVisible();

  await backlogTab(page).click();
  await expect(page.getByRole("heading", { level: 1, name: "Backlog" })).toBeVisible();
  await expect(row).toBeHidden();
});

test("the footer credits its sources and its author", async ({ page }) => {
  await page.goto("/");

  const footer = page.getByRole("contentinfo");
  await expect(footer).toContainText("Data from MusicBrainz · Cover art from Cover Art Archive");
  await expect(footer).toContainText(/Ambrosia \d\S* · \S+/);
  // No stats: counting the lists would mean reading them whole on every screen.
  await expect(footer).not.toContainText(/Reviews?|Average|in the Backlog/);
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
  const filter = page.getByLabel("Search Reviews");

  await filter.focus();
  await expect(bar(page)).toBeHidden();

  await filter.blur();
  await expect(bar(page)).toBeVisible();
});

test("on a desktop the bar stays put while a field is being typed in", async ({ page }, testInfo) => {
  test.skip(testInfo.project.name === "phone", "a desktop has no on-screen keyboard to make room for");
  await page.goto("/");

  await page.getByLabel("Search Reviews").focus();
  await expect(bar(page)).toBeVisible();
});

test("searching narrows the list to what was typed, and the URL keeps it", async ({ page }) => {
  await page.goto("/");

  await page.getByLabel("Search Reviews").fill(illmatic.artist);

  await expect(page).toHaveURL(/\?q=Nas$/);
  await expect(page.getByRole("heading", { name: illmatic.title })).toBeVisible();
  await expect(page.getByRole("heading", { name: acidRap.title })).toBeHidden();

  await page.reload();
  await expect(page.getByLabel("Search Reviews")).toHaveValue(illmatic.artist);
  await expect(page.getByRole("heading", { name: acidRap.title })).toBeHidden();
});

test("clearing a search that matched nothing keeps the search in hand while the list loads", async ({ page }) => {
  await page.goto("/?q=nothing-is-called-this");
  const box = page.getByRole("searchbox", { name: "Search Reviews" });
  await expect(page.getByText("No review matches")).toBeVisible();

  // Held open, so what shows while the whole list loads can be seen.
  let answer = () => {};
  const asked = new Promise<void>((resolve) => {
    void page.route("**/api/reviews?*", async (route) => {
      resolve();
      await new Promise<void>((held) => (answer = held));
      await route.continue();
    });
  });
  await box.fill("");
  await asked;
  await expect(page.getByText("No review matches")).toBeHidden();
  await expect(page.getByText("No reviews yet")).toBeHidden();
  await expect(box).toBeFocused();

  answer();
  await expect(rowFor(page, illmatic.title)).toBeVisible();
  await expect(box).toBeFocused();
});

test("editing a review shows the new rating straight away", async ({ page }) => {
  await page.goto("/");
  await rowFor(page, illmatic.title).click();

  await page.getByRole("button", { name: "Edit" }).click();
  await rate(page, 7);
  // Marking for redux is the Backlog's, not the form's.
  await expect(page.getByRole("switch")).toHaveCount(1);
  await expect(page.getByRole("switch", { name: "I own a physical copy" })).toBeVisible();
  await page.getByRole("button", { name: "Save" }).click();

  await expect(page.getByText("Review saved", { exact: true })).toBeVisible();
  await expect(page.getByText("7/10")).toBeVisible();

  // And the list it came from, which the edit invalidated.
  await reviewsTab(page).click();
  await expect(rowFor(page, illmatic.title)).toContainText("7");
});

test("owning a physical copy is set from the form and shown on the Review", async ({ page }) => {
  await page.goto("/");
  await rowFor(page, illmatic.title).click();
  const owned = page.getByRole("term").filter({ hasText: "Owned physically" });

  // Both ways, so neither the fixture's value nor a default can pass for it.
  for (const [checked, shown] of [[false, "No"], [true, "Yes"]] as const) {
    await page.getByRole("button", { name: "Edit" }).click();
    await page.getByRole("switch", { name: "I own a physical copy" }).setChecked(checked);
    await page.getByRole("button", { name: "Save" }).click();
    await expect(page.getByRole("button", { name: "Edit" })).toBeVisible();
    await expect(owned.locator("xpath=following-sibling::dd[1]")).toHaveText(shown);
  }
});

test("the date reviewed is picked from a calendar, up to today", async ({ page }, testInfo) => {
  await page.goto("/");
  await rowFor(page, myIronLung.title).click();
  await page.getByRole("button", { name: "Edit" }).click();

  const trigger = page.getByRole("button", { name: /^Reviewed on / });
  const sheet = page.getByRole("dialog");
  const grid = sheet.getByRole("grid");
  const now = new Date();

  // A bottom sheet on a phone, a popover beside the field on a desktop.
  await trigger.click();
  const phone = testInfo.project.name === "phone";
  await expect(sheet).toHaveAttribute("data-slot", phone ? "drawer-content" : "popover-content");

  await sheet.getByRole("button", { name: "Today" }).click();
  await expect(sheet).toBeHidden();
  await expect(trigger).toHaveText(longDate(toIsoDate(now)));

  // Nothing after today: a whole month ahead, every day is out of reach.
  await trigger.click();
  await sheet.getByRole("button", { name: /next month/i }).click();
  await expect(grid.locator("button", { hasText: /^15$/ })).toBeDisabled();

  const lastMonth = new Date(now.getFullYear(), now.getMonth() - 1, 15);
  await sheet.getByRole("button", { name: /previous month/i }).click();
  await sheet.getByRole("button", { name: /previous month/i }).click();
  await grid.locator("button", { hasText: /^15$/ }).click();
  await expect(sheet).toBeHidden();
  await expect(trigger).toHaveText(longDate(toIsoDate(lastMonth)));

  // Left as the fixtures had it, for the next project's run.
  await page.getByRole("button", { name: "Cancel" }).click();
});

test("deleting a review asks first, then removes it from the list", async ({ page }) => {
  await page.goto("/");
  await rowFor(page, illmatic.title).click();

  await page.getByRole("button", { name: "Delete" }).click();
  const dialog = page.getByRole("alertdialog");
  await expect(dialog).toContainText("This cannot be undone.");
  await dialog.getByRole("button", { name: "Yes, delete it" }).click();

  await expect(page).toHaveURL(/\/$/);
  await expect(page.getByText("Review deleted")).toBeVisible();
  await expect(page.getByRole("heading", { name: illmatic.title })).toBeHidden();
});

/**
 * The stack answers searches from the fixture catalogue, not MusicBrainz: a
 * journey that depended on a service failing one call in four would fail at
 * random. See ADR-0009 and AMBROSIA_CATALOG_SOURCE in docker-compose.yml.
 */
const search = async (page: Page, text: string) => {
  await page.getByLabel("Search by artist or title").fill(text);
  await page.getByRole("main").getByRole("button", { name: "Search" }).click();
};

/** One search result, found by its title. */
const resultFor = (page: Page, title: string) =>
  page.getByRole("main").getByRole("listitem").filter({ hasText: title });

/** Tapping a result that isn't reviewed yet starts its Review. */
const reviewResult = (page: Page, title: string) =>
  resultFor(page, title).getByRole("button", { name: `Review ${title}`, exact: true });

/** The + beside a result, there until it's in the Backlog. */
const backlogResult = (page: Page, title: string) =>
  resultFor(page, title).getByRole("button", { name: `Add ${title} to Backlog`, exact: true });

test("a search that fails says so, and Try again or Search runs it again", async ({ page }) => {
  await page.goto("/search");

  // The fixture catalogue never fails, so the browser is told that it did, the
  // way the API says so. Held open, so what shows while it runs can be seen.
  let requests = 0;
  let failing = true;
  let answer = () => {};
  await page.route("**/api/projects/search?*", async (route) => {
    requests += 1;
    await new Promise<void>((resolve) => (answer = resolve));
    if (!failing) return await route.continue();
    await route.fulfill({
      status: 503,
      contentType: "application/problem+json",
      json: { status: 503, detail: "Search is unavailable right now." },
    });
  });
  const failure = page.getByRole("alert").filter({ hasText: "Search failed" });
  const searching = page.getByText("Searching…");
  const answered = async (count: number) => {
    await expect(searching).toBeVisible();
    await expect(failure).toBeHidden();
    await expect.poll(() => requests).toBe(count);
    answer();
  };

  await search(page, illmatic.title);
  await answered(1);
  // One request each time: the API does the retrying, not the browser.
  await expect(failure).toContainText("Search is unavailable right now.");
  expect(requests).toBe(1);

  await failure.getByRole("button", { name: "Try again" }).click();
  await answered(2);
  await expect(failure).toBeVisible();

  // The same text searched again is a retry too.
  failing = false;
  await page.getByRole("main").getByRole("button", { name: "Search" }).click();
  await answered(3);
  await expect(resultFor(page, illmatic.title)).toBeVisible();
  expect(requests).toBe(3);
});

test("creating a review lands back in a list that already contains it", async ({ page }) => {
  await page.goto("/");
  await searchTab(page).click();

  // Free again, because the journey above deleted its Review.
  await search(page, illmatic.title);
  // Art helps pick the right release, and confirms it once picked.
  const art = page.getByRole("img", { name: `Cover art for ${illmatic.title}` });
  await expect(art).toBeVisible();
  await reviewResult(page, illmatic.title).click();
  await expect(art).toBeVisible();
  await rate(page, 10);
  await page.getByRole("button", { name: "Save review" }).click();

  await expect(page).toHaveURL(/\/$/);
  await expect(page.getByText("New review saved")).toBeVisible();
  // Not in the Backlog, so there's nothing to offer to take out of it.
  await expect(page.getByText("Remove from Backlog?")).toBeHidden();
  await expect(rowFor(page, illmatic.title)).toContainText("10");
});

test("reviewing something the catalogue has no project for creates one", async ({ page }) => {
  await page.goto("/search");

  await search(page, unreviewed.title);
  await reviewResult(page, unreviewed.title).click();
  await rate(page, 6);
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
  await page.goto("/search");

  await search(page, acidRap.title);

  // Not a dead end and not an error: the chooser says so while the reviewer can
  // still change their mind, and takes them to what they already wrote.
  await expect(resultFor(page, acidRap.title)).toContainText("Already reviewed");
  await resultFor(page, acidRap.title).getByRole("link", { name: `Open your review of ${acidRap.title}` }).click();

  await expect(page).toHaveURL(/\/reviews\/[0-9a-f-]{36}$/);
  await expect(page.getByRole("heading", { name: acidRap.title })).toBeVisible();
});

test("a search result added to the Backlog with a Recommender is on the Backlog page", async ({ page }, testInfo) => {
  // One per project: nothing yet takes an entry out of the Backlog, so the
  // phone's run can't reuse what the desktop's added.
  const { title } = testInfo.project.name === "phone" ? myIronLung : acidRap;
  await page.goto("/search");
  // Neither Search nor the footer reads a whole list: results carry their own
  // Backlog Entry.
  const listReads: string[] = [];
  page.on("request", (request) => {
    const { pathname } = new URL(request.url());
    if (request.method() === "GET" && /^\/api\/(reviews|backlog)\/?$/.test(pathname)) listReads.push(pathname);
  });
  await search(page, title);

  await backlogResult(page, title).click();
  const modal = page.getByRole("dialog");
  await expect(modal.getByRole("heading", { name: title })).toBeVisible();
  await modal.getByLabel("Recommended by").fill("A friend");
  await modal.getByRole("button", { name: "Add" }).click();
  await expect(modal).toBeHidden();

  // Marked from the entry just added, without searching again.
  await expect(resultFor(page, title)).toContainText("In Backlog");
  await expect(backlogResult(page, title)).toBeHidden();
  expect(listReads).toEqual([]);

  await backlogTab(page).click();
  await expect(page).toHaveURL(/\/backlog$/);
  const row = backlogRows(page).filter({ hasText: title });
  await expect(row).toBeVisible();
});

test("the Backlog narrows by a chip and a search, sorts, and keeps it all in the URL", async ({ page }, testInfo) => {
  // What the run before added, which already has a Review.
  const { artist, title } = testInfo.project.name === "phone" ? myIronLung : acidRap;
  const searched = artist.toLowerCase();
  const searchBox = page.getByRole("searchbox", { name: "Search the Backlog" });
  await page.goto("/backlog");
  const row = backlogRows(page).filter({ hasText: title });
  await expect(row).toBeVisible();
  // The default order, said out loud rather than hidden.
  await expect(page.getByRole("button", { name: "Sort: Priority, priority first" })).toHaveText("Priority first");

  await page.getByRole("button", { name: "Filter", exact: true }).click();
  await chipEditor(page).getByRole("button", { name: "Reviewed", exact: true }).click();
  await chipEditor(page).getByRole("radio", { name: "No" }).click();
  await chipEditor(page).getByRole("button", { name: "Apply" }).click();
  await expect(page).toHaveURL(/\/backlog\?reviewed=no$/);
  await expect(row).toBeHidden();
  await page.getByRole("button", { name: "Reviewed is no", exact: true }).click();
  await chipEditor(page).getByRole("radio", { name: "Yes" }).click();
  await chipEditor(page).getByRole("button", { name: "Apply" }).click();
  await expect(row).toBeVisible();

  await searchBox.fill(searched);
  await expect(page).toHaveURL(new RegExp(`\\?reviewed=yes&q=${encodeURIComponent(searched)}$`));
  await expect(page.getByText(/^\d+ in the Backlog$/)).toBeVisible();
  await expect(row).toBeVisible();

  await pickSort(page, "Title", "Z to A");
  await expect(page).toHaveURL(/&sort=-title$/);
  await expect(row).toBeVisible();

  await page.reload();
  await expect(page.getByRole("button", { name: "Reviewed is yes", exact: true })).toBeVisible();
  await expect(searchBox).toHaveValue(searched);
  await expect(page.getByRole("button", { name: "Sort: Title, z to a" })).toBeVisible();
  await expect(row).toBeVisible();

  await searchBox.fill("nothing in the backlog is called this");
  await expect(page.getByText("Nothing in the Backlog fits that.")).toBeVisible();
  await searchBox.clear();
  await expect(page).toHaveURL(/\/backlog\?reviewed=yes&sort=-title$/);
  await expect(row).toBeVisible();
});

test("a Backlog entry added as a priority with a Date Recommended leads the Backlog, and is reviewed from its page with its Recommender and Date Recommended carried over", async ({ page }) => {
  // Typed rather than picked, so it's a name that only the Backlog knows.
  const recommender = "The record shop clerk";
  await page.goto("/search");
  await search(page, unreviewed.title);
  await backlogResult(page, unreviewed.title).click();
  const modal = page.getByRole("dialog");
  await modal.getByLabel("Recommended by").fill(recommender);
  await modal.getByRole("switch", { name: "Priority" }).click();
  // Blank until picked: the app never records a day it wasn't given.
  const dateRecommended = modal.getByRole("button", { name: /^Date recommended / });
  await expect(dateRecommended).toHaveText("None");
  await dateRecommended.click();
  await page.getByRole("button", { name: "Today", exact: true }).click();
  await expect(dateRecommended).toHaveText(longDay);
  const recommendedOn = await dateRecommended.innerText();
  await modal.getByRole("button", { name: "Add" }).click();
  await expect(modal).toBeHidden();

  // Carried over from Search as well, into the same form.
  await reviewResult(page, unreviewed.title).click();
  await expect(page.getByLabel("Recommended by")).toHaveValue(recommender);
  await expect(page.getByRole("button", { name: /^Date recommended / })).toHaveText(recommendedOn);
  await page.getByRole("button", { name: "Cancel" }).click();

  // Marked, and ahead of every entry that isn't a priority — whatever
  // else the database holds, priority or not.
  await backlogTab(page).click();
  const rows = backlogRows(page);
  const added = rows.filter({ hasText: unreviewed.title });
  await expect(added.getByRole("img", { name: "Priority" })).toBeVisible();
  const entries = await rows.all();
  const isPriority = await Promise.all(
    entries.map(async (row) => (await row.getByRole("img", { name: "Priority" }).count()) > 0),
  );
  const at = (await Promise.all(entries.map((row) => row.innerText()))).findIndex((text) =>
    text.includes(unreviewed.title),
  );
  expect(at).toBeGreaterThanOrEqual(0);
  expect(isPriority.slice(0, at).every(Boolean)).toBe(true);
  // The row says who recommended it and when, without the weekday, and sorts by it.
  await expect(added).toContainText(`From ${recommender}, ${recommendedOn.split(" · ")[1]}`);
  await expectNoSidewaysScroll(page);
  await pickSort(page, "Date recommended", "Newest first");
  await expect(page).toHaveURL(/\?sort=-recommended$/);
  const recommendedRow = backlogRows(page).filter({ hasText: unreviewed.title });
  await recommendedRow.click();
  await expect(page).toHaveURL(/\/backlog\/[0-9a-f-]{36}$/);
  await expect(page.getByRole("heading", { name: unreviewed.title })).toBeVisible();
  await expect(page.getByRole("main")).toContainText(recommender);
  await expect(backlogTab(page)).toHaveAttribute("aria-current", "page");

  // Unmarked and marked again where it's read.
  const mark = page.getByRole("main").getByRole("img", { name: "Priority" });
  const priority = page.getByRole("switch", { name: "Priority" });
  await expect(mark).toBeVisible();
  await expect(priority).toBeChecked();
  await priority.click();
  await expect(priority).not.toBeChecked();
  await expect(mark).toBeHidden();
  await priority.click();
  await expect(mark).toBeVisible();

  // Cleared and set again where it's read.
  const onPage = page.getByRole("main").getByRole("button", { name: /^Date recommended / });
  await expect(onPage).toHaveText(recommendedOn);
  await onPage.click();
  await page.getByRole("button", { name: "Clear", exact: true }).click();
  await expect(onPage).toHaveText("None");
  await onPage.click();
  await page.getByRole("button", { name: "Today", exact: true }).click();
  await expect(onPage).toHaveText(recommendedOn);

  await page.getByRole("button", { name: "Review it" }).click();
  await expect(page.getByLabel("Recommended by")).toHaveValue(recommender);
  // A first Review: the day comes with the Recommender.
  await expect(page.getByRole("button", { name: /^Date recommended / })).toHaveText(recommendedOn);
  await rate(page, 7);
  await page.getByRole("button", { name: "Save review" }).click();
  // Kept for a redux listen: saving without removing leaves the entry be.
  await page.getByRole("dialog", { name: "Remove from Backlog?" })
    .getByRole("button", { name: "Keep & save" }).click();
  await expect(page.getByText("New review saved", { exact: true })).toBeVisible();
  await expect(rowFor(page, unreviewed.title)).toContainText("7");

  // Still in the Backlog, now with the Review it has: Revise Review, not Review it.
  await backlogTab(page).click();
  await backlogRows(page).filter({ hasText: unreviewed.title }).click();
  await expect(page.getByRole("main")).toContainText("7/10");
  // Cleared on the entry: a Redux Review keeps the day its Review recorded,
  // rather than taking the Backlog's.
  const onEntry = page.getByRole("main").getByRole("button", { name: /^Date recommended / });
  await onEntry.click();
  await page.getByRole("button", { name: "Clear", exact: true }).click();
  await expect(onEntry).toHaveText("None");
  await page.getByRole("link", { name: "Revise Review" }).click();
  await expect(page.getByLabel("Recommended by")).toHaveValue(recommender);
  await expect(page.getByRole("button", { name: /^Date recommended / })).toHaveText(recommendedOn);
  await page.getByRole("button", { name: "Cancel" }).click();
  // The Review's page says it too.
  await expect(page.getByRole("main")).toContainText(recommendedOn);

  // Unreviewed and out of the Backlog again, so the next project's run starts
  // where this one did.
  await page.getByRole("button", { name: "Delete" }).click();
  await page.getByRole("alertdialog").getByRole("button", { name: "Yes, delete it" }).click();
  await expect(rowFor(page, unreviewed.title)).toBeHidden();
  await backlogTab(page).click();
  await backlogRows(page).filter({ hasText: unreviewed.title }).click();
  await expect(page.getByRole("button", { name: "Review it" })).toBeVisible();
  await page.getByRole("button", { name: "Remove from Backlog" }).click();
  await expect(page).toHaveURL(/\/backlog$/);
  await expect(backlogRows(page).filter({ hasText: unreviewed.title })).toBeHidden();
});

test("saving a Review of a backlogged Project asks first whether to take it out of the Backlog", async ({ page }) => {
  const asking = page.getByRole("dialog", { name: "Remove from Backlog?" });
  const inBacklog = async () => {
    await backlogTab(page).click();
    await expect(page).toHaveURL(/\/backlog$/);
    // Loaded, with what earlier journeys left in it, before looking for a gap.
    await expect(backlogRows(page).first()).toBeVisible();
    return backlogRows(page).filter({ hasText: unreviewed.title });
  };

  await page.goto("/search");
  await search(page, unreviewed.title);
  await backlogResult(page, unreviewed.title).click();
  const modal = page.getByRole("dialog");
  await modal.getByRole("button", { name: "Add" }).click();
  await expect(modal).toBeHidden();

  await reviewResult(page, unreviewed.title).click();
  await rate(page, 8);
  await page.getByRole("button", { name: "Save review" }).click();
  // Cancel saves nothing and leaves the form as it was.
  await asking.getByRole("button", { name: "Cancel" }).click();
  await expect(asking).toBeHidden();
  await expect(page.getByRole("slider", { name: "Rating" })).toHaveAttribute("aria-valuenow", "8");

  await page.getByRole("button", { name: "Save review" }).click();
  await expect(asking.getByRole("button", { name: "Remove & save" })).toBeFocused();
  await asking.getByRole("button", { name: "Remove & save" }).click();
  await expect(page.getByText("New review saved, removed from the backlog", { exact: true })).toBeVisible();
  await expect(rowFor(page, unreviewed.title)).toContainText("8");
  await expect(await inBacklog()).toBeHidden();

  // Revising asks too, once it is back in the Backlog for a redux listen.
  await reviewsTab(page).click();
  await rowFor(page, unreviewed.title).click();
  await addToBacklogFromReview(page);
  await page.getByRole("button", { name: "Edit" }).click();
  await rate(page, 9);
  await page.getByRole("button", { name: "Save" }).click();
  await asking.getByRole("button", { name: "Remove & save" }).click();
  await expect(page.getByText("Review saved, removed from the backlog", { exact: true })).toBeVisible();
  await expect(page.getByRole("button", { name: "Add to Backlog" })).toBeVisible();
  await expect(page.getByText("9/10")).toBeVisible();

  // Out of the Backlog, so there is nothing to ask.
  await page.getByRole("button", { name: "Edit" }).click();
  await page.getByRole("button", { name: "Save" }).click();
  await expect(page.getByText("Review saved", { exact: true })).toBeVisible();
  await expect(asking).toBeHidden();
  await expect(await inBacklog()).toBeHidden();

  // Unreviewed again, so the next project's run starts where this one did.
  await reviewsTab(page).click();
  await rowFor(page, unreviewed.title).click();
  await page.getByRole("button", { name: "Delete" }).click();
  await page.getByRole("alertdialog").getByRole("button", { name: "Yes, delete it" }).click();
  await expect(rowFor(page, unreviewed.title)).toBeHidden();
});

test("Random opens an entry from the filtered Backlog, and Roll again picks another from it", async ({ page }) => {
  // Two entries only this search finds, by a Recommender nobody else has:
  // rolling within it has exactly one other place to go, and the Backlog's
  // other entries are outside it.
  const recommender = "The roll-again friend";
  const picks = [illmatic.title, unreviewed.title];
  await page.goto("/search");
  for (const title of picks) {
    await search(page, title);
    await backlogResult(page, title).click();
    const modal = page.getByRole("dialog");
    await modal.getByLabel("Recommended by").fill(recommender);
    await modal.getByRole("button", { name: "Add" }).click();
    await expect(modal).toBeHidden();
  }

  await page.goto(`/backlog?q=${encodeURIComponent("nothing in the backlog is called this")}`);
  await expect(page.getByText("Nothing in the Backlog fits that.")).toBeVisible();
  await expect(page.getByRole("button", { name: "Random" })).toBeDisabled();

  await page.goto(`/backlog?q=${encodeURIComponent(recommender)}`);
  await expect(backlogRows(page).filter({ hasText: illmatic.title })).toBeVisible();
  await page.getByRole("button", { name: "Random" }).click();
  await expect(page).toHaveURL(/\/backlog\/[0-9a-f-]{36}\?/);
  const heading = page.getByRole("heading", { level: 1 });
  await expect(heading).not.toHaveText("Backlog");
  const first = (await heading.textContent()) ?? "";
  expect(picks).toContain(first);
  // The entry page, not the Review form.
  await expect(page.getByRole("button", { name: "Remove from Backlog" })).toBeVisible();

  // Never the one on screen, and never outside the filter: back and forth.
  const second = picks.find((title) => title !== first) ?? "";
  await page.getByRole("button", { name: "Roll again" }).click();
  await expect(heading).toHaveText(second);
  await page.getByRole("button", { name: "Roll again" }).click();
  await expect(heading).toHaveText(first);

  // Reached from its row instead, an entry has nothing to roll again from.
  await page.goto("/backlog");
  for (const title of picks) {
    await backlogRows(page).filter({ hasText: title }).click();
    await expect(page.getByRole("heading", { name: title })).toBeVisible();
    await expect(page.getByRole("button", { name: "Roll again" })).toBeHidden();
    // Out of the Backlog again, as the journey found it.
    await page.getByRole("button", { name: "Remove from Backlog" }).click();
    await expect(page).toHaveURL(/\/backlog$/);
  }
});

/**
 * Thirty Reviews only `search` finds, by a Recommender nobody else has, so the
 * list spans two pages at 25 whatever else the database holds. Written through
 * the API the browser uses, and taken out again at the end, or at the start of
 * the next run if this one failed partway.
 */
const thirtyReviews = async (page: Page) => {
  const recommender = "The paging friend";
  const api = signedInApi(page);
  const leftOver = await api.get(
    `/api/reviews?q=${encodeURIComponent(recommender)}&page=1&size=500`,
  );
  expect(leftOver.ok()).toBe(true);
  for (const { id } of ((await leftOver.json()) as { items: { id: string }[] }).items) {
    expect((await api.delete(`/api/reviews/${id}`)).ok()).toBe(true);
  }
  const ids: string[] = [];
  for (let i = 1; i <= 30; i++) {
    const response = await api.post("/api/reviews", {
      data: {
        project: {
          musicBrainzId: crypto.randomUUID(),
          artist: "The Pagers",
          title: `Side ${String(i).padStart(2, "0")}`,
          primaryType: "Album",
          secondaryTypes: [],
          firstReleaseDate: "2020",
          genres: [],
        },
        rating: 5,
        notes: "",
        highlights: "",
        recommender,
        dateReviewed: "2026-01-01",
        ownedPhysically: false,
      },
    });
    expect(response.ok()).toBe(true);
    ids.push(((await response.json()) as { id: string }).id);
  }
  return {
    search: `q=${encodeURIComponent(recommender)}`,
    takeOut: async () => {
      for (const id of ids) expect((await api.delete(`/api/reviews/${id}`)).ok()).toBe(true);
    },
  };
};

test("the Reviews list pages through every match, and keeps the page size it was given", async ({ page }) => {
  const { search, takeOut } = await thirtyReviews(page);
  const range = (text: string) => page.getByText(text, { exact: true });
  const pager = page.getByRole("navigation", { name: "pagination" });

  // At the default 100 everything fits, so there are no pages to pick, but
  // the size can still be changed.
  await page.goto(`/?${search}`);
  await expect(page.getByText(/^30 Reviews$/)).toBeVisible();
  await expect(rows(page)).toHaveCount(30);
  await expect(range("1–30 of 30")).toBeVisible();
  await expect(pager).toBeHidden();

  await page.getByRole("combobox", { name: "Rows per page" }).click();
  await page.getByRole("option", { name: "25 per page" }).click();
  await expect(page).toHaveURL(new RegExp(`\\?${search}&size=25$`));
  await expect(rows(page)).toHaveCount(25);
  await expect(range("1–25 of 30")).toBeVisible();

  await pager.getByRole("link", { name: "Page 2" }).click();
  await expect(page).toHaveURL(new RegExp(`\\?${search}&page=2&size=25$`));
  await expect(rows(page)).toHaveCount(5);
  await expect(range("26–30 of 30")).toBeVisible();
  await expect(page.getByText(/^30 Reviews$/)).toBeVisible();

  await pager.getByRole("link", { name: "Go to previous page" }).click();
  await expect(page).toHaveURL(new RegExp(`\\?${search}&size=25$`));
  await expect(rows(page)).toHaveCount(25);

  // The size survives a reload, and is remembered without the URL saying so.
  await page.reload();
  await expect(rows(page)).toHaveCount(25);
  await page.goto(`/?${search}`);
  await expect(rows(page)).toHaveCount(25);
  await expect(range("1–25 of 30")).toBeVisible();

  // A bookmark past the end shows the last page.
  await page.goto(`/?${search}&page=9&size=25`);
  await expect(page).toHaveURL(new RegExp(`\\?${search}&page=2&size=25$`));
  await expect(rows(page)).toHaveCount(5);

  // A new search starts back at page 1, at the same size.
  await page.getByRole("searchbox", { name: "Search Reviews" }).fill("The Pagers");
  await expect(page).toHaveURL(/\?q=The%20Pagers&size=25$/);
  await expect(rows(page)).toHaveCount(25);

  await takeOut();
});

/** The List / Covers switch. Only rows are grouped by month, so its heading tells which is on screen. */
const layout = (page: Page, name: "List" | "Covers") => page.getByRole("radio", { name, exact: true });
const months = (page: Page) => page.getByRole("heading", { level: 2, name: /^[A-Z][a-z]+ \d{4}$/ });

test("the Reviews are a list on a phone and covers on a desktop, until one is picked and remembered", async ({ page }, testInfo) => {
  const phone = testInfo.project.name === "phone";
  await page.goto("/");
  await expect(rowFor(page, acidRap.title)).toBeVisible();
  await expect(layout(page, phone ? "List" : "Covers")).toBeChecked();
  if (phone) await expect(months(page).first()).toBeVisible();
  else await expect(months(page)).toHaveCount(0);

  await layout(page, "List").click();
  await expect(layout(page, "List")).toBeChecked();
  // Acid Rap was reviewed on 2 January 2026.
  const january = page.getByRole("list", { name: "Reviews, January 2026" });
  await expect(january.getByRole("link", { name: acidRap.title })).toBeVisible();
  // Another order has no months to group by.
  await pickSort(page, "Title", "A to Z");
  await expect(rowFor(page, acidRap.title)).toBeVisible();
  await expect(months(page)).toHaveCount(0);

  // Each choice outlives a reload, whichever this screen would open with.
  for (const picked of ["Covers", "List"] as const) {
    await page.goto("/");
    await layout(page, picked).click();
    // This device's choice, so not part of the address.
    await expect(page).toHaveURL(/\/$/);
    await page.reload();
    await expect(rowFor(page, acidRap.title)).toBeVisible();
    await expect(layout(page, picked)).toBeChecked();
    if (picked === "Covers") await expect(months(page)).toHaveCount(0);
    else await expect(january).toBeVisible();
  }

  // The chosen one again leaves it chosen.
  await layout(page, "List").click();
  await expect(layout(page, "List")).toBeChecked();
});

test("covers filter, sort, search and page as the list does, and open their Reviews", async ({ page }) => {
  const { search, takeOut } = await thirtyReviews(page);
  await page.goto("/");
  await layout(page, "Covers").click();

  await addTextChip(page, "Artist", [acidRap.artist]);
  await expect(page).toHaveURL(/\?artist=Chance%20the%20Rapper$/);
  await expect(rowFor(page, acidRap.title)).toBeVisible();
  await expect(rowFor(page, myIronLung.title)).toBeHidden();
  await page.getByRole("button", { name: `Remove Artist is ${acidRap.artist}` }).click();
  await expect(rowFor(page, myIronLung.title)).toBeVisible();

  await pickSort(page, "Rating", "Lowest first");
  await expectRatingsOrdered(page, (a, b) => a - b);
  // A cover doesn't otherwise show its type, so sorting by it does.
  await pickSort(page, "Type", "A to Z");
  await expect(rowFor(page, acidRap.title)).toContainText("Mixtape");

  await page.goto(`/?${search}&size=25`);
  await expect(layout(page, "Covers")).toBeChecked();
  await expect(rows(page)).toHaveCount(25);
  await expectNoSidewaysScroll(page);
  await page.getByRole("navigation", { name: "pagination" }).getByRole("link", { name: "Page 2" }).click();
  await expect(rows(page)).toHaveCount(5);
  await expect(layout(page, "Covers")).toBeChecked();
  await takeOut();

  await page.goto("/");
  await rowFor(page, acidRap.title).click();
  await expect(page.getByRole("heading", { level: 1, name: acidRap.title })).toBeVisible();
  // Back is the list as it was left.
  await page.getByRole("button", { name: "Back", exact: true }).click();
  await expect(page).toHaveURL(/\/$/);
  await expect(layout(page, "Covers")).toBeChecked();
});

test("the Backlog pages through every match, and keeps a page size of its own", async ({ page }) => {
  // Thirty entries only this search finds, by a Recommender nobody else has,
  // so the Backlog spans two pages at 25 whatever else the database holds.
  // Written through the API the browser uses, and taken out again at the end,
  // or at the start of the next run if this one failed partway.
  const recommender = "The backlog paging friend";
  const api = signedInApi(page);
  const leftOver = await api.get(`/api/backlog?q=${encodeURIComponent(recommender)}&page=1&size=500`);
  expect(leftOver.ok()).toBe(true);
  for (const { project } of ((await leftOver.json()) as { items: { project: { id: string } }[] }).items) {
    expect((await api.delete(`/api/backlog/${project.id}`)).ok()).toBe(true);
  }
  const projectIds: string[] = [];
  for (let i = 1; i <= 30; i++) {
    const response = await api.post("/api/backlog", {
      data: {
        project: {
          musicBrainzId: crypto.randomUUID(),
          artist: "The Backlog Pagers",
          title: `Waiting ${String(i).padStart(2, "0")}`,
          primaryType: "Album",
          secondaryTypes: [],
          firstReleaseDate: "2020",
          genres: [],
        },
        recommender,
      },
    });
    expect(response.ok()).toBe(true);
    projectIds.push(((await response.json()) as { project: { id: string } }).project.id);
  }
  const search = `q=${encodeURIComponent(recommender)}`;
  const entries = backlogRows(page).filter({ hasText: "The Backlog Pagers" });
  const range = (text: string) => page.getByText(text, { exact: true });
  const pager = page.getByRole("navigation", { name: "pagination" });
  const sizePicker = page.getByRole("combobox", { name: "Rows per page" });

  // At the default 100 everything fits, so there are no pages to pick.
  await page.goto(`/backlog?${search}`);
  await expect(page.getByText(/^30 in the Backlog$/)).toBeVisible();
  await expect(entries).toHaveCount(30);
  await expect(range("1–30 of 30")).toBeVisible();
  await expect(pager).toBeHidden();

  await sizePicker.click();
  await page.getByRole("option", { name: "25 per page" }).click();
  await expect(page).toHaveURL(new RegExp(`/backlog\\?${search}&size=25$`));
  await expect(entries).toHaveCount(25);
  await expect(range("1–25 of 30")).toBeVisible();

  await pager.getByRole("link", { name: "Page 2" }).click();
  await expect(page).toHaveURL(new RegExp(`/backlog\\?${search}&page=2&size=25$`));
  await expect(entries).toHaveCount(5);
  await expect(range("26–30 of 30")).toBeVisible();
  await expect(page.getByText(/^30 in the Backlog$/)).toBeVisible();

  await pager.getByRole("link", { name: "Go to previous page" }).click();
  await expect(page).toHaveURL(new RegExp(`/backlog\\?${search}&size=25$`));
  await expect(entries).toHaveCount(25);

  // A bookmark past the end shows the last page.
  await page.goto(`/backlog?${search}&page=9&size=25`);
  await expect(page).toHaveURL(new RegExp(`/backlog\\?${search}&page=2&size=25$`));
  await expect(entries).toHaveCount(5);

  // Remembered without the URL saying so, and by the Backlog alone.
  await page.goto(`/backlog?${search}`);
  await expect(entries).toHaveCount(25);
  await expect(range("1–25 of 30")).toBeVisible();
  await page.goto("/");
  await expect(sizePicker).toHaveText("100 per page");

  for (const id of projectIds) expect((await api.delete(`/api/backlog/${id}`)).ok()).toBe(true);
});

/** The number a column or a ranking's row says it stands for: "Rated 9: 20 reviews", "Sam, 13 reviews, average 8.5". */
const countOf = (name: string) => Number(/(\d+) reviews?(?:,|\.|$)/.exec(name)![1]);

/**
 * Follows one of the page's numbers to the Reviews list, checks the list has
 * as many Reviews as the number said, and comes back.
 */
const expectListedAsCounted = async (page: Page, link: Locator, chips: string[]) => {
  const stats = page.url();
  const count = countOf((await link.getAttribute("aria-label"))!);
  await link.click();
  await expect(page.getByRole("heading", { name: "Reviews", level: 1 })).toBeVisible();
  for (const chip of chips) await expect(page.getByRole("button", { name: chip, exact: true })).toBeVisible();
  await expect(page.getByText(new RegExp(`^${count} Reviews?$`))).toBeVisible();
  await page.goBack();
  await expect(page).toHaveURL(stats);
  await expect(page.getByRole("heading", { name: "Stats", level: 1 })).toBeVisible();
};

// A year nothing else is reviewed in, so its numbers are this journey's alone.
// The artist's name needs every escape the list's URL has.
test("Stats for a year picked open the Reviews behind them, and keep up when one changes", async ({ page }) => {
  const api = signedInApi(page);
  const artist = "!Fixture, the \\Counted";
  const reviewIds: string[] = [];
  for (const [title, rating, recommender, dateReviewed, firstReleaseDate] of [
    ["First Counted", 9, "Counting friend", "2012-01-01", "1999-12-31"],
    ["Last Counted", 7, "Counting friend", "2012-12-31", "2000"],
    ["Undated Counted", 7, "", "2012-12-01", null],
  ] as const) {
    const response = await api.post("/api/reviews", {
      data: {
        project: {
          musicBrainzId: crypto.randomUUID(),
          artist,
          title,
          primaryType: "Album",
          secondaryTypes: [],
          firstReleaseDate,
          genres: [],
        },
        rating,
        notes: "",
        highlights: "",
        recommender,
        dateReviewed,
        ownedPhysically: rating === 9,
      },
    });
    expect(response.ok()).toBe(true);
    reviewIds.push(((await response.json()) as { id: string }).id);
  }

  await page.goto("/");
  await statsTab(page).click();
  await expect(page).toHaveURL(/\/stats$/);
  await expect(statsTab(page)).toHaveAttribute("aria-current", "page");
  const period = page.getByRole("combobox", { name: "Period" });
  await expect(period).toHaveText("All time");
  await expect(page.getByRole("heading", { name: "Reviews by year" })).toBeVisible();
  await expectNoSidewaysScroll(page);

  await period.click();
  await page.getByRole("option", { name: "2012" }).click();
  await expect(page).toHaveURL(/\/stats\?year=2012$/);
  await expect(page.getByText("3 reviews · 7.7 average · 1 owned")).toBeVisible();
  await expect(page.getByRole("heading", { name: "Best of 2012" })).toBeVisible();
  await expectNoSidewaysScroll(page);

  const within = "Date reviewed is 1 Jan 2012–31 Dec 2012";
  const link = (name: string) => page.getByRole("link", { name, exact: true });
  await expectListedAsCounted(page, link("Rated 7: 2 reviews"), ["Rating is 7", within]);
  await expectListedAsCounted(page, link("December 2012: 2 reviews"), ["Date reviewed is 1 Dec 2012–31 Dec 2012"]);
  await expectListedAsCounted(page, link(`${artist}, 3 reviews, average 7.7`), [`Artist is ${artist}`, within]);
  await expectListedAsCounted(page, link("Counting friend, 2 reviews, average 8.0"), [
    "Recommender is Counting friend",
    within,
  ]);
  await expectListedAsCounted(page, link("1990s, 1 review, average 9.0"), ["Release year is 1990–1999", within]);
  await expect(page.getByText("1 review had none.")).toHaveCount(2);

  // The order holds through a reload, as the year does.
  await page.getByRole("radio", { name: "Highest average" }).click();
  await page.reload();
  await expect(period).toHaveText("2012");
  await expect(page.getByRole("radio", { name: "Highest average" })).toBeChecked();
  await expect(page.getByText("With 2 or more reviews.", { exact: true })).toBeVisible();

  // Opened from Stats, a Review is still Stats', and revising it is counted.
  await page.getByRole("link", { name: "First Counted" }).click();
  await expect(statsTab(page)).toHaveAttribute("aria-current", "page");
  await page.getByRole("button", { name: "Edit" }).click();
  await rate(page, 10);
  await page.getByRole("button", { name: "Save" }).click();
  await page.getByRole("button", { name: "Back", exact: true }).click();
  await expect(link("Rated 10: 1 review")).toBeVisible();
  await expect(page.getByText("3 reviews · 8.0 average · 1 owned")).toBeVisible();

  // Back past the year picked is all time again.
  await page.goBack();
  await expect(page).toHaveURL(/\/stats$/);
  await expect(period).toHaveText("All time");

  // A year is a column too, and tapping it turns the page to that year.
  await page.getByRole("link", { name: "2012: 3 reviews. Show 2012" }).press("Enter");
  await expect(page).toHaveURL(/\/stats\?year=2012$/);
  await expect(page.getByRole("heading", { name: "Reviews by month" })).toBeVisible();
  await expect(period).toBeFocused();

  for (const id of reviewIds) expect((await api.delete(`/api/reviews/${id}`)).ok()).toBe(true);
});
