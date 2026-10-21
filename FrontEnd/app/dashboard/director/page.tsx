"use client";

import Link from "next/link";
import { useEffect, useMemo, useState } from "react";

import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Bar, Donut, Empty, ErrorNote, Icon, LoadingCards, PageHead, Pill } from "@components/ui/kit";
import { currencyLabel, fa, grp, millions, pct } from "@lib/fa";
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

function risk(r: Row): [string, "bad" | "warn"] | null {
  if (r.fillPercent < 50) return [`پرشدن ${pct(r.fillPercent)} · ${fa(r.capacity - r.activeSeats)} جای خالی`, "bad"];
  if (r.attendancePercent > 0 && r.attendancePercent < 80) return [`حضور ${pct(r.attendancePercent)}`, "warn"];
  if (r.dropped >= 2) return [`${fa(r.dropped)} انصراف`, "warn"];
  return r.atRisk ? ["نیاز به بررسی", "warn"] : null;
}

/** Judge the term at a glance: fill, recorded attendance, collections and churn. */
export default function DirectorPage() {
  const role = useAppSelector((s) => s.auth.role);
  const canView = hasDirectorAccess(role);
  const terms = useApi<Term[]>(canView ? "Terms" : null, { id: "terms" });
  const termList = useMemo(() => [...(terms.data ?? [])].sort((a, b) => b.startDate.localeCompare(a.startDate)), [terms.data]);
  const [termId, setTermId] = useState("");
  useEffect(() => {
    if (!termId && termList.length) setTermId(String((termList.find((t) => t.status === "Open") ?? termList[0]).id));
  }, [termList, termId]);
  const { data: d, isLoading, error, refetch } = useApi<Director>(canView && termId ? `DirectorDashboard?termId=${termId}` : null, { id: `director-${termId}` });
  const cur = currencyLabel(d?.collections.currency);
  const sorted = [...(d?.classes ?? [])].sort((a, b) => b.fillPercent - a.fillPercent);
  const flagged = (d?.classes ?? []).map((r) => ({ r, k: risk(r) })).filter((x) => x.k) as Array<{ r: Row; k: [string, "bad" | "warn"] }>;
  const collected = d && d.collections.invoicedNet ? Math.round((d.collections.paidTotal / d.collections.invoicedNet) * 100) : 0;
  const overduePct = d && d.collections.invoicedNet ? Math.round((d.collections.overdueRemaining / d.collections.invoicedNet) * 100) : 0;

  return (
    <DashShell title="نمای مدیر">
      <PageHead
        title="نمای مدیر"
        sub="ظرفیت، حضور، وصول و ریزش ترم را در یک نگاه ببینید."
        actions={
          <>
            <label className="inpw" style={{ minWidth: 180 }}>
              <span className="sr">ترم</span>
              <select className="inp" value={termId} onChange={(e) => setTermId(e.target.value)}>
                {termList.map((t) => (
                  <option key={t.id} value={t.id}>
                    {t.name}
                  </option>
                ))}
              </select>
            </label>
            <Link className="btn sec" href="/dashboard/revenue">
              درآمد
            </Link>
            <Link className="btn sec" href="/dashboard/debtors">
              بدهکاران
            </Link>
          </>
        }
      />
      {!canView ? (
        <Empty icon="lock" title="این نما فقط برای مدیر است" />
      ) : isLoading || terms.isLoading ? (
        <LoadingCards n={4} />
      ) : error ? (
        <ErrorNote onRetry={() => void refetch()} />
      ) : !d ? (
        <Empty icon="chart" title="ترمی برای گزارش نیست" />
      ) : (
        <>
          <div className="g" style={{ ["--c" as string]: 4, ["--ct" as string]: 2, ["--cm" as string]: 1 }}>
            <div className="kpi row gap-m" style={{ flexDirection: "row", alignItems: "center" }}>
              <Donut value={d.capacity.fillPercent} label={pct(d.capacity.fillPercent)} />
              <div className="col" style={{ gap: 0 }}>
                <span className="k-l">پرشدن ظرفیت</span>
                <b className="num">
                  {fa(d.capacity.activeSeats)} از {fa(d.capacity.seatCapacity)} صندلی
                </b>
                <span className="k-d">{fa(d.capacity.classCount)} کلاس</span>
              </div>
            </div>
            <div className="kpi row gap-m" style={{ flexDirection: "row", alignItems: "center" }}>
              <Donut value={d.attendance.percent} label={pct(d.attendance.percent)} color="var(--navy)" />
              <div className="col" style={{ gap: 0 }}>
                <span className="k-l">حضور ثبت‌شده</span>
                <b className="num">
                  {fa(d.attendance.presentOrExcusedCount)} از {fa(d.attendance.markedCount)} ثبت
                </b>
                <span className="k-d">{fa(Math.max(0, d.attendance.occurrenceCount))} جلسه در ترم</span>
              </div>
            </div>
            <div className="kpi">
              <span className="k-l">وصول</span>
              <span className="k-v num">{pct(collected)}</span>
              <Bar value={collected} />
              <span className="k-d row between">
                <span>
                  {millions(d.collections.paidTotal)} از {millions(d.collections.invoicedNet)} میلیون {cur}
                </span>
                <span style={{ color: "var(--bad)" }}>معوقه {pct(overduePct)}</span>
              </span>
            </div>
            <div className="kpi">
              <span className="k-l">ریزش</span>
              <span className="k-v num">{pct(d.churn.churnPercent)}</span>
              <span className="k-d">
                {fa(d.churn.dropped)} انصراف ÷ ({fa(d.churn.active)} فعال + {fa(d.churn.dropped)} انصراف)
              </span>
            </div>
          </div>

          <div className="split t-stack" style={{ ["--aside" as string]: "420px" }}>
            <section className="card col gap-m">
              <b className="h3">پرشدن به تفکیک کلاس</b>
              {sorted.length ? (
                sorted.map((r) => (
                  <Link key={r.classId} className="row gap-m" href={`/dashboard/classes/${r.classId}/enrollments`}>
                    <span className="sm" style={{ width: 130, whiteSpace: "nowrap", overflow: "hidden", textOverflow: "ellipsis" }}>
                      {r.title}
                    </span>
                    <div className="grow">
                      <Bar value={r.fillPercent} tone={r.fillPercent < 50 ? "bad" : r.fillPercent < 75 ? "warn" : ""} />
                    </div>
                    <span className="xs num" style={{ width: 40 }}>
                      {pct(r.fillPercent)}
                    </span>
                  </Link>
                ))
              ) : (
                <p className="sm mut">کلاسی در این ترم نیست.</p>
              )}
            </section>
            <section className="card col gap-m">
              <b className="h3">نیاز به توجه</b>
              {flagged.length ? (
                flagged.map(({ r, k }) => (
                  <Link key={r.classId} className="row top gap-m" href={`/dashboard/classes/${r.classId}/enrollments`}>
                    <span className={`ico ${k[1]}`}>
                      <Icon name="alert" size="s" />
                    </span>
                    <div className="col" style={{ gap: 0 }}>
                      <b className="sm">{r.title}</b>
                      <span className="xs mut">{k[0]}</span>
                    </div>
                  </Link>
                ))
              ) : (
                <div className="note ok">
                  <Icon name="checkC" />
                  <span className="sm">کلاس در خطری نیست.</span>
                </div>
              )}
            </section>
          </div>

          <DataTable
            rows={d.classes}
            rowKey={(r) => r.classId}
            columns={[
              { header: "کلاس", cell: (r) => <b className="sm">{r.title}</b> },
              { header: "پرشدن", cell: (r) => <span className="num">{fa(r.activeSeats)}/{fa(r.capacity)}</span> },
              { header: "حضور", end: true, cell: (r) => <span className="num">{r.attendancePercent ? pct(r.attendancePercent) : "—"}</span> },
              { header: "مانده", end: true, cell: (r) => <span className="num">{grp(r.remaining)}</span> },
              { header: "انصراف", end: true, cell: (r) => <span className="num">{fa(r.dropped)}</span> },
              {
                header: "",
                cell: (r) => {
                  const k = risk(r);
                  return k ? <Pill tone={k[1]}>{k[1] === "bad" ? "در خطر" : "توجه"}</Pill> : null;
                },
              },
            ]}
          />
        </>
      )}
    </DashShell>
  );
}
