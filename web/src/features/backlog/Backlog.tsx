import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { CoverArt } from "../projects/CoverArt";
import { releaseYear } from "../reviews/format";
import { dateAdded } from "./backlog";
import { useBacklog } from "./queries";

/**
 * What's waiting to be listened to, longest-waiting first, as the API orders
 * it. A plain table for now: the Backlog's own filters and sorts come later,
 * over the same list machinery the Reviews use (ADR-0013).
 */
export function Backlog() {
  const { data: entries, error } = useBacklog();

  if (error !== null) {
    return (
      <Alert variant="destructive">
        <AlertTitle>Could not load the Backlog</AlertTitle>
        <AlertDescription>{error.message}</AlertDescription>
      </Alert>
    );
  }
  if (entries === undefined) return <p className="m-0">Loading…</p>;

  return (
    <>
      <h1 className="mt-0 mb-3 font-display text-4xl font-normal tracking-wide">Backlog</h1>
      {entries.length === 0 ? (
        <p className="m-0">Nothing in the Backlog. Search for something to spin next.</p>
      ) : (
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>
                <span className="sr-only">Cover</span>
              </TableHead>
              <TableHead>Artist</TableHead>
              <TableHead>Title</TableHead>
              <TableHead>Type</TableHead>
              <TableHead>Year</TableHead>
              <TableHead>Added</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {entries.map(({ id, project, dateAdded: added }) => (
              <TableRow key={id}>
                <TableCell>
                  <CoverArt url={project.coverArtUrl} title={project.title} />
                </TableCell>
                <TableCell>{project.artist}</TableCell>
                <TableCell className="font-display text-xl tracking-wide">{project.title}</TableCell>
                <TableCell>{project.type}</TableCell>
                <TableCell className="tabular-nums">{releaseYear(project.firstReleaseDate)}</TableCell>
                <TableCell className="tabular-nums">{dateAdded(added)}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}
    </>
  );
}
