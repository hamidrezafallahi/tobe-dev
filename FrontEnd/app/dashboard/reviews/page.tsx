"use client";

import { useMemo, useState } from "react";
import Link from "next/link";

import DashShell from "@components/shell/DashShell";
import { Av, Chips, Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Pill, SearchBox, Stars, StatusPill, Tabs, type Tone } from "@components/ui/kit";
import { toLatinDigits } from "@lib/fa";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import type { ReviewAdmin, ReviewStatus } from "@models/index";
import { useAppSelector } from "@store/index";

type TabKey = ReviewStatus | "all";
type Target = "all" | "Teacher" | "Institute";
type Act = "approve" | "reject";

/** Backend clamps `take` to 500; each status list is fetched separately so the tabs can show counts. */
const TAKE = 500;
const STATUSES: ReviewStatus[] = ["Pending", "Approved", "Rejected"];
const STATUS_TONE: Record<string, [MessageKey, Tone]> = {
  Pending: ["reviewsAdmin.status.Pending", "warn"],
  Approved: ["reviewsAdmin.status.Approved", "ok"],
  Rejected: ["reviewsAdmin.status.Rejected", "bad"],
};
const ORDER: Record<ReviewStatus, number> = { Pending: 0, Approved: 1, Rejected: 2 };

/** Search key: Latin digits, Persian ی/ک, ZWNJ as space, lower case. */
const norm = (s: string | null | undefined) =>
  toLatinDigits(s ?? "")
    .replace(/ي/g, "ی")
    .replace(/ك/g, "ک")
    .replace(/‌/g, " ")
    .toLowerCase();

