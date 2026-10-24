"use client";

import { useMemo, useState } from "react";

import DashShell from "@components/shell/DashShell";
import { Av, Chips, Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Pill, SearchBox, Stars, StatusPill, Tabs, type Tone } from "@components/ui/kit";
import { agoFa, dayDateFa, fa, fullDateFa, timeFa, toLatinDigits } from "@lib/fa";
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
const STATUS_TONE: Record<string, [string, Tone]> = {
  Pending: ["در انتظار", "warn"],
  Approved: ["تأییدشده", "ok"],
  Rejected: ["ردشده", "bad"],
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
      act === "approve" ? "نظر تأیید شد و در سایت نمایش داده می‌شود." : "نظر رد شد و در سایت نمایش داده نمی‌شود."
    );
    // Keep the buttons locked until the lists are fresh, so the moved card cannot be moderated twice.
    if (res.ok) await refreshAll();
    setBusy(null);
  }

  return (
    <DashShell title="نظرات">
      <PageHead
        title="نظرات"
        sub="نظرها فقط پس از تأیید در سایت نمایش داده می‌شوند. نام کامل نویسنده فقط اینجا دیده می‌شود؛ سایت نام کوتاه را نشان می‌دهد."
        actions={
          staff ? (
            <button type="button" className="btn sec" disabled={fetching} onClick={() => void refreshAll()}>
              <Icon name="rotate" size="s" />
              به‌روزرسانی
            </button>
          ) : null
        }
      />
      {!staff ? (
        <Empty icon="lock" title="این بخش برای پذیرش و مدیر است" text="این صفحه فقط برای مدیر و کارمندان مؤسسه است." />
      ) : (
        <>
          <Tabs<TabKey>
            items={[
              { value: "Pending", label: "در انتظار", count: pending.data?.length },
              { value: "Approved", label: "تأییدشده", count: approved.data?.length },
              { value: "Rejected", label: "ردشده", count: rejected.data?.length },
              { value: "all", label: "همه", count: allLoaded ? lists.Pending.length + lists.Approved.length + lists.Rejected.length : undefined },
            ]}
            value={tab}
            onChange={setTab}
            label="وضعیت نظر"
          />
          <div className="toolbar">
            <SearchBox value={q} onChange={setQ} placeholder="نویسنده، استاد یا متن نظر" className="search" />
            <Chips<Target>
              items={[
                { value: "all", label: "همه", count: inTab.length },
                { value: "Teacher", label: "دربارهٔ استاد", count: inTab.filter((r) => r.targetType === "Teacher").length },
                { value: "Institute", label: "دربارهٔ مؤسسه", count: inTab.filter((r) => r.targetType === "Institute").length },
              ]}
              value={target}
              onChange={setTarget}
              scroll
              label="موضوع نظر"
            />
          </div>
          {isLoading ? (
            <LoadingCards n={3} h={150} />
          ) : error ? (
            <ErrorNote text="دریافت نظرات ممکن نشد. دوباره تلاش کنید." onRetry={() => void refreshAll()} />
          ) : rows.length === 0 ? (
            inTab.length === 0 && tab === "Pending" ? (
              <Empty icon="checkC" title="صف بررسی خالی است" text="نظر تازه‌ای در انتظار تأیید نیست." />
            ) : (
              <Empty icon="chat" title={inTab.length ? "نظری با این فیلتر نیست" : "نظری در این وضعیت نیست"} />
            )
          ) : (
            <div className="col gap-m">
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
              {capped ? <p className="xs faint">فقط {fa(TAKE)} نظر آخر هر وضعیت نمایش داده می‌شود.</p> : null}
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
  const [note, setNote] = useState(r.moderationNote ?? "");
  const [open, setOpen] = useState(Boolean(r.moderationNote));
  const aboutTeacher = r.targetType === "Teacher";

  return (
    <article className="card col gap-m" aria-label={`نظر ${r.authorFullName}`}>
      <div className="row wrap-r gap-s">
        <Av name={r.authorFullName} size="s" />
        <b className="sm">{r.authorFullName}</b>
        <span className="xs mut">نام عمومی: {r.authorDisplayName}</span>
        <span className="ms-auto">
          <Stars value={r.rating} />
        </span>
      </div>
      <blockquote style={{ fontSize: 15, lineHeight: 1.95, whiteSpace: "pre-line", overflowWrap: "anywhere" }}>«{r.comment}»</blockquote>
      <div className="row wrap-r gap-s">
        <Pill tone="navy" icon={aboutTeacher ? "user" : "award"}>
          {aboutTeacher ? `دربارهٔ ${r.teacherName ?? "استاد"}` : "دربارهٔ مؤسسه"}
        </Pill>
        {showStatus ? <StatusPill map={STATUS_TONE} status={r.status} /> : null}
        <time className="xs faint" dateTime={r.createdAt} title={fullDateFa(r.createdAt)}>
          {dayDateFa(r.createdAt)} · {timeFa(r.createdAt)}
        </time>
        {r.moderatedAt && r.status !== "Pending" ? (
          <span className="xs faint">
            {r.status === "Approved" ? "تأیید" : "رد"} {agoFa(r.moderatedAt)}
          </span>
        ) : null}
      </div>
      {open ? (
        <Field label="یادداشت برای نویسنده" optional hint="نویسنده این یادداشت را کنار نظرش می‌بیند. با تأیید یا رد ذخیره می‌شود.">
          <input className="inp" value={note} onChange={(e) => setNote(e.target.value)} maxLength={500} placeholder="مثلاً لطفاً نام افراد دیگر را از متن حذف کنید" />
        </Field>
      ) : null}
      <div className="row wrap-r gap-s">
        <button type="button" className="btn ghost sm" aria-expanded={open} onClick={() => setOpen((v) => !v)}>
          <Icon name="note" size="s" />
          {open ? "بستن یادداشت" : note.trim() ? "ویرایش یادداشت" : "افزودن یادداشت"}
        </button>
        <span className="ms-auto row gap-s">
          {r.status !== "Rejected" ? (
            <button type="button" className="btn bad-o sm" disabled={disabled} onClick={() => void onModerate(r, "reject", note)}>
              {busyAct === "reject" ? "در حال ثبت…" : r.status === "Approved" ? "رد و پنهان‌کردن" : "رد"}
            </button>
          ) : null}
          {r.status !== "Approved" ? (
            <button type="button" className="btn pri sm" disabled={disabled} onClick={() => void onModerate(r, "approve", note)}>
              {busyAct === "approve" ? "در حال ثبت…" : r.status === "Rejected" ? "تأیید و نمایش" : "تأیید"}
            </button>
          ) : null}
        </span>
      </div>
    </article>
  );
}
