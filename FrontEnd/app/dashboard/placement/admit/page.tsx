"use client";

import Link from "next/link";
import { useEffect, useMemo, useState } from "react";

import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Av, ENROLL_TONE, Empty, ErrorNote, Icon, LoadingCards, Lvl, Money, PageHead, Pill, SearchBox, Skeleton, cx } from "@components/ui/kit";
import { agoFa, dayDateFa, fa, relDayFa, timeFa, toLatinDigits } from "@lib/fa";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import type { PlacementAdmission, PlacementClassSuggestion } from "@models/index";
import { useAppSelector } from "@store/index";

type Student = { id: number | string; fullName: string; email: string; phone?: string | null; isActive?: boolean };
type RecentAttempt = {
  attemptId: number;
  studentUserId: number;
  studentName: string;
  studentEmail: string;
  studentPhone?: string | null;
  recommendedLevel?: string | null;
  rawScore?: number | null;
  totalQuestions?: number | null;
  completedAt: string;
};
type ClassLite = { id: number | string; title: string; teacherName?: string | null; nextSessionAtUtc?: string | null };
type ResolvedFee = { classId: number; exists: boolean; amount?: number | null; currency?: string | null };
type Enrolled = { id: number; classId: number; status: string };
type Done = { classId: number; title: string; status?: string };

/** Why a matching class cannot take this student (shown in the row, not only on hover). */
function blockReason(c: PlacementClassSuggestion): string | null {
  if (c.alreadyEnrolled) return "این زبان‌آموز قبلاً در این کلاس ثبت‌نام شده است.";
  if (c.termClosed) return "ترم این کلاس بسته شده؛ ثبت‌نام ممکن نیست.";
  if (c.seatsRemaining <= 0) return "ظرفیت کلاس تکمیل است.";
  return null;
}

/** Fee resolved from the class/course fee plan for this term. */
function FeeCell({ classId }: { classId: number }) {
  const { data, isLoading } = useApi<ResolvedFee>(`FeePlans/resolve?classId=${classId}`, { id: `fee-resolve-${classId}` });
  if (isLoading) return <Skeleton h={14} w={72} />;
  if (!data?.exists || data.amount === null || data.amount === undefined) return <span className="xs mut">تعیین نشده</span>;
  return <Money amount={data.amount} currency={data.currency} />;
}

