"use client";

import Link from "next/link";
import { useEffect, useMemo, useState } from "react";

import DashShell from "@components/shell/DashShell";
import { classModeKeys } from "@components/site/levels";
import DataTable from "@components/ui/DataTable";
import { Av, ENROLL_TONE, Empty, ErrorNote, Icon, LoadingCards, Lvl, Money, PageHead, Pill, SearchBox, Skeleton, cx } from "@components/ui/kit";
import { toLatinDigits } from "@lib/fa";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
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
function blockReason(c: PlacementClassSuggestion): MessageKey | null {
  if (c.alreadyEnrolled) return "admit.blockEnrolled";
  if (c.termClosed) return "admit.blockTerm";
  if (c.seatsRemaining <= 0) return "admit.blockFull";
  return null;
}

/** Fee resolved from the class/course fee plan for this term. */
function FeeCell({ classId }: { classId: number }) {
  const { t } = useI18n();
  const { data, isLoading } = useApi<ResolvedFee>(`FeePlans/resolve?classId=${classId}`, { id: `fee-resolve-${classId}` });
  if (isLoading) return <Skeleton h={14} w={72} />;
  if (!data?.exists || data.amount === null || data.amount === undefined) return <span className="xs mut">{t("admit.feeUnset")}</span>;
  return <Money amount={data.amount} currency={data.currency} />;
}

