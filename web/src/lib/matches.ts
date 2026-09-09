import type { Project } from "./api";

/**
 * How the Review list filters: a case-insensitive substring across artist and
 * title, in the browser, because the list is already there in full. The Project
 * chooser does not use it — searching the catalogue is the API's job, and the
 * browser never holds the catalogue.
 */
export function matchesText(project: Project, text: string): boolean {
  const needle = text.trim().toLowerCase();
  if (needle === "") return true;

  return `${project.artist} ${project.title}`.toLowerCase().includes(needle);
}
