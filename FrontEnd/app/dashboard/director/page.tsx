"use client";

import Link from "next/link";
import { useEffect, useMemo, useState } from "react";

import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Bar, Donut, Empty, ErrorNote, Icon, LoadingCards, PageHead, Pill } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";
import { useApi } from "@lib/useApi";
import { hasDirectorAccess } from "@lib/utils";
import { useAppSelector } from "@store/index";

type Term = { id: number; name: string; startDate: string; status: string };
type Row = { classId: number; title: string; capacity: number; activeSeats: number; fillPercent: number; attendancePercent: number; remaining: number; dropped: number; atRisk: boolean };
type Director = {
  termId: number;
  termName: string;
  capacity: { classCount: number; seatCapacity: number; activeSeats: number; fillPercent: number };
  attendance: { occurrenceCount: number; markedCount: number; presentOrExcusedCount: number; percent: number };
  collections: { currency: string; invoicedNet: number; paidTotal: number; remaining: number; overdueCount: number; overdueRemaining: number };
  churn: { active: number; dropped: number; churnPercent: number };
  classes: Row[];
};

function risk(L: ReturnType<typeof useI18n>, r: Row): [string, "bad" | "warn"] | null {
  const { t, pct } = L;
  if (r.fillPercent < 50) return [t("director.riskFill", { fill: pct(r.fillPercent), seats: r.capacity - r.activeSeats }), "bad"];
  if (r.attendancePercent > 0 && r.attendancePercent < 80) return [t("director.riskAttendance", { value: pct(r.attendancePercent) }), "warn"];
  if (r.dropped >= 2) return [t("director.riskDropped", { count: r.dropped }), "warn"];
  return r.atRisk ? [t("director.riskReview"), "warn"] : null;
}

