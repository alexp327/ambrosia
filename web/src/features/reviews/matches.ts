import type { Project } from "../../lib/api";

/**
 * The one way this app searches: a case-insensitive substring across artist
 * and title. Used by the Review list and by the Project chooser, which both
 * hold everything in memory already.
 */
export function matchesText(project: Project, text: string): boolean {
  const needle = text.trim().toLowerCase();
  if (needle === "") return true;

  return `${project.artist} ${project.title}`.toLowerCase().includes(needle);
}
