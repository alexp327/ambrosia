import { useId } from "react";
import { DicesIcon, InboxIcon, SearchXIcon } from "lucide-react";
import { Link } from "react-router";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { PageTitle } from "../../chrome/PageTitle";
import { EmptyState } from "../../components/EmptyState";
import type { BacklogEntry } from "../../lib/api";
import { ListPager } from "../../listing/ListPager";
import { ListToolbar } from "../../listing/ListToolbar";
import { useListing } from "../../listing/useListing";
import { activeChips } from "../../listing/view";
import { ProjectSummary, rowClass, RowsSkeleton, rowTitleClass } from "../projects/ProjectRow";
import { typeAndYear } from "../reviews/format";
import { recommendation } from "./backlog";
import { PriorityFlag } from "./PriorityFlag";
import { useBacklog, useBacklogPickerValues } from "./queries";
import { rollQuery } from "./random";
import { useRoll } from "./useRoll";
import { backlogList, changeView, rowDetail } from "./view";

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
 */
export function Backlog() {
  const { view, page, error, showView, pager } = useListing(backlogList, useBacklog);
  const narrowed = activeChips(view).length > 0 || view.q !== undefined;
  const nothing = page?.total === 0 && !narrowed;
  // Not while the page is still the last view's, a search that matched nothing.
  const bare = nothing && pager.settled;

  // From everything the filters and search leave, not only the rows on
  // screen, and onto its page rather than the Review form: the reviewer
  // decides what to do with it once they see what it is.
  const { roll, isPending: rolling } = useRoll();

  return (
    <>
      <PageTitle>Backlog</PageTitle>
      {!bare && (
        <ListToolbar
          list={filterable}
          view={view}
          onChange={showView}
          searchLabel="Search the Backlog"
          placeholder="Search your backlog"
        >
          <Button
            type="button"
            variant="chip"
            size="chip"
            disabled={page === undefined || page.total === 0 || rolling}
            onClick={() => roll(rollQuery(view))}
          >
            <DicesIcon aria-hidden="true" />
            Random
          </Button>
        </ListToolbar>
      )}

      {error !== null ? (
        <Alert variant="destructive">
          <AlertTitle>Could not load the Backlog</AlertTitle>
          <AlertDescription>{error.message}</AlertDescription>
        </Alert>
      ) : page === undefined || (nothing && !bare) ? (
        <div role="status">
          <span className="sr-only">Loading…</span>
          <RowsSkeleton />
        </div>
      ) : bare ? (
        <EmptyState Icon={InboxIcon} title="Nothing in the Backlog">
          <p>Add what you mean to listen to next, and who told you to.</p>
          <Button asChild className="mt-3">
            <Link to="/search">Search for an album</Link>
          </Button>
        </EmptyState>
      ) : (
        <>
          {narrowed && (
            <p className="mb-2 text-sm text-muted-foreground" aria-live="polite">
              {page.total} in the Backlog
            </p>
          )}
          {page.total === 0 ? (
            <EmptyState Icon={SearchXIcon} title="Nothing in the Backlog fits that.">
              <Button
                type="button"
                variant="secondary"
                className="mt-3"
                onClick={() => showView(changeView(view, { chips: [], q: undefined }))}
              >
                Clear filters
              </Button>
            </EmptyState>
          ) : (
            <>
              <ul aria-label="Backlog">
                {page.items.map((entry) => (
                  <li key={entry.id}>
                    <BacklogRow entry={entry} detail={rowDetail(entry, view.sort)} />
                  </li>
                ))}
              </ul>
              <ListPager {...pager} total={page.total} />
            </>
          )}
        </>
      )}
    </>
  );
}

/**
 * One entry, and the link to its page: the whole row takes a tap. Named, like
 * a Review's row, from what a reader picks one by rather than all of its text.
 * `detail` is what the sort is by, where the row doesn't already show it.
 */
function BacklogRow({ entry, detail }: { entry: BacklogEntry; detail?: string }) {
  const id = useId();
  const { project, priority } = entry;
  const facts = typeAndYear(project);
  const [who, when] = recommendation(entry);

  return (
    <Link
      to={`/backlog/${project.id}`}
      className={rowClass}
      aria-labelledby={[`${id}-title`, `${id}-artist`, ...(priority ? [`${id}-priority`] : [])].join(" ")}
    >
      <ProjectSummary project={project} detail={detail}>
        <h2 id={`${id}-title`} className={rowTitleClass}>
          {project.title}
        </h2>
        {/* The artist gives way to a narrow screen before the type and year do. */}
        <p className="flex">
          <span id={`${id}-artist`} className="truncate">
            {project.artist}
          </span>
          {facts !== "" && <span className="shrink-0 whitespace-pre"> · {facts}</span>}
        </p>
        <p className="flex">
          <span className="truncate">{who}</span>
          <span className="shrink-0 whitespace-pre">{when}</span>
        </p>
      </ProjectSummary>
      {priority && <PriorityFlag id={`${id}-priority`} />}
    </Link>
  );
}