/** Placement result → enrollment in a same-level class with free seats, in one screen. */
export default function PlacementAdmitPage() {
  const role = useAppSelector((s) => s.auth.role);
  const staff = hasStaffAccess(role);
  const [studentId, setStudentId] = useState("");
  const [q, setQ] = useState("");
  const [busyId, setBusyId] = useState<number | null>(null);
  const [done, setDone] = useState<Done | null>(null);

  const students = useApi<Student[]>(staff ? "Users?role=Student" : null, { id: "students" });
  const recent = useApi<RecentAttempt[]>(staff ? "Placement/attempts/recent?take=10" : null, { id: "placement-recent" });
  const admission = useApi<PlacementAdmission>(staff && studentId ? `Placement/suggestions?studentUserId=${encodeURIComponent(studentId)}` : null, {
    id: `placement-admit-${studentId}`,
  });
  const level = admission.data?.latestAttempt?.recommendedLevel ?? null;
  const classes = useApi<ClassLite[]>(staff && level ? "Classes" : null, { id: "classes-all" });
  const { run } = useAction();

  useEffect(() => {
    const fromUrl = new URLSearchParams(window.location.search).get("studentUserId");
    if (fromUrl && /^\d+$/.test(fromUrl)) setStudentId(fromUrl);
  }, []);

  /** Latest attempt per student (the endpoint returns attempts, newest first). */
  const recentList = useMemo(() => {
    const seen = new Set<number>();
    const out: RecentAttempt[] = [];
    for (const a of recent.data ?? []) {
      if (seen.has(a.studentUserId)) continue;
      seen.add(a.studentUserId);
      out.push(a);
    }
    return out;
  }, [recent.data]);
  const term = toLatinDigits(q.trim()).toLowerCase();
  const matches = term
    ? (students.data ?? [])
        .filter((s) => s.fullName.toLowerCase().includes(term) || s.email.toLowerCase().includes(term) || (s.phone ?? "").includes(term))
        .slice(0, 8)
    : [];
  const classOf = useMemo(() => new Map((classes.data ?? []).map((c) => [Number(c.id), c])), [classes.data]);

  const info = admission.data;
  const attempt = info?.latestAttempt ?? null;
  const picked = (students.data ?? []).find((s) => String(s.id) === studentId);
  const pickedRecent = recentList.find((a) => String(a.studentUserId) === studentId);
  const phone = picked?.phone || pickedRecent?.studentPhone || null;
  const suggestions = info?.suggestedClasses ?? [];
  const rows = suggestions
    .filter((c) => c.seatsRemaining > 0 || c.alreadyEnrolled)
    .sort((a, b) => Number(Boolean(blockReason(a))) - Number(Boolean(blockReason(b))));
  const full = suggestions.filter((c) => c.seatsRemaining <= 0 && !c.alreadyEnrolled);

  function pick(id: number | string) {
    setStudentId(String(id));
    setQ("");
    setDone(null);
  }

  async function enroll(c: PlacementClassSuggestion) {
    if (!studentId) return;
    setDone(null);
    setBusyId(c.classId);
    const r = await run<Enrolled>(`Classes/${c.classId}/enroll`, "POST", { studentUserId: Number(studentId) });
    setBusyId(null);
    if (r.ok) {
      setDone({ classId: c.classId, title: c.title, status: r.data?.status });
      void admission.refetch();
      void classes.refetch();
    }
  }

  return (
    <DashShell title="پذیرش از تعیین سطح">
      <PageHead
        title="پذیرش از روی تعیین سطح"
        sub="آخرین نتیجهٔ آزمون و کلاس‌های هم‌سطح با جای خالی. تصمیم نهایی با پذیرش است."
        actions={
          <Link className="btn sec" href="/dashboard/placement">
            <Icon name="target" size="s" />
            آزمون تعیین سطح
          </Link>
        }
      />
      {!staff ? (
        <Empty icon="lock" title="این بخش برای پذیرش و مدیر است" text="فقط کارکنان مؤسسه می‌توانند از نتیجهٔ تعیین سطح، کلاس پیشنهاد دهند." />
      ) : (
        <div className="split rev t-stack" style={{ ["--aside" as string]: "340px" }}>
          <aside className="col gap-m">
            <div className="col gap-s">
              <SearchBox value={q} onChange={setQ} placeholder="جستجوی زبان‌آموز با نام، ایمیل یا تلفن" />
              {term ? (
                <div className="card s col gap-xs" role="radiogroup" aria-label="نتیجهٔ جستجوی زبان‌آموز" style={{ maxHeight: 320, overflow: "auto" }}>
                  {students.isLoading ? (
                    <LoadingCards n={2} h={44} />
                  ) : students.error ? (
                    <ErrorNote text="فهرست زبان‌آموزان دریافت نشد." onRetry={() => void students.refetch()} />
                  ) : matches.length ? (
                    matches.map((s) => (
                      <button
                        key={s.id}
                        type="button"
                        role="radio"
                        aria-checked={studentId === String(s.id)}
                        className={cx("opt-c", studentId === String(s.id) && "on")}
                        style={{ minHeight: 48 }}
                        onClick={() => pick(s.id)}
                      >
                        <span className="rad" />
                        <span className="col grow" style={{ gap: 0 }}>
                          <span className="sm">{s.fullName}</span>
                          <span className="xs mut ltr" style={{ textAlign: "start", overflowWrap: "anywhere" }}>
                            {s.email}
                          </span>
                        </span>
                        {s.isActive === false ? <Pill tone="out">غیرفعال</Pill> : null}
                      </button>
                    ))
                  ) : (
                    <p className="sm mut" style={{ padding: 8 }}>
                      زبان‌آموزی پیدا نشد. ابتدا از «کاربران» حساب بسازید.
                    </p>
                  )}
                </div>
              ) : null}
            </div>

            {studentId ? (
              <section className="card col gap-m" aria-label="زبان‌آموز انتخاب‌شده">
                <div className="row gap-m">
                  <Av name={info?.studentName ?? picked?.fullName ?? pickedRecent?.studentName ?? "?"} size="l" />
                  <div className="col grow" style={{ gap: 0 }}>
                    <b className="h3">{info?.studentName ?? picked?.fullName ?? pickedRecent?.studentName ?? "…"}</b>
                    <span className="xs mut num ltr" style={{ textAlign: "start", userSelect: "all", overflowWrap: "anywhere" }}>
                      {phone || info?.studentEmail || picked?.email || ""}
                    </span>
                  </div>
                  <button type="button" className="btn ghost sm ic" aria-label="تغییر زبان‌آموز" onClick={() => { setStudentId(""); setDone(null); }}>
                    <Icon name="x" size="s" />
                  </button>
                </div>
                {admission.isLoading ? (
                  <Skeleton h={64} />
                ) : admission.error ? (
                  <ErrorNote text="نتیجهٔ آزمون این زبان‌آموز دریافت نشد." onRetry={() => void admission.refetch()} />
                ) : attempt ? (
                  <>
                    <div className="well row gap-m">
                      {attempt.recommendedLevel ? <Lvl level={attempt.recommendedLevel} large /> : <Pill tone="out">بدون سطح</Pill>}
                      <div className="col" style={{ gap: 0, minWidth: 0 }}>
                        <b className="sm">سطح پیشنهادی آزمون</b>
                        <span className="xs mut">
                          {dayDateFa(attempt.completedAt ?? attempt.startedAt)}
                          {attempt.rawScore !== null && attempt.rawScore !== undefined && attempt.totalQuestions
                            ? ` · ${fa(attempt.rawScore)} از ${fa(attempt.totalQuestions)} پاسخ درست`
                            : ""}
                        </span>
                        {attempt.testTitle ? <span className="xs faint">{attempt.testTitle}</span> : null}
                      </div>
                    </div>
                    <span className="xs mut row gap-xs">
                      <Icon name="info" size="s" />
                      تلاش‌های تکمیل‌شده تغییرناپذیرند.
                    </span>
                  </>
                ) : (
                  <div className="note warn">
                    <Icon name="alert" />
                    <span className="sm">این زبان‌آموز هنوز آزمون تکمیل‌شده ندارد.</span>
                  </div>
                )}
              </section>
            ) : null}

            <section className="card s col gap-xs" aria-label="آزمون‌های اخیر">
              <b className="sm" style={{ padding: "2px 4px 6px" }}>
                آزمون‌های اخیر
              </b>
              {recent.isLoading ? (
                <LoadingCards n={3} h={40} />
              ) : recent.error ? (
                <ErrorNote text="آزمون‌های اخیر دریافت نشد." onRetry={() => void recent.refetch()} />
              ) : recentList.length ? (
                recentList.map((a) => {
                  const on = String(a.studentUserId) === studentId;
                  return (
                    <button
                      key={a.attemptId}
                      type="button"
                      className="row gap-s"
                      aria-pressed={on}
                      style={{ padding: 8, borderRadius: 10, width: "100%", textAlign: "start", background: on ? "var(--teal-1)" : undefined }}
                      onClick={() => pick(a.studentUserId)}
                    >
                      <Av name={a.studentName} size="s" />
                      <span className="col grow" style={{ gap: 0 }}>
                        <span className="sm">{a.studentName}</span>
                        <span className="xs faint">
                          {agoFa(a.completedAt)}
                          {a.rawScore !== null && a.rawScore !== undefined && a.totalQuestions ? ` · ${fa(a.rawScore)} از ${fa(a.totalQuestions)}` : ""}
                        </span>
                      </span>
                      {a.recommendedLevel ? <Lvl level={a.recommendedLevel} /> : <Pill tone="out">—</Pill>}
                    </button>
                  );
                })
              ) : (
                <p className="xs mut" style={{ padding: "0 4px 4px" }}>
                  هنوز آزمونی تکمیل نشده است.
                </p>
              )}
            </section>
          </aside>

          <section className="col gap-m" aria-label="کلاس‌های هم‌سطح">
            {!studentId ? (
              <div className="card">
                <Empty icon="users" title="زبان‌آموز را انتخاب کنید" text="از جستجو یا فهرست آزمون‌های اخیر یک زبان‌آموز را انتخاب کنید تا کلاس‌های هم‌سطح با جای خالی نمایش داده شود." />
              </div>
            ) : admission.isLoading ? (
              <LoadingCards n={3} h={64} />
            ) : admission.error ? (
              <ErrorNote onRetry={() => void admission.refetch()} />
            ) : !attempt ? (
              <div className="card">
                <Empty icon="target" title="نتیجهٔ آزمونی نیست" text="وقتی زبان‌آموز آزمون تعیین سطح را کامل کند، کلاس‌های هم‌سطح اینجا پیشنهاد می‌شود." />
              </div>
            ) : !level ? (
              <div className="card">
                <Empty icon="alert" title="سطحی برای این آزمون ثبت نشده" text="سطح را با مدرس بررسی کنید و از صفحهٔ کلاس‌ها ثبت‌نام کنید." />
              </div>
            ) : (
              <>
                <div className="row between wrap-r gap-s">
                  <h2 className="h2 row gap-s">
                    کلاس‌های <Lvl level={level} /> با جای خالی
                  </h2>
                  <span className="sm mut">{fa(rows.length)} کلاس</span>
                </div>

                {done ? (
                  <div className="note ok" role="status">
                    <Icon name="checkC" />
                    <span className="sm grow">
                      {info?.studentName} در {done.title} ثبت‌نام شد
                      {done.status ? ` (${ENROLL_TONE[done.status]?.[0] ?? done.status})` : ""}. فاکتور و پرداخت را از{" "}
                      <Link className="lnk" href={`/dashboard/classes/${done.classId}/enrollments`}>
                        صفحهٔ ثبت‌نام‌های کلاس
                      </Link>{" "}
                      پیگیری کنید.
                    </span>
                  </div>
                ) : null}

                <DataTable
                  rows={rows}
                  rowKey={(c) => c.classId}
                  caption={`کلاس‌های ${level} با جای خالی`}
                  empty={
                    <div className="card">
                      <Empty
                        icon="users"
                        title={`کلاس فعالی با سطح ${level} و جای خالی نیست`}
                        text="کلاس هم‌سطح بسازید یا زبان‌آموز را در لیست انتظار یک کلاس پر بگذارید، سپس اینجا ثبت‌نام کنید."
                        action={
                          <Link className="btn sec sm" href="/dashboard/classes">
                            کلاس‌ها
                          </Link>
                        }
                      />
                    </div>
                  }
                  columns={[
                    {
                      header: "کلاس",
                      cell: (c) => {
                        const why = blockReason(c);
                        return (
                          <span className="col" style={{ gap: 0 }}>
                            <b className="sm">{c.title}</b>
                            {c.termName ? <span className="xs mut">{c.termName}</span> : null}
                            {why ? (
                              <span className="xs row gap-xs" style={{ color: c.alreadyEnrolled ? "var(--muted)" : "var(--warn)" }}>
                                <Icon name={c.alreadyEnrolled ? "checkC" : "lock"} size="s" />
                                {why}
                              </span>
                            ) : null}
                          </span>
                        );
                      },
                    },
                    { header: "استاد", cell: (c) => <span className="sm">{classOf.get(c.classId)?.teacherName || "—"}</span> },
                    {
                      header: "جلسهٔ بعد",
                      cell: (c) => {
                        const next = classOf.get(c.classId)?.nextSessionAtUtc;
                        return <span className="xs">{next ? `${relDayFa(next)} ${timeFa(next)}` : "—"}</span>;
                      },
                    },
                    {
                      header: "جای خالی",
                      cell: (c) => (
                        <span className="row wrap-r gap-xs">
                          {c.seatsRemaining > 0 ? <Pill tone={c.seatsRemaining < 3 ? "warn" : "teal"}>{fa(c.seatsRemaining)} جا</Pill> : <Pill tone="bad">پر</Pill>}
                          <span className="xs faint">
                            {fa(c.enrollmentCount)} از {fa(c.capacity)} نفر
                          </span>
                        </span>
                      ),
                    },
                    { header: "شهریه", end: true, cell: (c) => <FeeCell classId={c.classId} /> },
                    {
                      header: "",
                      end: true,
                      cell: (c) => {
                        const why = blockReason(c);
                        return (
                          <span className="row gap-xs" style={{ justifyContent: "flex-end" }}>
                            <Link className="btn ghost xs" href={`/dashboard/classes/${c.classId}/enrollments`}>
                              ثبت‌نام‌ها
                            </Link>
                            <button
                              type="button"
                              className="btn pri xs"
                              disabled={Boolean(why) || busyId !== null}
                              title={why ?? undefined}
                              onClick={() => void enroll(c)}
                            >
                              {busyId === c.classId ? "در حال ثبت…" : c.alreadyEnrolled ? "ثبت‌نام شده" : c.termClosed ? "ترم بسته" : "ثبت‌نام"}
                            </button>
                          </span>
                        );
                      },
                    },
                  ]}
                />

                {full.length ? (
                  <div className="note navy">
                    <Icon name="info" />
                    <span className="sm">
                      {fa(full.length)} کلاس هم‌سطح دیگر پر است و در جدول نیامده؛ برای لیست انتظار به صفحهٔ ثبت‌نام‌های آن بروید:{" "}
                      {full.map((c, i) => (
                        <span key={c.classId}>
                          {i ? "، " : ""}
                          <Link className="lnk" href={`/dashboard/classes/${c.classId}/enrollments`}>
                            {c.title}
                          </Link>
                        </span>
                      ))}
                    </span>
                  </div>
                ) : null}
              </>
            )}
          </section>
        </div>
      )}
    </DashShell>
  );
}
