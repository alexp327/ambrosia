import { describe, expect, it } from "vitest";
import { pickQuery, rolledTo, rollQuery } from "./random";
import { readView } from "./view";

describe("rollQuery", () => {
  // What Random picks from: what narrows the list, not how it's ordered.
  it("carries the filters and the search, never the sort", () => {
    expect(rollQuery(readView("type=Album&q=nas&sort=title"))).toBe("type=Album&q=nas");
  });

  it("leaves out a chip switched off", () => {
    expect(rollQuery(readView("type=Album&~artist=Nas"))).toBe("type=Album");
  });

  it("is empty for the whole Backlog", () => {
    expect(rollQuery(readView("sort=-recommended"))).toBe("");
  });

  // A roll address written before Random moved to the server carried the sort,
  // which the API now refuses; read back, it still rolls.
  it("drops what an old roll address carried that a pick doesn't take", () => {
    expect(rollQuery(readView("priority=yes&sort=artist&page=2&size=25"))).toBe("priority=yes");
  });
});

describe("pickQuery", () => {
  it("is the roll query as it stands for Random", () => {
    expect(pickQuery("type=Album")).toBe("type=Album");
  });

  // Roll again names the entry on screen so it never lands there.
  it("adds the entry to leave out for Roll again", () => {
    expect(pickQuery("type=Album", "a1")).toBe("type=Album&except=a1");
    expect(pickQuery("", "a1")).toBe("except=a1");
  });
});

describe("rolledTo", () => {
  // Onto the picked entry's page, keeping the query so Roll again picks from
  // the same filters.
  it("goes to the picked entry, carrying the query it was picked from", () => {
    expect(rolledTo("b", "type=Album&q=nas")).toBe("/backlog/b?roll=type%3DAlbum%26q%3Dnas");
  });

  it("carries an empty query for the whole Backlog", () => {
    expect(rolledTo("b", "")).toBe("/backlog/b?roll=");
  });
});
