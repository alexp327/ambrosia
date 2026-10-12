import { expect, test, type Page } from "@playwright/test";
import { linerNoteDate, toIsoDate } from "../src/lib/date";

/**
 * The journeys a reviewer actually performs, against seeded fixture data: the
 * database is not empty when these start, and they must not assume it is.
 *
 * Serial and in one file on purpose. The stack has one database, and these
 * steps hand state to each other the way a person's session does — deleting a
 * fixture Review is what frees its Project up to be reviewed again.
 */
test.describe.configure({ mode: "serial" });

// Seeded with --seed-fixtures. See Ambrosia.Api/Data/FixtureData.cs.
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
const searchTab = (page: Page) => bar(page).getByRole("link", { name: "Search" });
const backlogTab = (page: Page) => bar(page).getByRole("link", { name: "Backlog" });
const reduxQueueTab = (page: Page) => bar(page).getByRole("link", { name: "Crate" });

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

/** The Reviews on the screen, once the list has loaded. */
const rows = (page: Page) => page.getByRole("main").getByRole("listitem");

/** Flags or unflags a Review for a Redux Review and saves, from its own screen. */
const setFlaggedForRedux = async (page: Page, flagged: boolean) => {
  await page.getByRole("button", { name: "Edit" }).click();
  await page.getByRole("switch", { name: "Put it in the Crate" }).setChecked(flagged);
  await page.getByRole("button", { name: "Save" }).click();
  // Not the toast: the last save's may still be up. The form closes once the
  // save, and the list's refetch, have landed.
  await expect(page.getByRole("button", { name: "Edit" })).toBeVisible();
};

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
  await expect(page.getByText(/^\d+ of \d+ Reviews$/)).toBeVisible();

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
  await expect(page.getByText(/ of \d+ Reviews$/)).toBeHidden();
});