/** Judge the term at a glance: fill, recorded attendance, collections and churn. */
export default function DirectorPage() {
  const L = useI18n();
  const { t, num, grp, pct, millions, currencyLabel } = L;
  const role = useAppSelector((s) => s.auth.role);
  const canView = hasDirectorAccess(role);
  const terms = useApi<Term[]>(canView ? "Terms" : null, { id: "terms" });
  const termList = useMemo(() => [...(terms.data ?? [])].sort((a, b) => b.startDate.localeCompare(a.startDate)), [terms.data]);
  const [termId, setTermId] = useState("");
  useEffect(() => {
    if (!termId && termList.length) setTermId(String((termList.find((x) => x.status === "Open") ?? termList[0]).id));
  }, [termList, termId]);
  const { data: d, isLoading, error, refetch } = useApi<Director>(canView && termId ? `DirectorDashboard?termId=${termId}` : null, { id: `director-${termId}` });
  const cur = currencyLabel(d?.collections.currency);
  const sorted = [...(d?.classes ?? [])].sort((a, b) => b.fillPercent - a.fillPercent);
  const flagged = (d?.classes ?? []).map((r) => ({ r, k: risk(L, r) })).filter((x) => x.k) as Array<{ r: Row; k: [string, "bad" | "warn"] }>;
  const collected = d && d.collections.invoicedNet ? Math.round((d.collections.paidTotal / d.collections.invoicedNet) * 100) : 0;
  const overduePct = d && d.collections.invoicedNet ? Math.round((d.collections.overdueRemaining / d.collections.invoicedNet) * 100) : 0;

  return (
    <DashShell title={t("director.title")}>
      <PageHead
        title={t("director.title")}
        sub={t("director.sub")}
        actions={
          <>
            <label className="inpw" style={{ minWidth: 180 }}>
              <span className="sr-only">{t("director.term")}</span>
              <select className="inp" value={termId} onChange={(e) => setTermId(e.target.value)}>
                {termList.map((x) => (
                  <option key={x.id} value={x.id}>
                    {x.name}
                  </option>
                ))}
              </select>
            </label>
            <Link className="btn sec" href="/dashboard/revenue">
              {t("director.revenue")}
            </Link>
            <Link className="btn sec" href="/dashboard/debtors">
              {t("director.debtors")}
            </Link>
          </>
        }
      />
      {!canView ? (
        <Empty icon="lock" title={t("director.directorOnly")} />
      ) : isLoading || terms.isLoading ? (
        <LoadingCards n={4} />
      ) : error ? (
        <ErrorNote text={error} onRetry={() => void refetch()} />
      ) : !d ? (
        <Empty icon="chart" title={t("director.noTerm")} />
      ) : (
        <>
          <div className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-2 desktop:grid-cols-4">
            <div className="kpi flex items-center gap-4" style={{ flexDirection: "row", alignItems: "center" }}>
              <Donut value={d.capacity.fillPercent} label={pct(d.capacity.fillPercent)} />
              <div className="flex flex-col gap-3" style={{ gap: 0 }}>
                <span className="k-l">{t("director.fill")}</span>
                <b className="tabular-nums">{t("director.seatsOf", { active: d.capacity.activeSeats, capacity: d.capacity.seatCapacity })}</b>
                <span className="k-d">{t("director.classes", { count: d.capacity.classCount })}</span>
              </div>
            </div>
            <div className="kpi flex items-center gap-4" style={{ flexDirection: "row", alignItems: "center" }}>
              <Donut value={d.attendance.percent} label={pct(d.attendance.percent)} color="var(--navy)" />
              <div className="flex flex-col gap-3" style={{ gap: 0 }}>
                <span className="k-l">{t("director.attendance")}</span>
                <b className="tabular-nums">{t("director.markedOf", { present: d.attendance.presentOrExcusedCount, marked: d.attendance.markedCount })}</b>
                <span className="k-d">{t("director.sessionsInTerm", { count: Math.max(0, d.attendance.occurrenceCount) })}</span>
              </div>
            </div>
            <div className="kpi">
              <span className="k-l">{t("director.collections")}</span>
              <span className="k-v tabular-nums">{pct(collected)}</span>
              <Bar value={collected} />
              <span className="k-d flex items-center gap-3 justify-between">
                <span>
                  {t("director.millionsOf", { paid: millions(d.collections.paidTotal), total: millions(d.collections.invoicedNet), currency: cur })}
                </span>
                <span style={{ color: "var(--bad)" }}>{t("director.overdue", { value: pct(overduePct) })}</span>
              </span>
            </div>
            <div className="kpi">
              <span className="k-l">{t("director.churn")}</span>
              <span className="k-v tabular-nums">{pct(d.churn.churnPercent)}</span>
              <span className="k-d">
                {t("director.churnFormula", { dropped: d.churn.dropped, active: d.churn.active })}
              </span>
            </div>
          </div>

          <div className="grid grid-cols-1 items-start gap-5 sm:gap-6 desktop:gap-8 desktop:grid-cols-[minmax(0,1fr)_var(--aside,360px)] max-desktop:[&>[data-sticky-aside]]:static" style={{ ["--aside" as string]: "420px" }}>
            <section className="card flex flex-col gap-4">
              <b className="h3">{t("director.fillByClass")}</b>
              {sorted.length ? (
                sorted.map((r) => (
                  <Link key={r.classId} className="flex items-center gap-4" href={`/dashboard/classes/${r.classId}/enrollments`}>
                    <span className="sm" style={{ width: 130, whiteSpace: "nowrap", overflow: "hidden", textOverflow: "ellipsis" }}>
                      {r.title}
                    </span>
                    <div className="min-w-0 flex-1">
                      <Bar value={r.fillPercent} tone={r.fillPercent < 50 ? "bad" : r.fillPercent < 75 ? "warn" : ""} />
                    </div>
                    <span className="xs tabular-nums" style={{ width: 40 }}>
                      {pct(r.fillPercent)}
                    </span>
                  </Link>
                ))
              ) : (
                <p className="sm mut">{t("director.noClasses")}</p>
              )}
            </section>
            <section className="card flex flex-col gap-4">
              <b className="h3">{t("director.attention")}</b>
              {flagged.length ? (
                flagged.map(({ r, k }) => (
                  <Link key={r.classId} className="flex items-start gap-4" href={`/dashboard/classes/${r.classId}/enrollments`}>
                    <span className={`ico ${k[1]}`}>
                      <Icon name="alert" size="s" />
                    </span>
                    <div className="flex flex-col gap-3" style={{ gap: 0 }}>
                      <b className="sm">{r.title}</b>
                      <span className="xs mut">{k[0]}</span>
                    </div>
                  </Link>
                ))
              ) : (
                <div className="note ok">
                  <Icon name="checkC" />
                  <span className="sm">{t("director.noRisk")}</span>
                </div>
              )}
            </section>
          </div>

          <DataTable
            rows={d.classes}
            rowKey={(r) => r.classId}
            columns={[
              { header: t("director.colClass"), cell: (r) => <b className="sm">{r.title}</b> },
              { header: t("director.colFill"), cell: (r) => <span className="tabular-nums">{num(r.activeSeats)}/{num(r.capacity)}</span> },
              { header: t("director.colAttendance"), end: true, cell: (r) => <span className="tabular-nums">{r.attendancePercent ? pct(r.attendancePercent) : "—"}</span> },
              { header: t("director.colRemaining"), end: true, cell: (r) => <span className="tabular-nums">{grp(r.remaining)}</span> },
              { header: t("director.colDropped"), end: true, cell: (r) => <span className="tabular-nums">{num(r.dropped)}</span> },
              {
                header: "",
                cell: (r) => {
                  const k = risk(L, r);
                  return k ? <Pill tone={k[1]}>{k[1] === "bad" ? t("director.atRisk") : t("director.watch")}</Pill> : null;
                },
              },
            ]}
          />
        </>
      )}
    </DashShell>
  );
}
