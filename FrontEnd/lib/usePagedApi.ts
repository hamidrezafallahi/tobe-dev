"use client";

import { useState } from "react";

import { useListIsMobile } from "@components/ui/ResponsiveList";
import { useApi } from "@lib/useApi";

type Page<T> = { records: T[]; totalCount: number; pageNumber: number; pageSize: number };

/** Read one API page and retain previous pages while scrolling on phones. */
export function usePagedApi<T, D = Page<T>>(
  url: string | null,
  options: {
    id?: string;
    fresh?: boolean;
    keyOf?: (row: T) => string | number;
    selectPage?: (data: D) => Page<T> | null | undefined;
  } = {},
) {
  const mobile = useListIsMobile();
  const [cursor, setCursor] = useState<{ url: string | null; mobile: boolean; page: number; previous: T[] }>({
    url, mobile, page: 1, previous: [],
  });
  const matches = cursor.url === url && cursor.mobile === mobile;
  if (!matches) setCursor({ url, mobile, page: 1, previous: [] });
  const requested = matches ? cursor.page : 1;
  const endpoint = url ? url + (url.includes("?") ? "&" : "?") + "page=" + requested : null;
  const query = useApi<D>(endpoint, { ...options, fresh: options.fresh ?? true });
  const data = query.currentData;
  const lastData = requested > 1 ? query.data : undefined;
  const selectPage = (value: D) => options.selectPage ? options.selectPage(value) : value as Page<T>;
  const paging = data ? selectPage(data) : undefined;
  const lastPage = lastData ? selectPage(lastData) : undefined;
  const previous = matches && mobile ? cursor.previous : [];
  const records = paging?.records ?? [];
  const keyOf = options.keyOf;
  const rows = keyOf && previous.length
    ? [...new Map([...previous, ...records].map(row => [keyOf(row), row])).values()]
    : [...previous, ...records];
  const page = paging?.pageNumber ?? requested;
  const meta = paging ?? lastPage;
  const pages = meta ? Math.max(1, Math.ceil(meta.totalCount / meta.pageSize)) : 1;

  function goTo(next: number) {
    if (next === 1) {
      setCursor({ url, mobile, page: 1, previous: [] });
    } else if (paging && !query.isFetching && next >= 1 && next <= pages) {
      setCursor({ url, mobile, page: next, previous: mobile ? rows : [] });
    }
  }

  function refresh() {
    if (requested === 1) return query.refetch();
    goTo(1);
  }

  return { ...query, data, lastData, rows, page, pages, goTo, refresh, pending: query.isFetching && !data && !previous.length };
}
