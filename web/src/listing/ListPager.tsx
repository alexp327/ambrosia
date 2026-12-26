import { useEffect, type MouseEvent } from "react";
import {
  Pagination,
  PaginationContent,
  PaginationEllipsis,
  PaginationItem,
  PaginationLink,
  PaginationNext,
  PaginationPrevious,
} from "@/components/ui/pagination";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { cn } from "@/lib/utils";
import { lastPage, pageLinks, pageSizes, rangeLabel, type PageSize } from "./paging";
import { rememberSize } from "./rememberedSize";
import { changeView, writeView, type ListView, type Vocabulary } from "./view";

/**
 * Below a list (ADR-0015): which rows are on screen ("101–200 of 342"),
 * the page size, and numbered pages with Previous and Next. The pages hide when
 * everything fits on one; the size stays, so it can still be changed.
 *
 * `size` is the one the list resolved, and `total` the latest response's.
 * `settled` is false while that response is still the previous query's: a
 * page past its end is only replaced with the last page once the total is the
 * current one.
 */
export function ListPager<K extends string, Row>({
  list,
  view,
  size,
  total,
  settled,
  onChange,
}: {
  list: Vocabulary<K, Row>;
  view: ListView<K>;
  size: PageSize;
  total: number;
  settled: boolean;
  onChange: (view: ListView<K>, replace?: boolean) => void;
}) {
  const page = view.page ?? 1;
  const last = lastPage(total, size);
  const pastTheEnd = settled && total > 0 && page > last;

  // A bookmark to a page that no longer exists shows the last one, in its
  // place rather than as a step back can return to.
  useEffect(() => {
    if (pastTheEnd) onChange({ ...view, page: last }, true);
  }, [pastTheEnd, last, view, onChange]);

  const toPage = (to: number) => ({
    href: `?${writeView(list, { ...view, page: to })}`,
    onClick: (event: MouseEvent) => {
      event.preventDefault();
      onChange({ ...view, page: to });
    },
  });

  return (
    <div className="mt-8 flex flex-col items-center gap-3 md:flex-row md:justify-between">
      <div className="flex shrink-0 items-center gap-3 text-sm text-muted-foreground tabular-nums">
        <span>{rangeLabel(Math.min(page, last), size, total)}</span>
        <Select
          value={String(size)}
          onValueChange={(value) => {
            const picked = pageSizes.find((offered) => String(offered) === value)!;
            rememberSize(list, picked);
            onChange(changeView(view, { size: picked }));
          }}
        >
          <SelectTrigger aria-label="Rows per page">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            {pageSizes.map((offered) => (
              <SelectItem key={offered} value={String(offered)}>
                {offered} per page
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </div>
      {total > size && (
        <Pagination className="md:mx-0 md:w-auto">
          <PaginationContent className="flex-wrap justify-center">
            <PaginationItem>
              <PaginationPrevious
                {...toPage(page - 1)}
                aria-disabled={page <= 1}
                className={cn(page <= 1 && "pointer-events-none opacity-50")}
              />
            </PaginationItem>
            {pageLinks(page, last).map((link, i) => (
              <PaginationItem key={link === "…" ? `gap-${i}` : link}>
                {link === "…" ? (
                  <PaginationEllipsis />
                ) : (
                  <PaginationLink {...toPage(link)} isActive={link === page} aria-label={`Page ${link}`}>
                    {link}
                  </PaginationLink>
                )}
              </PaginationItem>
            ))}
            <PaginationItem>
              <PaginationNext
                {...toPage(page + 1)}
                aria-disabled={page >= last}
                className={cn(page >= last && "pointer-events-none opacity-50")}
              />
            </PaginationItem>
          </PaginationContent>
        </Pagination>
      )}
    </div>
  );
}
