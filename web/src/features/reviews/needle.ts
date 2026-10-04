/** Every rating a Review can have, lowest first. */
export const RATINGS = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10] as const;

const LOWEST = RATINGS[0];
const HIGHEST = RATINGS[RATINGS.length - 1];

/** Degrees either side of upright the VU needle can swing. */
export const NEEDLE_SWEEP = 50;

/**
 * Where the VU meter's needle points for a rating, in degrees clockwise from
 * upright: 1 is hard left, 10 hard right, evenly spaced between. Clamped, so a
 * rating the API would refuse still leaves the needle on the dial.
 */
export function needleAngle(rating: number): number {
  const clamped = Math.min(HIGHEST, Math.max(LOWEST, rating));
  return ((clamped - LOWEST) / (HIGHEST - LOWEST)) * 2 * NEEDLE_SWEEP - NEEDLE_SWEEP;
}
