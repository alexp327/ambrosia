import { useId, useRef, type MouseEvent, type ReactNode } from "react";
import { ChartNoAxesColumnIcon } from "lucide-react";
import { Link, useNavigate, useSearchParams } from "react-router";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { Skeleton } from "@/components/ui/skeleton";
import { ToggleGroup, ToggleGroupItem } from "@/components/ui/toggle-group";
import { cn } from "@/lib/utils";
import { PageTitle } from "../../chrome/PageTitle";
import { EmptyState } from "../../components/EmptyState";
import type { Stats as StatsAnswer } from "../../lib/api";
import type { Chip } from "../reviews/view";
import { Columns } from "./Columns";
import { useStats } from "./queries";
import { Ranking } from "./Ranking";
import { TopRated } from "./TopRated";
import {
  decadeChip,
  decadeNote,
  monthChip,
  nameChip,
  oneDecimal,
  periodLabel,
  rankingNote,
  ratingChip,
  readStatsView,
  reviewCount,
  reviewsBehind,
  writeStatsView,
  type Order,
  type StatsView,
} from "./view";

/**
 * What the reviewer's ratings say about their taste, for all time or one year.
 * The API does the sums (ADR-0015); almost every number is a link to the
 * Reviews behind it.
 */
export function Stats() {
  const [searchParams] = useSearchParams();
  const navigate = useNavigate();
  const view = readStatsView(searchParams);
  const { data: stats, error } = useStats(view.year);
  const picker = useRef<HTMLButtonElement>(null);

  const showView = (next: StatsView, replace = false) => navigate({ search: writeStatsView(next) }, { replace });

  return (
    <>
      <PageTitle>Stats</PageTitle>
      {error !== null ? (
        <Alert variant="destructive">
          <AlertTitle>Could not load your stats</AlertTitle>
          <AlertDescription>{error.message}</AlertDescription>
        </Alert>
      ) : stats === undefined ? (
        <StatsSkeleton />
      ) : stats.years.length === 0 ? (
        <EmptyState Icon={ChartNoAxesColumnIcon} title="No stats yet">
          <p>Write your first review and your ratings start to add up here.</p>
          <Button asChild className="mt-3">
            <Link to="/search">Search for an album</Link>
          </Button>
        </EmptyState>
      ) : (
        <>
          <div className="mb-8 flex flex-wrap items-center gap-x-7 gap-y-3.5">
            <PeriodPicker
              ref={picker}
              years={stats.years}
              year={view.year}
              onChange={(year) => showView({ ...view, year })}
            />
            {stats.averageRating !== null && (
              <p className="text-[0.9375rem] text-muted-foreground tabular-nums" aria-live="polite">
                <Figure>{stats.reviews}</Figure> {stats.reviews === 1 ? "review" : "reviews"} ·{" "}
                <Figure>{oneDecimal(stats.averageRating)}</Figure> average ·{" "}
                <Figure>{stats.ownedPhysically}</Figure> owned
              </p>
            )}
          </div>
          {stats.reviews === 0 ? (
            // Reached by an old address, or by deleting a year's last Review.
            <EmptyState Icon={ChartNoAxesColumnIcon} title={`No reviews in ${stats.year}`}>
              <Button
                type="button"
                variant="secondary"
                className="mt-3"
                onClick={() => showView({ ...view, year: null })}
              >
                Show all time
              </Button>
            </EmptyState>
          ) : (
            <Answer
              stats={stats}
              order={view.order}
              // In place of the last one: the order isn't somewhere to go back to.
              onOrder={(order) => showView({ ...view, order }, true)}
              // A year's column goes when the page turns to that year, and the
              // keyboard's place would go with it. A click from a key has no
              // detail; a tap stays where it is.
              onYear={(event) => event.detail === 0 && picker.current?.focus()}
            />
          )}
        </>
      )}
    </>
  );
}

function Figure({ children }: { children: ReactNode }) {
  return <span className="font-semibold text-foreground">{children}</span>;
}

/** The value the picker gives all time, which a select can't leave blank. */
const allTime = "all";

function PeriodPicker({
  ref,
  years,
  year,
  onChange,
}: {
  ref: React.Ref<HTMLButtonElement>;
  years: number[];
  year: number | null;
  onChange: (year: number | null) => void;
}) {
  // A year with no Reviews isn't offered, but the one showing always is.
  const offered = year === null || years.includes(year) ? years : [...years, year].sort((a, b) => b - a);

  return (
    <Select
      value={year === null ? allTime : String(year)}
      onValueChange={(value) => onChange(value === allTime ? null : Number(value))}
    >
      <SelectTrigger ref={ref} aria-label="Period" className="min-w-26">
        <SelectValue />
      </SelectTrigger>
      <SelectContent position="popper" align="start">
        <SelectItem value={allTime}>All time</SelectItem>
        {offered.map((one) => (
          <SelectItem key={one} value={String(one)}>
            {one}
          </SelectItem>
        ))}
      </SelectContent>
    </Select>
  );
}

const gridClass = "grid gap-11 lg:grid-cols-2 lg:gap-x-14 lg:gap-y-12";

/**
 * Everything under the totals. The year is the answer's own, not the one
 * picked, so while the next answer loads every title and link still belongs to
 * the numbers beside it.
 */