/** Placement result → enrollment in a same-level class with free seats, in one screen. */
export default function PlacementAdmitPage() {
  const { t, num, ago, fmtDayDate, relDay, fmtTime } = useI18n();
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
    <DashShell title={t("admit.shellTitle")}>
      <PageHead
        title={t("admit.title")}
        sub={t("admit.sub")}
        actions={
          <Link className="btn sec" href="/dashboard/placement">
            <Icon name="target" size="s" />
            {t("admit.placementTest")}
          </Link>
        }
      />
      {!staff ? (
        <Empty icon="lock" title={t("admit.staffOnlyT")} text={t("admit.staffOnlyS")} />
      ) : (
        <div className="split rev t-stack" style={{ ["--aside" as string]: "340px" }}>
          <aside className="col gap-m">
            <div className="col gap-s">
              <SearchBox value={q} onChange={setQ} placeholder={t("admit.search")} />
              {term ? (
                <div className="card s col gap-xs" role="radiogroup" aria-label={t("admit.searchResults")} style={{ maxHeight: 320, overflow: "auto" }}>
                  {students.isLoading ? (
                    <LoadingCards n={2} h={44} />
                  ) : students.error ? (
                    <ErrorNote text={t("admit.studentsFailed")} onRetry={() => void students.refetch()} />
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
                        {s.isActive === false ? <Pill tone="out">{t("admit.inactive")}</Pill> : null}
                      </button>
                    ))
                  ) : (
                    <p className="sm mut" style={{ padding: 8 }}>
                      {t("admit.noStudent")}
                    </p>
                  )}
                </div>
              ) : null}
            </div>

            {studentId ? (
              <section className="card col gap-m" aria-label={t("admit.selected")}>
                <div className="row gap-m">
                  <Av name={info?.studentName ?? picked?.fullName ?? pickedRecent?.studentName ?? "?"} size="l" />
                  <div className="col grow" style={{ gap: 0 }}>
                    <b className="h3">{info?.studentName ?? picked?.fullName ?? pickedRecent?.studentName ?? "…"}</b>
                    <span className="xs mut num ltr" style={{ textAlign: "start", userSelect: "all", overflowWrap: "anywhere" }}>
                      {phone || info?.studentEmail || picked?.email || ""}
                    </span>
                  </div>
                  <button type="button" className="btn ghost sm ic" aria-label={t("admit.change")} onClick={() => { setStudentId(""); setDone(null); }}>
                    <Icon name="x" size="s" />
                  </button>
                </div>
                {admission.isLoading ? (
                  <Skeleton h={64} />
                ) : admission.error ? (
                  <ErrorNote text={t("admit.resultFailed")} onRetry={() => void admission.refetch()} />
                ) : attempt ? (
                  <>
                    <div className="well row gap-m">
                      {attempt.recommendedLevel ? <Lvl level={attempt.recommendedLevel} large /> : <Pill tone="out">{t("admit.noLevel")}</Pill>}
                      <div className="col" style={{ gap: 0, minWidth: 0 }}>
                        <b className="sm">{t("admit.suggested")}</b>
                        <span className="xs mut">
                          {fmtDayDate(attempt.completedAt ?? attempt.startedAt)}
                          {attempt.rawScore !== null && attempt.rawScore !== undefined && attempt.totalQuestions
                            ? t("admit.correctOf", { score: attempt.rawScore, total: attempt.totalQuestions })
                            : ""}
                        </span>
                        {attempt.testTitle ? <span className="xs faint">{attempt.testTitle}</span> : null}
                      </div>
                    </div>
                    <span className="xs mut row gap-xs">
                      <Icon name="info" size="s" />
                      {t("admit.immutable")}
                    </span>
                  </>
                ) : (
                  <div className="note warn">
                    <Icon name="alert" />
                    <span className="sm">{t("admit.noAttempt")}</span>
                  </div>
                )}
              </section>
            ) : null}

            <section className="card s col gap-xs" aria-label={t("admit.recent")}>
              <b className="sm" style={{ padding: "2px 4px 6px" }}>
                {t("admit.recent")}
              </b>
              {recent.isLoading ? (
                <LoadingCards n={3} h={40} />
              ) : recent.error ? (
                <ErrorNote text={t("admit.recentFailed")} onRetry={() => void recent.refetch()} />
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
                          {ago(a.completedAt)}
                          {a.rawScore !== null && a.rawScore !== undefined && a.totalQuestions ? t("admit.scoreOf", { score: a.rawScore, total: a.totalQuestions }) : ""}
                        </span>
                      </span>
                      {a.recommendedLevel ? <Lvl level={a.recommendedLevel} /> : <Pill tone="out">—</Pill>}
                    </button>
                  );
                })
              ) : (
                <p className="xs mut" style={{ padding: "0 4px 4px" }}>
                  {t("admit.noRecent")}
                </p>
              )}
            </section>
          </aside>

          <section className="col gap-m" aria-label={t("admit.sameLevel")}>
            {!studentId ? (
              <div className="card">
                <Empty icon="users" title={t("admit.pickT")} text={t("admit.pickS")} />
              </div>
            ) : admission.isLoading ? (
              <LoadingCards n={3} h={64} />
            ) : admission.error ? (
              <ErrorNote onRetry={() => void admission.refetch()} />
            ) : !attempt ? (
              <div className="card">
                <Empty icon="target" title={t("admit.noResultT")} text={t("admit.noResultS")} />
              </div>
            ) : !level ? (
              <div className="card">
                <Empty icon="alert" title={t("admit.noLevelT")} text={t("admit.noLevelS")} />
              </div>
            ) : (
              <>
                <div className="row between wrap-r gap-s">
                  <h2 className="h2 row gap-s">
                    {t("admit.classesOf")} <Lvl level={level} /> {t("admit.withSeats")}
                  </h2>
                  <span className="sm mut">{t("admit.classCount", { count: rows.length })}</span>
                </div>

                {done ? (
                  <div className="note ok" role="status">
                    <Icon name="checkC" />
                    <span className="sm grow">
                      {t("admit.doneLine", {
                        student: info?.studentName ?? "",
                        class: done.title,
                        status: done.status ? ` (${ENROLL_TONE[done.status] ? t(ENROLL_TONE[done.status][0]) : done.status})` : "",
                      })}{" "}
                      <Link className="lnk" href={`/dashboard/classes/${done.classId}/enrollments`}>
                        {t("admit.doneLink")}
                      </Link>{" "}
                      {t("admit.doneEnd")}
                    </span>
                  </div>
                ) : null}

                <DataTable
                  rows={rows}
                  rowKey={(c) => c.classId}
                  caption={t("admit.caption", { level })}
                  empty={
                    <div className="card">
                      <Empty
                        icon="users"
                        title={t("admit.emptyT", { level })}
                        text={t("admit.emptyS")}
                        action={
                          <Link className="btn sec sm" href="/dashboard/classes">
                            {t("admit.classes")}
                          </Link>
                        }
                      />
                    </div>
                  }
                  columns={[
                    {
                      header: t("admit.colClass"),
                      cell: (c) => {
                        const why = blockReason(c);
                        return (
                          <span className="col" style={{ gap: 0 }}>
                            <b className="sm">{c.title}</b>
                            {c.termName || classModeKeys(c).length ? (
                              <span className="xs mut">{[c.termName, ...classModeKeys(c).map((k) => t(k))].filter(Boolean).join(" · ")}</span>
                            ) : null}
                            {why ? (
                              <span className="xs row gap-xs" style={{ color: c.alreadyEnrolled ? "var(--muted)" : "var(--warn)" }}>
                                <Icon name={c.alreadyEnrolled ? "checkC" : "lock"} size="s" />
                                {t(why)}
                              </span>
                            ) : null}
                          </span>
                        );
                      },
                    },
                    { header: t("admit.colTeacher"), cell: (c) => <span className="sm">{classOf.get(c.classId)?.teacherName || "—"}</span> },
                    {
                      header: t("admit.colNext"),
                      cell: (c) => {
                        const next = classOf.get(c.classId)?.nextSessionAtUtc;
                        return <span className="xs">{next ? `${relDay(next)} ${fmtTime(next)}` : "—"}</span>;
                      },
                    },
                    {
                      header: t("admit.colSeats"),
                      cell: (c) => (
                        <span className="row wrap-r gap-xs">
                          {c.seatsRemaining > 0 ? <Pill tone={c.seatsRemaining < 3 ? "warn" : "teal"}>{t("admit.seats", { count: c.seatsRemaining })}</Pill> : <Pill tone="bad">{t("admit.full")}</Pill>}
                          <span className="xs faint">
                            {t("admit.ofCapacity", { count: c.enrollmentCount, capacity: c.capacity })}
                          </span>
                        </span>
                      ),
                    },
                    { header: t("admit.colFee"), end: true, cell: (c) => <FeeCell classId={c.classId} /> },
                    {
                      header: "",
                      end: true,
                      cell: (c) => {
                        const why = blockReason(c);
                        return (
                          <span className="row gap-xs" style={{ justifyContent: "flex-end" }}>
                            <Link className="btn ghost xs" href={`/dashboard/classes/${c.classId}/enrollments`}>
                              {t("admit.enrollments")}
                            </Link>
                            <button
                              type="button"
                              className="btn pri xs"
                              disabled={Boolean(why) || busyId !== null}
                              title={why ? t(why) : undefined}
                              onClick={() => void enroll(c)}
                            >
                              {busyId === c.classId ? t("admit.enrolling") : c.alreadyEnrolled ? t("admit.enrolled") : c.termClosed ? t("admit.termClosed") : t("admit.enroll")}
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
                      {t("admit.fullNote", { count: full.length })}{" "}
                      {full.map((c, i) => (
                        <span key={c.classId}>
                          {i ? t("fmt.listSep") : ""}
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
