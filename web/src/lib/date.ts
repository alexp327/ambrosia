/*
 * The API speaks in `YYYY-MM-DD` with no time zone, and means the reviewer's
 * own calendar day. Date's string parsing and toISOString both read that as
 * UTC, which moves the day for anyone west of Greenwich, so these build and
 * read dates from their local parts instead.
 */

const weekdays = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];
export const months = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];

/** Local midnight on the given day. */
export function fromIsoDate(iso: string): Date {
  const [year, month, day] = iso.split("-").map(Number);
  return new Date(year, month - 1, day);
}

export function toIsoDate(date: Date): string {
  const month = String(date.getMonth() + 1).padStart(2, "0");
  const day = String(date.getDate()).padStart(2, "0");
  return `${date.getFullYear()}-${month}-${day}`;
}

/** Today on the reviewer's calendar, which past late evening is not UTC's. */
export function localToday(now: Date = new Date()): string {
  return toIsoDate(now);
}

/**
 * "Sat · 3 Oct 2026", as a sleeve's liner notes would date a session. Spelled
 * out by hand rather than by locale, so it reads the same on every device.
 */
export function linerNoteDate(iso: string): string {
  const date = fromIsoDate(iso);
  return `${weekdays[date.getDay()]} · ${date.getDate()} ${months[date.getMonth()]} ${date.getFullYear()}`;
}

/** "3 Oct 2026": a liner note's date without the weekday, for where space is short. */
export function shortDate(iso: string): string {
  const date = fromIsoDate(iso);
  return `${date.getDate()} ${months[date.getMonth()]} ${date.getFullYear()}`;
}