function Answer({
  stats,
  order,
  onOrder,
  onYear,
}: {
  stats: StatsAnswer;
  order: Order;
  onOrder: (order: Order) => void;
  onYear: (event: MouseEvent) => void;
}) {
  const { year } = stats;
  const behind = (chip: Chip) => ({ pathname: "/", search: reviewsBehind(chip, year) });
  const ranked = order === "average" ? "highestAverage" : "mostReviewed";
  const standingsOf = (field: "artist" | "recommender", ranking: StatsAnswer["artists"]) =>
    ranking[ranked].standings.map((standing) => ({ ...standing, to: behind(nameChip(field, standing.name)) }));

  return (
    <div className={gridClass}>
      <Section title="Ratings">
        {(id) => (
          <Columns
            labelledBy={id}
            columns={stats.ratings.map(({ rating, reviews }) => ({
              key: rating,
              label: String(rating),
              name: `Rated ${rating}: ${reviewCount(reviews)}`,
              count: reviews,
              best: rating >= 9,
              to: behind(ratingChip(rating)),
            }))}
          />
        )}
      </Section>

      <Section title={year === null ? "Reviews by year" : "Reviews by month"}>
        {(id) => (
          <Columns
            // A new chart, so it opens at its end rather than where the last was.
            key={year}
            labelledBy={id}
            onFollow={year === null ? onYear : undefined}
            columns={stats.periods.map((period) => {
              const { label, name } = periodLabel(period);
              return period.month === null
                ? {
                    key: period.year,
                    label,
                    name: period.reviews === 0 ? name : `${name}. Show ${period.year}`,
                    count: period.reviews,
                    to: { search: writeStatsView({ year: period.year, order }) },
                  }
                : {
                    key: period.month,
                    label,
                    name,
                    count: period.reviews,
                    // The month is within the year already.
                    to: { pathname: "/", search: reviewsBehind(monthChip(period.year, period.month), null) },
                  };
            })}
          />
        )}
      </Section>

      <Section title={year === null ? "Top rated" : `Best of ${year}`} className="lg:col-span-2">
        {(id) => <TopRated labelledBy={id} reviews={stats.topRated} />}
      </Section>

      <div className="flex flex-wrap items-center justify-between gap-2.5 lg:col-span-2 lg:-mb-5">
        <h2 className={headingClass}>Rankings</h2>
        <ToggleGroup
          type="single"
          variant="segmented"
          aria-label="Order rankings by"
          value={order}
          // Tapping the chosen one again would clear it; they are always in some order.
          onValueChange={(value) => value !== "" && onOrder(value as Order)}
        >
          <ToggleGroupItem value={"reviews" satisfies Order}>Most reviewed</ToggleGroupItem>
          <ToggleGroupItem value={"average" satisfies Order}>Highest average</ToggleGroupItem>
        </ToggleGroup>
      </div>

      <Ranking
        // Each year's rankings start closed.
        key={`artists-${year}`}
        title="Artists"
        standings={standingsOf("artist", stats.artists)}
        note={rankingNote("artist", stats.artists[ranked], 0, year)}
      />
      <Ranking
        key={`recommenders-${year}`}
        title="Recommenders"
        standings={standingsOf("recommender", stats.recommenders)}
        note={rankingNote("recommender", stats.recommenders[ranked], stats.withoutRecommender, year)}
      />
      <Ranking
        title="Release decade"
        whole
        standings={stats.decades.map(({ decade, ...standing }) => ({
          ...standing,
          name: `${decade}s`,
          to: behind(decadeChip(decade)),
        }))}
        note={decadeNote(stats.decades.length, stats.withoutReleaseDate, year)}
      />
    </div>
  );
}

const headingClass = "text-lg leading-[1.3] font-semibold tracking-tight";

function Section({
  title,
  className,
  children,
}: {
  title: string;
  className?: string;
  children: (headingId: string) => ReactNode;
}) {
  const id = useId();

  return (
    <section aria-labelledby={id} className={cn("min-w-0", className)}>
      <h2 id={id} className={cn("mb-3 flex min-h-7 items-center", headingClass)}>
        {title}
      </h2>
      {children(id)}
    </section>
  );
}

function StatsSkeleton() {
  return (
    <div role="status">
      <span className="sr-only">Loading…</span>
      <div aria-hidden="true">
        <div className="mb-8 flex flex-wrap items-center gap-x-7 gap-y-3.5">
          <Skeleton className="h-11 w-26 rounded-chip" />
          {/* As wide as the totals, so it wraps under the picker where they do. */}
          <Skeleton className="my-0.75 h-4 w-62" />
        </div>
        <div className={gridClass}>
          {[0, 1].map((chart) => (
            <div key={chart}>
              <Skeleton className="mt-1 mb-4 h-5 w-28" />
              <Skeleton className="h-49" />
            </div>
          ))}
          <div className="lg:col-span-2">
            <Skeleton className="mt-1 mb-4 h-5 w-24" />
            <div className="grid grid-cols-3 gap-x-3 gap-y-4 md:grid-cols-6 md:gap-4">
              {[0, 1, 2, 3, 4, 5].map((cover) => (
                <Skeleton key={cover} className="aspect-square rounded-xl" />
              ))}
            </div>
          </div>
        </div>
      </div>
    </div>
  );
}