test("a filter nothing matches says so, and Clear filters brings everything back", async ({ page }) => {
  await page.goto("/");

  // Every rating is at least 1, so this excludes them all.
  await addRatingChip(page, { compare: "At least", ratings: [1], negated: true });
  // Written the way it reads, not percent-encoded, so a bookmark is legible.
  await expect(page).toHaveURL(/\?rating=!1\.\.$/);
  await expect(page.getByText(/^0 of \d+ Reviews$/)).toBeVisible();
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
  await expect(page.getByText(/ of \d+ Reviews$/)).toBeHidden();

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

// Acid Rap is flagged for a Redux Review and not owned. My Iron Lung is
// neither until this journey marks it owned, which it undoes at the end for the
// next project's run. Illmatic is left out: a later journey recreates it.
test("Owned Physically and Redux chips narrow the list, both sort yes first, and rows mark them", async ({ page }) => {
  await page.goto("/");
  await rowFor(page, myIronLung.title).click();
  await setOwnedPhysically(page, true);
  await reviewsTab(page).click();

  await expect(rowFor(page, myIronLung.title).getByRole("img", { name: "Owned physically" })).toBeVisible();
  await expect(rowFor(page, myIronLung.title).getByRole("img", { name: "In the Crate" })).toBeHidden();
  await expect(rowFor(page, acidRap.title).getByRole("img", { name: "In the Crate" })).toBeVisible();
  await expect(rowFor(page, acidRap.title).getByRole("img", { name: "Owned physically" })).toBeHidden();

  await page.getByRole("button", { name: "Filter", exact: true }).click();
  await chipEditor(page).getByRole("button", { name: "Owned physically", exact: true }).click();
  await chipEditor(page).getByRole("button", { name: "Apply" }).click();
  await expect(page).toHaveURL(/\?ownedPhysically=yes$/);
  await expect(rowFor(page, myIronLung.title)).toBeVisible();
  await expect(rowFor(page, acidRap.title)).toBeHidden();

  // Combined with another chip, each narrows further.
  await page.getByRole("button", { name: "Filter", exact: true }).click();
  await chipEditor(page).getByRole("button", { name: "In the Crate", exact: true }).click();
  await chipEditor(page).getByRole("radio", { name: "No" }).click();
  await chipEditor(page).getByRole("button", { name: "Apply" }).click();
  await expect(page).toHaveURL(/\?ownedPhysically=yes&redux=no$/);
  await expect(rowFor(page, myIronLung.title)).toBeVisible();
  await page.getByRole("button", { name: "In the Crate is no", exact: true }).click();
  await chipEditor(page).getByRole("radio", { name: "Yes" }).click();
  await chipEditor(page).getByRole("button", { name: "Apply" }).click();
  await expect(page).toHaveURL(/\?ownedPhysically=yes&redux=yes$/);
  await expect(rowFor(page, myIronLung.title)).toBeHidden();
  await expect(rowFor(page, acidRap.title)).toBeHidden();
  await page.goto("/");

  await pickSort(page, "Owned physically", "Yes first");
  await expect(page).toHaveURL(/\?sort=-ownedPhysically$/);
  await expectFixturesOrdered(page, [myIronLung.title, acidRap.title]);
  await pickSort(page, "In the Crate", "Yes first");
  await expect(page).toHaveURL(/\?sort=-redux$/);
  await expectFixturesOrdered(page, [acidRap.title, myIronLung.title]);
  await pickSort(page, "In the Crate", "No first");
  await expectFixturesOrdered(page, [myIronLung.title, acidRap.title]);

  await rowFor(page, myIronLung.title).click();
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
  await rowFor(page, acidRap.title).click();
  // A Review is part of Reviews.
  await expect(reviewsTab(page)).toHaveAttribute("aria-current", "page");
});

test("the Redux Queue holds only what's flagged for a redux review", async ({ page }) => {
  await page.goto("/");

  await reduxQueueTab(page).click();
  await expect(page).toHaveURL(/\/redux$/);
  await expect(reduxQueueTab(page)).toHaveAttribute("aria-current", "page");
  await expect(rowFor(page, acidRap.title)).toBeVisible();
  await expect(rowFor(page, myIronLung.title)).toBeHidden();

  // The badge counts the Redux Queue.
  await expect(reduxQueueTab(page)).toHaveAccessibleName(`Crate (${await rows(page).count()})`);
});

test("a Review opened from the Redux Queue keeps its tab active", async ({ page }) => {
  await page.goto("/redux");

  await rowFor(page, acidRap.title).click();
  await expect(page).toHaveURL(/\/reviews\/[0-9a-f-]{36}$/);
  await expect(reduxQueueTab(page)).toHaveAttribute("aria-current", "page");
  await expect(reviewsTab(page)).not.toHaveAttribute("aria-current");

  // The same Review opened from a link elsewhere has no origin, so it falls
  // back to Reviews. A new tab, because a reload keeps the origin, as it should.
  const direct = await page.context().newPage();
  await direct.goto(page.url());
  await expect(reviewsTab(direct)).toHaveAttribute("aria-current", "page");
  await expect(reduxQueueTab(direct)).not.toHaveAttribute("aria-current");
});

test("flagging a Review adds it to the Redux Queue, and unflagging removes it", async ({ page }) => {
  await page.goto("/redux");
  await expect(rowFor(page, acidRap.title)).toBeVisible();
  const before = await rows(page).count();

  await reviewsTab(page).click();
  await rowFor(page, myIronLung.title).click();
  await setFlaggedForRedux(page, true);

  await reduxQueueTab(page).click();
  await expect(rowFor(page, myIronLung.title)).toBeVisible();
  await expect(rows(page)).toHaveCount(before + 1);
  await expect(reduxQueueTab(page)).toHaveAccessibleName(`Crate (${before + 1})`);

  await rowFor(page, myIronLung.title).click();
  await setFlaggedForRedux(page, false);

  await reduxQueueTab(page).click();
  await expect(rowFor(page, myIronLung.title)).toBeHidden();
  await expect(rows(page)).toHaveCount(before);
  await expect(reduxQueueTab(page)).toHaveAccessibleName(`Crate (${before})`);
});

test("the footer credits its sources and its author", async ({ page }) => {
  await page.goto("/");

  const footer = page.getByRole("contentinfo");
  await expect(footer).toContainText("Data from MusicBrainz · Cover art from Cover Art Archive");
  await expect(footer).toContainText(/Cat\. No\. AMB-\S+ · \S+/);
  await expect(footer).toContainText(/\d+ Reviews? · Average \d+\.\d · \d+ in the Backlog/);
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
  await rate(page, 7);
  await page.getByRole("switch", { name: "Put it in the Crate" }).check();
  await page.getByRole("button", { name: "Save" }).click();

  await expect(page.getByText("Saved to the record")).toBeVisible();
  await expect(page.getByText("7/10")).toBeVisible();
  const redux = page.getByRole("term").filter({ hasText: "In the Crate" });
  await expect(redux.locator("xpath=following-sibling::dd[1]")).toHaveText("Yes");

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
  await expect(trigger).toHaveText(linerNoteDate(toIsoDate(now)));

  // Nothing after today: a whole month ahead, every day is out of reach.
  await trigger.click();
  await sheet.getByRole("button", { name: /next month/i }).click();
  await expect(grid.locator("button", { hasText: /^15$/ })).toBeDisabled();

  const lastMonth = new Date(now.getFullYear(), now.getMonth() - 1, 15);
  await sheet.getByRole("button", { name: /previous month/i }).click();
  await sheet.getByRole("button", { name: /previous month/i }).click();
  await grid.locator("button", { hasText: /^15$/ }).click();
  await expect(sheet).toBeHidden();
  await expect(trigger).toHaveText(linerNoteDate(toIsoDate(lastMonth)));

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
  await page.getByRole("main").getByRole("button", { name: "Search" }).click();
};

/** One search result, found by its title. */
const resultFor = (page: Page, title: string) =>
  page.getByRole("main").getByRole("listitem").filter({ hasText: title });

test("creating a review lands back in a list that already contains it", async ({ page }) => {
  await page.goto("/");
  await searchTab(page).click();

  // Free again, because the journey above deleted its Review.
  await search(page, illmatic.title);
  // Art helps pick the right release, and confirms it once picked.
  const art = page.getByRole("img", { name: `Cover art for ${illmatic.title}` });
  await expect(art).toBeVisible();
  await resultFor(page, illmatic.title).getByRole("button", { name: "Review" }).click();
  await expect(art).toBeVisible();
  await rate(page, 10);
  await page.getByRole("button", { name: "Save review" }).click();

  await expect(page).toHaveURL(/\/$/);
  await expect(page.getByText("Saved to the record")).toBeVisible();
  // Not in the Backlog, so there's nothing to offer to take out of it.
  await expect(page.getByText("Remove from Backlog?")).toBeHidden();
  await expect(rowFor(page, illmatic.title)).toContainText("10");
});

test("reviewing something the catalogue has no project for creates one", async ({ page }) => {
  await page.goto("/search");

  await search(page, unreviewed.title);
  await resultFor(page, unreviewed.title).getByRole("button", { name: "Review" }).click();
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
  await resultFor(page, acidRap.title).getByRole("link", { name: "Review" }).click();

  await expect(page).toHaveURL(/\/reviews\/[0-9a-f-]{36}$/);
  await expect(page.getByRole("heading", { name: acidRap.title })).toBeVisible();
});

test("a search result added to the Backlog with a Recommender is on the Backlog page", async ({ page }, testInfo) => {
  // One per project: nothing yet takes an entry out of the Backlog, so the
  // phone's run can't reuse what the desktop's added.
  const { title } = testInfo.project.name === "phone" ? myIronLung : acidRap;
  await page.goto("/");
  await searchTab(page).click();
  await search(page, title);

  await resultFor(page, title).getByRole("button", { name: "Backlog" }).click();
  const modal = page.getByRole("dialog");
  await expect(modal.getByRole("heading", { name: title })).toBeVisible();
  // Someone who recommended a fixture Review, offered to pick rather than retype.
  await modal.getByLabel("Recommenders").getByRole("radio").first().click();
  const recommender = await modal.getByLabel("Recommended by").inputValue();
  expect(recommender).not.toBe("");
  await modal.getByRole("button", { name: "Add" }).click();
  await expect(modal).toBeHidden();

  // Marked from the Backlog the screen holds, without searching again.
  await expect(resultFor(page, title)).toContainText("In Backlog");
  await expect(resultFor(page, title).getByRole("button", { name: "Backlog" })).toBeHidden();

  await backlogTab(page).click();
  await expect(page).toHaveURL(/\/backlog$/);
  const row = page.getByRole("row").filter({ hasText: title });
  await expect(row).toBeVisible();
  await expect(page.getByRole("contentinfo")).toContainText(/\d+ in the Backlog/);
});

test("the Backlog narrows by a chip and a search, sorts, and keeps it all in the URL", async ({ page }, testInfo) => {
  // What the run before added, which already has a Review.
  const { artist, title } = testInfo.project.name === "phone" ? myIronLung : acidRap;
  const searched = artist.toLowerCase();
  const searchBox = page.getByRole("searchbox", { name: "Search the Backlog" });
  await page.goto("/backlog");
  const row = page.getByRole("row").filter({ hasText: title });
  await expect(row).toBeVisible();
  await expect(page.getByRole("button", { name: "Sort: Date added, oldest first" })).toBeVisible();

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
  await expect(page.getByText(/^\d+ of \d+ in the Backlog$/)).toBeVisible();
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

test("a Backlog entry is reviewed from its page, with its Recommender carried over", async ({ page }) => {
  // Typed rather than picked, so it's a name that only the Backlog knows.
  const recommender = "The record shop clerk";
  await page.goto("/search");
  await search(page, unreviewed.title);
  await resultFor(page, unreviewed.title).getByRole("button", { name: "Backlog" }).click();
  const modal = page.getByRole("dialog");
  await modal.getByLabel("Recommended by").fill(recommender);
  await modal.getByRole("button", { name: "Add" }).click();
  await expect(modal).toBeHidden();

  // Carried over from Search as well, into the same form.
  await resultFor(page, unreviewed.title).getByRole("button", { name: "Review" }).click();
  await expect(page.getByLabel("Recommended by")).toHaveValue(recommender);
  await page.getByRole("button", { name: "← Pick something else" }).click();

  await backlogTab(page).click();
  await page.getByRole("row").filter({ hasText: unreviewed.title }).click();
  await expect(page).toHaveURL(/\/backlog\/[0-9a-f-]{36}$/);
  await expect(page.getByRole("heading", { name: unreviewed.title })).toBeVisible();
  await expect(page.getByRole("main")).toContainText(recommender);
  await expect(backlogTab(page)).toHaveAttribute("aria-current", "page");

  await page.getByRole("button", { name: "Review it" }).click();
  await expect(page.getByLabel("Recommended by")).toHaveValue(recommender);
  await rate(page, 7);
  await page.getByRole("button", { name: "Save review" }).click();
  await expect(rowFor(page, unreviewed.title)).toContainText("7");
  // Kept for a redux listen: declining the offer leaves the entry be.
  await expect(page.getByText("Remove from Backlog?")).toBeVisible();
  await page.getByRole("button", { name: "Keep", exact: true }).click();

  // Still in the Backlog, now with the Review it has: Revise Review, not Review it.
  await backlogTab(page).click();
  await page.getByRole("row").filter({ hasText: unreviewed.title }).click();
  await expect(page.getByRole("main")).toContainText("7/10");
  await page.getByRole("link", { name: "Revise Review" }).click();
  await expect(page.getByLabel("Recommended by")).toHaveValue(recommender);
  await page.getByRole("button", { name: "Cancel" }).click();

  // Unreviewed and out of the Backlog again, so the next project's run starts
  // where this one did.
  await page.getByRole("button", { name: "Delete" }).click();
  await page.getByRole("alertdialog").getByRole("button", { name: "Yes, delete it" }).click();
  await expect(rowFor(page, unreviewed.title)).toBeHidden();
  await backlogTab(page).click();
  await page.getByRole("row").filter({ hasText: unreviewed.title }).click();
  await expect(page.getByRole("button", { name: "Review it" })).toBeVisible();
  await page.getByRole("button", { name: "Remove from Backlog" }).click();
  await expect(page).toHaveURL(/\/backlog$/);
  await expect(page.getByRole("row").filter({ hasText: unreviewed.title })).toBeHidden();
});

test("reviewing a backlogged Project offers to take it out of the Backlog", async ({ page }) => {
  await page.goto("/search");
  await search(page, unreviewed.title);
  await resultFor(page, unreviewed.title).getByRole("button", { name: "Backlog" }).click();
  const modal = page.getByRole("dialog");
  await modal.getByRole("button", { name: "Add" }).click();
  await expect(modal).toBeHidden();

  await resultFor(page, unreviewed.title).getByRole("button", { name: "Review" }).click();
  await rate(page, 8);
  await page.getByRole("button", { name: "Save review" }).click();
  await expect(rowFor(page, unreviewed.title)).toContainText("8");

  await expect(page.getByText("Remove from Backlog?")).toBeVisible();
  await page.getByRole("button", { name: "Remove", exact: true }).click();
  await expect(page.getByText("Remove from Backlog?")).toBeHidden();

  await backlogTab(page).click();
  await expect(page).toHaveURL(/\/backlog$/);
  // Loaded, with what earlier journeys left in it, before looking for a gap.
  await expect(page.getByRole("row").nth(1)).toBeVisible();
  await expect(page.getByRole("row").filter({ hasText: unreviewed.title })).toBeHidden();

  // Revising a Review is not creating one: no offer.
  await reviewsTab(page).click();
  await rowFor(page, unreviewed.title).click();
  await page.getByRole("button", { name: "Edit" }).click();
  await rate(page, 9);
  await page.getByRole("button", { name: "Save" }).click();
  await expect(page.getByRole("button", { name: "Edit" })).toBeVisible();
  await expect(page.getByText("Remove from Backlog?")).toBeHidden();

  // Unreviewed again, so the next project's run starts where this one did.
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
    await resultFor(page, title).getByRole("button", { name: "Backlog" }).click();
    const modal = page.getByRole("dialog");
    await modal.getByLabel("Recommended by").fill(recommender);
    await modal.getByRole("button", { name: "Add" }).click();
    await expect(modal).toBeHidden();
  }

  await page.goto(`/backlog?q=${encodeURIComponent("nothing in the backlog is called this")}`);
  await expect(page.getByText("Nothing in the Backlog fits that.")).toBeVisible();
  await expect(page.getByRole("button", { name: "Random" })).toBeDisabled();

  await page.goto(`/backlog?q=${encodeURIComponent(recommender)}`);
  await expect(page.getByRole("row").filter({ hasText: illmatic.title })).toBeVisible();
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
    await page.getByRole("row").filter({ hasText: title }).click();
    await expect(page.getByRole("heading", { name: title })).toBeVisible();
    await expect(page.getByRole("button", { name: "Roll again" })).toBeHidden();
    // Out of the Backlog again, as the journey found it.
    await page.getByRole("button", { name: "Remove from Backlog" }).click();
    await expect(page).toHaveURL(/\/backlog$/);
  }
});
