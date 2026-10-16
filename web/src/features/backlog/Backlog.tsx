import { Link, useNavigate, useSearchParams } from "react-router";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { FilterChips } from "../../listing/FilterChips";
import { ListPager } from "../../listing/ListPager";
import { rememberedSize } from "../../listing/rememberedSize";
import { SortControl } from "../../listing/SortControl";
import { shortDate } from "../../lib/date";
import { activeChips } from "../../listing/view";
import { CoverArt } from "../projects/CoverArt";
import { releaseYear } from "../reviews/format";
import { PriorityChip } from "./PriorityChip";
import { useBacklog, useBacklogPickerValues } from "./queries";
import { rollQuery } from "./random";
import { useRoll } from "./useRoll";
import { apiQuery, backlogList, changeView, pageSize, readView, rowDetail, writeView, type ListView } from "./view";

/**
 * The values the Artist, Type, Genre and Recommender chips offer, keyed by
 * their fields, from the whole Backlog.
 */
function useTextOptions() {
  const { data, error } = useBacklogPickerValues();
  return {
    data: data && { artist: data.artists, type: data.types, genre: data.genres, recommender: data.recommenders },
    error,
  };
}

const filterable = { ...backlogList, useTextOptions };

/**
 * What's waiting to be listened to, a page at a time, narrowed by the chips
 * and the search in the URL and ordered by its sort, priority first and then
 * longest-waiting unless it says otherwise. All of it is applied by the API
 * (ADR-0011, ADR-0015); the URL is the only copy, so reload, back and a
 * bookmark all keep the view.
 *
 * A row opens its entry. The whole row takes a tap, which is what a thumb
 * expects of a table on a phone; the title is the link, which is what a
 * keyboard or a screen reader finds.
 */
export function Backlog() {
  const [searchParams] = useSearchParams();
  const navigate = useNavigate();
  const view = readView(searchParams);
  const size = pageSize(view, rememberedSize(backlogList));
  const { data: page, error, isPlaceholderData } = useBacklog(apiQuery({ ...view, size }));

  // A new history entry per change, so back steps through the views. Typing
  // in the search replaces it instead, so back isn't a letter at a time.
  const go = (next: ListView, replace = false) => navigate({ search: writeView(next) }, { replace });
  const narrowed = activeChips(view).length > 0 || view.q !== undefined;

  // From everything the filters and search leave, not only the rows on
  // screen, and onto its page rather than the Review form: the reviewer
  // decides what to do with it once they see what it is.
  const { roll, isPending: rolling } = useRoll();

  if (error !== null) {
    return (
      <Alert variant="destructive">
        <AlertTitle>Could not load the Backlog</AlertTitle>
        <AlertDescription>{error.message}</AlertDescription>
      </Alert>
    );
  }
  if (page === undefined) return <p className="m-0">Loading…</p>;

  const { items: entries, total } = page;

  return (
    <>
      <h1 className="mt-0 mb-3 font-display text-4xl font-normal tracking-wide">Backlog</h1>
      {total === 0 && !narrowed ? (
        <p className="m-0">Nothing in the Backlog. Search for something to spin next.</p>
      ) : (
        <>
          <Input
            className="mb-3"
            type="search"
            value={view.q ?? ""}
            onChange={(event) => go(changeView(view, { q: event.target.value }), true)}
            placeholder="Search artist, title or recommender"
            aria-label="Search the Backlog"
          />
          {/* The sort on a line of its own, so a long row of chips scrolls without it. */}
          <div className="mb-3 flex flex-col gap-2">
            <FilterChips list={filterable} chips={view.chips} onChange={(chips) => go(changeView(view, { chips }))} />
            <div className="flex items-center justify-between gap-3">
              <SortControl list={backlogList} sort={view.sort} onChange={(sort) => go(changeView(view, { sort }))} />
              <Button
                type="button"
                variant="outline"
                disabled={total === 0 || rolling}
                onClick={() => void roll(rollQuery(view))}
              >
                Random
              </Button>
            </div>
          </div>
          {narrowed && (
            <p className="m-0 mb-1 text-sm text-muted-foreground" aria-live="polite">
              {total} in the Backlog
            </p>
          )}
          {total === 0 ? (
            <div className="my-8 flex flex-col items-center gap-3 text-center">
              <p className="m-0 font-display text-2xl tracking-wide">Nothing in the Backlog fits that.</p>
              <Button
                type="button"
                variant="outline"
                onClick={() => go(changeView(view, { chips: [], q: undefined }))}
              >
                Clear filters
              </Button>
            </div>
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
                  <TableHead>Recommended</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {entries.map((entry) => {
                  const { id, project, dateRecommended, priority } = entry;
                  const detail = rowDetail(entry, view.sort);
                  return (
                    <TableRow
                      key={id}
                      className="cursor-pointer"
                      onClick={() => void navigate(`/backlog/${project.id}`)}
                    >
                      <TableCell>
                        <CoverArt url={project.coverArtUrl} title={project.title} />
                      </TableCell>
                      <TableCell>{project.artist}</TableCell>
                      <TableCell>
                        <div className="flex items-center gap-2">
                          <Link to={`/backlog/${project.id}`} className="font-display text-xl tracking-wide no-underline">
                            {project.title}
                          </Link>
                          {priority && <PriorityChip />}
                        </div>
                        {/* What the sort is by, where the row doesn't already show it. */}
                        {detail !== undefined && <p className="m-0 text-sm text-muted-foreground">{detail}</p>}
                      </TableCell>
                      <TableCell>{project.type}</TableCell>
                      <TableCell className="tabular-nums">{releaseYear(project.firstReleaseDate)}</TableCell>
                      <TableCell className="tabular-nums">{dateRecommended !== null && shortDate(dateRecommended)}</TableCell>
                    </TableRow>
                  );
                })}
              </TableBody>
            </Table>
          )}
          {total > 0 && (
            <ListPager
              list={backlogList}
              view={view}
              size={size}
              total={total}
              settled={!isPlaceholderData}
              onChange={go}
            />
          )}
        </>
      )}
    </>
  );
}
