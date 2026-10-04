/** Every rating a Review can have, lowest first. */
export const RATINGS = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10] as const;

export type SegmentColour = "green" | "yellow" | "red";

/**
 * The colour of one segment of the rating's level bar, numbered from the
 * bottom. Like a mixer's peak meter: green for most of the run, yellow as it
 * nears the top, red at the top.
 */
export function segmentColour(segment: number): SegmentColour {
  if (segment >= 9) return "red";
  if (segment >= 7) return "yellow";
  return "green";
}
