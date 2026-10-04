import { describe, expect, it } from "vitest";
import { fromIsoDate, linerNoteDate, localToday, toIsoDate } from "./date";

describe("linerNoteDate", () => {
  it("reads as a liner note: weekday, day, month, year", () => {
    expect(linerNoteDate("2026-10-03")).toBe("Sat · 3 Oct 2026");
  });

  it("does not pad a single-digit day", () => {
    expect(linerNoteDate("1994-04-09")).toBe("Sat · 9 Apr 1994");
  });

  // Read as UTC, the first of a month would fall on the last of the one
  // before anywhere west of Greenwich.
  it("keeps the day it was given, whatever the time zone", () => {
    expect(linerNoteDate("2026-11-01")).toBe("Sun · 1 Nov 2026");
  });
});

describe("localToday", () => {
  // Late evening west of Greenwich is already tomorrow in UTC.
  it("is the reviewer's date, not UTC's", () => {
    expect(localToday(new Date(2026, 9, 3, 23, 59))).toBe("2026-10-03");
  });

  it("pads the month and day", () => {
    expect(localToday(new Date(2026, 0, 5))).toBe("2026-01-05");
  });
});

describe("fromIsoDate and toIsoDate", () => {
  it("round-trip a date the API sent", () => {
    expect(toIsoDate(fromIsoDate("2026-02-28"))).toBe("2026-02-28");
  });

  it("read the date as local midnight", () => {
    const date = fromIsoDate("2026-10-03");
    expect([date.getFullYear(), date.getMonth(), date.getDate(), date.getHours()]).toEqual([
      2026, 9, 3, 0,
    ]);
  });
});