/** Moderation queue: reviews of the institute and of teachers go public only after approval. */
export default function ReviewsPage() {
  const { t } = useI18n();
  const role = useAppSelector((s) => s.auth.role);
  const staff = hasStaffAccess(role);
  const pending = useApi<ReviewAdmin[]>(staff ? `Reviews/admin?status=Pending&take=${TAKE}` : null, { id: "reviews-admin-Pending" });
  const approved = useApi<ReviewAdmin[]>(staff ? `Reviews/admin?status=Approved&take=${TAKE}` : null, { id: "reviews-admin-Approved" });
  const rejected = useApi<ReviewAdmin[]>(staff ? `Reviews/admin?status=Rejected&take=${TAKE}` : null, { id: "reviews-admin-Rejected" });
  // Same query (url + id) as the sidebar badge in DashShell, so refetching it keeps the badge in sync.
  const badge = useApi<ReviewAdmin[]>(staff ? "Reviews/admin?status=Pending&take=50" : null, { id: "shell-reviews" });
  const { run } = useAction();
  const [tab, setTab] = useState<TabKey>("Pending");
  const [target, setTarget] = useState<Target>("all");
  const [q, setQ] = useState("");
  const [busy, setBusy] = useState<{ id: number; act: Act } | null>(null);

  const lists = useMemo<Record<ReviewStatus, ReviewAdmin[]>>(
    () => ({ Pending: pending.data ?? [], Approved: approved.data ?? [], Rejected: rejected.data ?? [] }),
    [pending.data, approved.data, rejected.data]
  );
  const sources = tab === "all" ? [pending, approved, rejected] : [{ Pending: pending, Approved: approved, Rejected: rejected }[tab]];
  const isLoading = sources.some((s) => s.isLoading);
  const error = sources.find((s) => s.error)?.error ?? null;
  const fetching = pending.isFetching || approved.isFetching || rejected.isFetching;

  const inTab = useMemo(
    () =>
      tab === "all"
        ? [...lists.Pending, ...lists.Approved, ...lists.Rejected].sort((a, b) => ORDER[a.status] - ORDER[b.status] || b.createdAt.localeCompare(a.createdAt))
        : lists[tab],
    [lists, tab]
  );
  const term = norm(q.trim());
  const rows = inTab
    .filter((r) => target === "all" || r.targetType === target)
    .filter(
      (r) =>
        !term ||
        norm(r.authorFullName).includes(term) ||
        norm(r.authorDisplayName).includes(term) ||
        norm(r.teacherName).includes(term) ||
        norm(r.comment).includes(term)
    );
  const capped = STATUSES.some((s) => (tab === "all" || tab === s) && lists[s].length >= TAKE);
  // Counts stay hidden until each list has loaded, so a tab never shows a misleading ۰.
  const allLoaded = pending.data !== undefined && approved.data !== undefined && rejected.data !== undefined;

  function refreshAll() {
    return Promise.allSettled([pending.refetch(), approved.refetch(), rejected.refetch(), badge.refetch()]);
  }

  async function moderate(r: ReviewAdmin, act: Act, note: string) {
    if (busy) return;
    setBusy({ id: r.id, act });
    const res = await run(
      `Reviews/${r.id}/${act}`,
      "POST",
      { note: note.trim() || null },
      act === "approve" ? t("reviewsAdmin.approved") : t("reviewsAdmin.rejected")
    );
    // Keep the buttons locked until the lists are fresh, so the moved card cannot be moderated twice.
    if (res.ok) await refreshAll();
    setBusy(null);
  }

  return (
    <DashShell title={t("reviewsAdmin.title")}>
      <PageHead
        title={t("reviewsAdmin.title")}
        sub={t("reviewsAdmin.sub")}
        actions={
          staff ? (
            <div className="flex flex-wrap gap-2">
              <Link className="btn sec" href="/dashboard/reviews/session-feedback">{t("surveys.sessionFeedback")}</Link>
              <button type="button" className="btn sec" disabled={fetching} onClick={() => void refreshAll()}>
                <Icon name="rotate" size="s" />
                {t("reviewsAdmin.refresh")}
              </button>
            </div>
          ) : null
        }
      />
      {!staff ? (
        <Empty icon="lock" title={t("reviewsAdmin.staffOnlyT")} text={t("reviewsAdmin.staffOnlyS")} />
      ) : (
        <>
          <Tabs<TabKey>
            items={[
              { value: "Pending", label: t("reviewsAdmin.status.Pending"), count: pending.data?.length },
              { value: "Approved", label: t("reviewsAdmin.status.Approved"), count: approved.data?.length },
              { value: "Rejected", label: t("reviewsAdmin.status.Rejected"), count: rejected.data?.length },
              { value: "all", label: t("reviewsAdmin.all"), count: allLoaded ? lists.Pending.length + lists.Approved.length + lists.Rejected.length : undefined },
            ]}
            value={tab}
            onChange={setTab}
            label={t("reviewsAdmin.statusLabel")}
          />
          <div className="toolbar">
            <SearchBox value={q} onChange={setQ} placeholder={t("reviewsAdmin.search")} className="search" />
            <Chips<Target>
              items={[
                { value: "all", label: t("reviewsAdmin.all"), count: inTab.length },
                { value: "Teacher", label: t("reviewsAdmin.aboutTeacher"), count: inTab.filter((r) => r.targetType === "Teacher").length },
                { value: "Institute", label: t("reviewsAdmin.aboutInstitute"), count: inTab.filter((r) => r.targetType === "Institute").length },
              ]}
              value={target}
              onChange={setTarget}
              scroll
              label={t("reviewsAdmin.targetLabel")}
            />
          </div>
          {isLoading ? (
            <LoadingCards n={3} h={150} />
          ) : error ? (
            <ErrorNote text={error} onRetry={() => void refreshAll()} />
          ) : rows.length === 0 ? (
            inTab.length === 0 && tab === "Pending" ? (
              <Empty icon="checkC" title={t("reviewsAdmin.queueEmptyT")} text={t("reviewsAdmin.queueEmptyS")} />
            ) : (
              <Empty icon="chat" title={inTab.length ? t("reviewsAdmin.noneFilter") : t("reviewsAdmin.noneStatus")} />
            )
          ) : (
            <div className="flex flex-col gap-4">
              {rows.map((r) => (
                <ReviewCard
                  key={r.id}
                  review={r}
                  showStatus={tab === "all"}
                  busyAct={busy?.id === r.id ? busy.act : null}
                  disabled={busy !== null}
                  onModerate={moderate}
                />
              ))}
              {capped ? <p className="xs faint">{t("reviewsAdmin.capped", { count: TAKE })}</p> : null}
            </div>
          )}
        </>
      )}
    </DashShell>
  );
}

