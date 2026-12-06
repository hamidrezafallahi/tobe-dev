"use client";

import Link from "next/link";
import { useRef, useState } from "react";

import DashShell from "@components/shell/DashShell";
import { Empty, ErrorNote, Icon, LoadingCards, PageHead } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";
import { useApi } from "@lib/useApi";
import { hasDirectorAccess } from "@lib/utils";
import type { SiteFeedbackList } from "@models/siteContent";
import { useAppSelector } from "@store/index";

const PAGE_SIZE = 20;

/** Inbox of the anonymous «پیشنهادات و انتقادات» box, newest first. Read only, and for the director only. */
export default function FeedbackAdminPage() {
  const { t, num, fmtDayDate } = useI18n();
  const role = useAppSelector((s) => s.auth.role);
  const allowed = hasDirectorAccess(role);
  const [page, setPage] = useState(1);
  const top = useRef<HTMLDivElement>(null);

  // `fresh`: a new message must show without waiting for the cache, even when coming back to a page already seen.
  const list = useApi<SiteFeedbackList>(allowed ? `SiteFeedback?page=${page}&pageSize=${PAGE_SIZE}` : null, { id: "site-feedback", fresh: true });

  const data = list.data;
  const rows = data?.records ?? [];
  const total = data?.totalCount ?? 0;
  const pages = Math.max(1, Math.ceil(total / PAGE_SIZE));
  // The API's page number wins: it returns the last page when the asked one no longer exists.
  const current = data?.pageNumber ?? page;
  const turning = list.isFetching && current !== page;

  function goTo(next: number) {
    setPage(next);
    top.current?.scrollIntoView({ block: "start" });
  }
  function refresh() {
    if (page === 1) void list.refetch();
    else goTo(1);
  }

  return (
    <DashShell title={t("feedbackAdmin.title")}>
      <PageHead
        title={t("feedbackAdmin.title")}
        sub={t("feedbackAdmin.sub")}
        actions={
          allowed ? (
            <>
              <Link className="btn ghost" href="/feedback" target="_blank">
                <Icon name="ext" size="s" />
                {t("feedbackAdmin.formOnSite")}
              </Link>
              <button type="button" className="btn sec" disabled={list.isFetching} onClick={refresh}>
                <Icon name="rotate" size="s" />
                {t("feedbackAdmin.latest")}
              </button>
            </>
          ) : null
        }
      />
      {!allowed ? (
        <Empty icon="lock" title={t("feedbackAdmin.onlyT")} text={t("feedbackAdmin.onlyS")} />
      ) : (
        <>
          <div ref={top} style={{ scrollMarginTop: 80 }} />
          {list.isLoading ? (
            <LoadingCards n={3} />
          ) : list.error ? (
            <ErrorNote text={list.error} onRetry={() => void list.refetch()} />
          ) : rows.length === 0 ? (
            <div className="card">
              <Empty icon="bulb" title={t("feedbackAdmin.emptyT")} text={t("feedbackAdmin.emptyS")} />
            </div>
          ) : (
            <div className="flex flex-col gap-2" aria-busy={turning} style={turning ? { opacity: 0.55 } : undefined}>
              {rows.map((r) => (
                <article key={r.id} className="card s flex flex-col gap-2">
                  <p className="sm" dir="auto" style={{ whiteSpace: "pre-line", overflowWrap: "anywhere" }}>
                    {r.message}
                  </p>
                  <span className="xs faint">{fmtDayDate(r.submittedOn)}</span>
                </article>
              ))}
            </div>
          )}

          {total > 0 && !list.error ? (
            <div className="flex items-center justify-between flex-wrap gap-2">
              <span className="xs mut">{t("feedbackAdmin.count", { count: total })}</span>
              {pages > 1 ? (
                <nav className="flex items-center flex-wrap gap-2" aria-label={t("feedbackAdmin.pages")}>
                  <button type="button" className="btn sec xs" disabled={current <= 1} onClick={() => goTo(1)}>
                    {t("feedbackAdmin.newest")}
                  </button>
                  <button type="button" className="btn sec xs" disabled={current <= 1} onClick={() => goTo(current - 1)}>
                    {t("feedbackAdmin.prev")}
                  </button>
                  <span className="xs mut" aria-current="page">
                    {t("feedbackAdmin.pageOf", { page: num(current), pages: num(pages) })}
                  </span>
                  <button type="button" className="btn sec xs" disabled={current >= pages} onClick={() => goTo(current + 1)}>
                    {t("feedbackAdmin.next")}
                  </button>
                  <button type="button" className="btn sec xs" disabled={current >= pages} onClick={() => goTo(pages)}>
                    {t("feedbackAdmin.oldest")}
                  </button>
                </nav>
              ) : null}
            </div>
          ) : null}
        </>
      )}
    </DashShell>
  );
}
