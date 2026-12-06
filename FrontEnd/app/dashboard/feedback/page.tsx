"use client";

import Link from "next/link";
import { ListNavigation } from "@components/ui/ResponsiveList";
import { usePagedApi } from "@lib/usePagedApi";

import DashShell from "@components/shell/DashShell";
import { Empty, ErrorNote, Icon, LoadingCards, PageHead } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";
import { hasDirectorAccess } from "@lib/utils";
import type { SiteFeedback, SiteFeedbackList } from "@models/siteContent";
import { useAppSelector } from "@store/index";

const PAGE_SIZE = 20;

/** Inbox of the anonymous «پیشنهادات و انتقادات» box, newest first. Read only, and for the director only. */
export default function FeedbackAdminPage() {
  const { t, fmtDayDate } = useI18n();
  const role = useAppSelector((s) => s.auth.role);
  const allowed = hasDirectorAccess(role);
  const list = usePagedApi<SiteFeedback, SiteFeedbackList>(allowed ? `SiteFeedback?pageSize=${PAGE_SIZE}` : null, { id: "site-feedback", fresh: true, keyOf: row => row.id });
  const { rows } = list;
  const total = list.data?.totalCount ?? 0;
  const turning = list.isFetching;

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
              <button type="button" className="btn sec" disabled={list.isFetching} onClick={list.refresh}>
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
          {list.pending ? (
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
              <ListNavigation page={list.page} pages={list.pages} onPage={list.goTo} busy={list.isFetching} />
            </div>
          ) : null}
        </>
      )}
    </DashShell>
  );
}
