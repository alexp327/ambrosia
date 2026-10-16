import type { UseQueryResult } from "@tanstack/react-query";
import { useNavigate, useSearchParams } from "react-router";
import { rememberedSize } from "./rememberedSize";
import { apiQuery, pageSize, readView, writeView, type ListView, type Vocabulary } from "./view";

/**
 * A list page's view, read from the URL, and the page of rows it asks for:
 * the size resolved (see `pageSize`), the API asked through the list's own
 * query hook, and `showView` to move to another view. `pager` is everything
 * `ListPager` needs but the total, which only the loaded page knows.
 *
 * `showView` adds a history entry per change, so back steps through the
 * views; `replace` is for typing in the search, so back isn't a letter at a
 * time.
 */
export function useListing<K extends string, Row, Page>(
  list: Vocabulary<K, Row>,
  usePage: (query: string) => UseQueryResult<Page>,
) {
  const [searchParams] = useSearchParams();
  const navigate = useNavigate();
  const view = readView(list, searchParams);
  const size = pageSize(view, rememberedSize(list));
  const { data: page, error, isPlaceholderData } = usePage(apiQuery(list, { ...view, size }));

  const showView = (next: ListView<K>, replace = false) => navigate({ search: writeView(list, next) }, { replace });

  return {
    view,
    page,
    error,
    showView,
    pager: { list, view, size, settled: !isPlaceholderData, onChange: showView },
  };
}
