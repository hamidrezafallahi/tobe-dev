"use client";

import Link from "next/link";
import { ListNavigation } from "@components/ui/ResponsiveList";
import { usePagedApi } from "@lib/usePagedApi";
import DashShell from "@components/shell/DashShell";
import { Empty, ErrorNote, LoadingCards, PageHead, Pill, Stars } from "@components/ui/kit";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
import { hasStaffAccess } from "@lib/utils";
import type { SessionFeedbackItem, SurveyPage } from "@models/surveys";
import { useAppSelector } from "@store/index";

const knownTags = new Set(["av-good", "groups-useful", "clear", "too-fast", "connection"]);

export default function SessionFeedbackPage() {
  const { t, fmtDayDate } = useI18n();
  const role = useAppSelector(s => s.auth.role);
  const allowed = hasStaffAccess(role);
  const list = usePagedApi<SessionFeedbackItem, SurveyPage<SessionFeedbackItem>>(allowed ? "SessionFeedback" : null, { fresh: true, keyOf: row => row.id });
  return (
    <DashShell title={t("surveys.sessionFeedback")}>
      <PageHead title={t("surveys.sessionFeedback")} actions={<Link className="btn sec" href="/dashboard/reviews">{t("surveys.publicReviews")}</Link>} />
      {!allowed ? <Empty icon="lock" title={t("reviewsAdmin.staffOnlyT")} /> : list.error ? (
        <ErrorNote text={list.error} onRetry={() => void list.refetch()} />
      ) : list.pending ? <LoadingCards n={3} /> : list.rows.length === 0 ? (
        <Empty icon="chat" title={t("surveys.feedbackEmpty")} />
      ) : (
        <div className="grid gap-3">
          {list.rows.map(row => (
            <article key={row.id} className="grid gap-3 rounded-xl border border-(--line) bg-(--card) p-4">
              <div className="flex flex-wrap items-start justify-between gap-2">
                <div>
                  <h2 className="text-base font-semibold">{row.classTitle}</h2>
                  <p className="text-sm text-(--muted)">{row.teacherName} · {t("surveys.feedbackSession", { id: row.sessionId })} · {fmtDayDate(row.sessionStartedAt)}</p>
                </div>
                <span aria-label={t("surveys.ratingValue", { rating: row.rating })}><Stars value={row.rating} /></span>
              </div>
              <div className="flex flex-wrap gap-2">
                {row.tags.map(tag => <Pill key={tag} tone="teal">{knownTags.has(tag) ? t(`surveys.feedbackTags.${tag}` as MessageKey) : tag}</Pill>)}
              </div>
              {row.comment ? <p dir="auto" className="whitespace-pre-wrap wrap-anywhere">{row.comment}</p> : null}
            </article>
          ))}
          <ListNavigation page={list.page} pages={list.pages} onPage={list.goTo} busy={list.isFetching} />
        </div>
      )}
    </DashShell>
  );
}