function ReviewCard({
  review: r,
  showStatus,
  busyAct,
  disabled,
  onModerate,
}: {
  review: ReviewAdmin;
  showStatus: boolean;
  busyAct: Act | null;
  disabled: boolean;
  onModerate: (r: ReviewAdmin, act: Act, note: string) => Promise<void>;
}) {
  const { t, fmtFullDate, fmtDayDate, fmtTime, ago } = useI18n();
  const [note, setNote] = useState(r.moderationNote ?? "");
  const [open, setOpen] = useState(Boolean(r.moderationNote));
  const aboutTeacher = r.targetType === "Teacher";

  return (
    <article className="card flex flex-col gap-4" aria-label={t("reviewsAdmin.cardLabel", { name: r.authorFullName })}>
      <div className="flex items-center flex-wrap gap-2">
        <Av name={r.authorFullName} size="s" />
        <b className="sm">{r.authorFullName}</b>
        <span className="xs mut">{t("reviewsAdmin.publicName", { name: r.authorDisplayName })}</span>
        <span className="ms-auto">
          <Stars value={r.rating} />
        </span>
      </div>
      <blockquote style={{ fontSize: 15, lineHeight: 1.95, whiteSpace: "pre-line", overflowWrap: "anywhere" }}>«{r.comment}»</blockquote>
      <div className="flex items-center flex-wrap gap-2">
        <Pill tone="navy" icon={aboutTeacher ? "user" : "award"}>
          {aboutTeacher ? (r.teacherName ? t("reviewsAdmin.aboutName", { name: r.teacherName }) : t("reviewsAdmin.aboutTeacher")) : t("reviewsAdmin.aboutInstitute")}
        </Pill>
        {showStatus ? <StatusPill map={STATUS_TONE} status={r.status} /> : null}
        <time className="xs faint" dateTime={r.createdAt} title={fmtFullDate(r.createdAt)}>
          {fmtDayDate(r.createdAt)} · {fmtTime(r.createdAt)}
        </time>
        {r.moderatedAt && r.status !== "Pending" ? (
          <span className="xs faint">
            {t(r.status === "Approved" ? "reviewsAdmin.approvedAgo" : "reviewsAdmin.rejectedAgo", { ago: ago(r.moderatedAt) })}
          </span>
        ) : null}
      </div>
      {open ? (
        <Field label={t("reviewsAdmin.noteLabel")} optional hint={t("reviewsAdmin.noteHint")}>
          <input className="inp" value={note} onChange={(e) => setNote(e.target.value)} maxLength={500} placeholder={t("reviewsAdmin.notePh")} />
        </Field>
      ) : null}
      <div className="flex items-center flex-wrap gap-2">
        <button type="button" className="btn ghost sm" aria-expanded={open} onClick={() => setOpen((v) => !v)}>
          <Icon name="note" size="s" />
          {open ? t("reviewsAdmin.closeNote") : note.trim() ? t("reviewsAdmin.editNote") : t("reviewsAdmin.addNote")}
        </button>
        <span className="ms-auto flex items-center gap-2">
          {r.status !== "Rejected" ? (
            <button type="button" className="btn bad-o sm" disabled={disabled} onClick={() => void onModerate(r, "reject", note)}>
              {busyAct === "reject" ? t("reviewsAdmin.saving") : r.status === "Approved" ? t("reviewsAdmin.rejectHide") : t("reviewsAdmin.reject")}
            </button>
          ) : null}
          {r.status !== "Approved" ? (
            <button type="button" className="btn pri sm" disabled={disabled} onClick={() => void onModerate(r, "approve", note)}>
              {busyAct === "approve" ? t("reviewsAdmin.saving") : r.status === "Rejected" ? t("reviewsAdmin.approveShow") : t("reviewsAdmin.approve")}
            </button>
          ) : null}
        </span>
      </div>
    </article>
  );
}
