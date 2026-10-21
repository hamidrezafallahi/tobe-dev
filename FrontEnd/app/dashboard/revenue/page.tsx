"use client";

import { useEffect, useMemo, useState } from "react";

import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Bar, ColsChart, Empty, ErrorNote, Field, Icon, Kpi, LoadingCards, PageHead } from "@components/ui/kit";
import { currencyLabel, fa, millions, pct } from "@lib/fa";
import { useApi } from "@lib/useApi";
import { hasDirectorAccess } from "@lib/utils";
import { PAYMENT_METHOD_LABELS, type TermRevenueReport } from "@models/index";
import { useAppSelector } from "@store/index";

type Term = { id: number; name: string; startDate: string; endDate: string; status: string };
const M = (n?: number | null) => millions(n ?? 0);

/** Director: invoiced vs collected vs outstanding for a term; discounts and credit notes shown apart from income. */
export default function DashboardRevenuePage() {
  const role = useAppSelector((s) => s.auth.role);
  const canView = hasDirectorAccess(role);
  const terms = useApi<Term[]>(canView ? "Terms" : null, { id: "terms" });
  const termList = useMemo(() => [...(terms.data ?? [])].sort((a, b) => b.startDate.localeCompare(a.startDate)), [terms.data]);
  const [termId, setTermId] = useState("");
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  useEffect(() => {
    if (!termId && termList.length) {
      const t = termList.find((x) => x.status === "Open") ?? termList[0];
      setTermId(String(t.id));
      setFrom(t.startDate.slice(0, 10));
      setTo(t.endDate.slice(0, 10));
    }
  }, [termList, termId]);
  const url = termId ? `Invoices/revenue?termId=${termId}${from ? `&from=${from}` : ""}${to ? `&to=${to}` : ""}` : null;
  const { data: r, isLoading, error, refetch } = useApi<TermRevenueReport>(canView ? url : null, { id: `revenue-${termId}-${from}-${to}` });
  const cur = currencyLabel(r?.currency);
  const courses = r?.byCourse ?? [];
  const max = Math.max(1, ...courses.map((c) => (c.collected + c.outstanding) / 1_000_000));

  function pickTerm(id: string) {
    setTermId(id);
    const t = termList.find((x) => String(x.id) === id);
    if (t) {
      setFrom(t.startDate.slice(0, 10));
      setTo(t.endDate.slice(0, 10));
    }
  }
  function exportCsv() {
    if (!r) return;
    const rows = [["Course", "Invoiced", "Collected", "Outstanding", "Invoices"], ...courses.map((c) => [c.courseName, c.invoiced, c.collected, c.outstanding, c.invoiceCount])];
    const blob = new Blob(["﻿" + rows.map((x) => x.map((v) => (/[",\n]/.test(String(v)) ? `"${String(v).replace(/"/g, '""')}"` : String(v))).join(",")).join("\n")], { type: "text/csv;charset=utf-8" });
    const a = document.createElement("a");
    a.href = URL.createObjectURL(blob);
    a.download = `revenue-${r.termCode}.csv`;
    a.click();
    URL.revokeObjectURL(a.href);
  }

  return (
    <DashShell title="درآمد ترم">
      <PageHead
        title="درآمد ترم"
        sub={r ? `${r.termName} · ارقام به میلیون ${cur}` : "ارقام به میلیون ریال"}
        actions={
          <>
            <label className="inpw" style={{ minWidth: 200 }}>
              <span className="sr">ترم</span>
              <select className="inp" value={termId} onChange={(e) => pickTerm(e.target.value)}>
                {termList.map((t) => (
                  <option key={t.id} value={t.id}>
                    {t.name}
                  </option>
                ))}
              </select>
            </label>
            <button type="button" className="btn sec" disabled={!courses.length} onClick={exportCsv}>
              <Icon name="download" size="s" />
              CSV
            </button>
          </>
        }
      />
      {!canView ? (
        <Empty icon="lock" title="گزارش درآمد فقط برای مدیر است" />
      ) : (
        <>
          <div className="row wrap-r gap-s" style={{ alignItems: "flex-end" }}>
            <Field label="از (پرداخت‌ها)">
              <input className="inp ltr" type="date" value={from} onChange={(e) => setFrom(e.target.value)} style={{ height: 40, width: 160 }} />
            </Field>
            <Field label="تا">
              <input className="inp ltr" type="date" value={to} onChange={(e) => setTo(e.target.value)} style={{ height: 40, width: 160 }} />
            </Field>
          </div>
          {isLoading || terms.isLoading ? (
            <LoadingCards n={3} />
          ) : error ? (
            <ErrorNote onRetry={() => void refetch()} />
          ) : !r ? (
            <Empty icon="trend" title="ترمی برای گزارش نیست" />
          ) : (
            <>
              <div className="g" style={{ ["--c" as string]: 4, ["--ct" as string]: 2, ["--cm" as string]: 2 }}>
                <Kpi label="صادرشده" value={M(r.invoicedTotal)} delta={`میلیون ${cur} · ${fa(r.invoiceCount ?? 0)} فاکتور`} icon="receipt" />
                <Kpi label="وصول‌شده" value={M(r.paidTotal)} delta={r.invoicedTotal ? `${pct(Math.round((r.paidTotal / r.invoicedTotal) * 100))} از صادرشده · ${fa(r.paymentCount)} پرداخت` : `${fa(r.paymentCount)} پرداخت`} deltaTone="up" icon="checkC" tone="ok" />
                <Kpi label="مانده" value={M(r.outstandingTotal)} delta={`${M(r.overdueTotal)} معوق`} icon="alert" tone="warn" />
                <Kpi label="تخفیف و بستانکار" value={M((r.discountTotal ?? 0) + r.creditNoteTotal)} delta={`${fa(r.discountCount ?? 0)} تخفیف · ${fa(r.creditNoteCount)} سند بستانکار`} icon="receipt" tone="navy" />
              </div>

              {courses.length ? (
                <section className="card col gap-m">
                  <div className="row between wrap-r">
                    <b className="h3">به تفکیک دوره</b>
                    <span className="row gap-m xs mut">
                      <span className="row gap-xs">
                        <i style={{ width: 12, height: 12, borderRadius: 3, background: "var(--teal)" }} />
                        وصول‌شده
                      </span>
                      <span className="row gap-xs">
                        <i style={{ width: 12, height: 12, borderRadius: 3, background: "var(--line)" }} />
                        مانده
                      </span>
                    </span>
                  </div>
                  <ColsChart
                    series={courses.map((c) => ({ label: c.courseName, value: Math.round(c.collected / 100_000) / 10, value2: Math.round(c.outstanding / 100_000) / 10 }))}
                    max={Math.ceil(max)}
                    height={200}
                    ticks={[0, Math.ceil(max / 2), Math.ceil(max)]}
                    label="درآمد وصول‌شده و مانده به تفکیک دوره (میلیون)"
                  />
                </section>
              ) : null}

              <DataTable
                rows={courses}
                rowKey={(c) => c.courseName}
                empty={<p className="sm mut">در این ترم فاکتوری صادر نشده است.</p>}
                columns={[
                  { header: "دوره", cell: (c) => <b className="sm">{c.courseName}</b> },
                  { header: "صادرشده", end: true, cell: (c) => <span className="num">{M(c.invoiced)}</span> },
                  { header: "وصول‌شده", end: true, cell: (c) => <span className="num">{M(c.collected)}</span> },
                  { header: "مانده", end: true, cell: (c) => <span className="num">{M(c.outstanding)}</span> },
                  {
                    header: "وصول",
                    cell: (c) => {
                      const p = c.invoiced ? Math.round((c.collected / c.invoiced) * 100) : 0;
                      return (
                        <span className="row gap-s" style={{ minWidth: 110 }}>
                          <Bar value={p} tone={p < 50 ? "warn" : ""} small />
                          <span className="xs num">{pct(p)}</span>
                        </span>
                      );
                    },
                  },
                ]}
              />

              {r.byMethod.length ? (
                <section className="card col gap-s" style={{ maxWidth: 520 }}>
                  <b className="h4">روش پرداخت در بازه</b>
                  {r.byMethod.map((m) => (
                    <div key={m.method} className="row between sm">
                      <span>
                        {PAYMENT_METHOD_LABELS[m.method as keyof typeof PAYMENT_METHOD_LABELS] ?? (m.method === "OnlineGateway" ? "درگاه آنلاین" : m.method)} · {fa(m.count)} پرداخت
                      </span>
                      <b className="num">{M(m.amount)}</b>
                    </div>
                  ))}
                  <div className="hr" />
                  <div className="row between sm">
                    <span>خالص (وصول − بستانکار)</span>
                    <b className="num">{M(r.netTotal)}</b>
                  </div>
                </section>
              ) : null}
            </>
          )}
        </>
      )}
    </DashShell>
  );
}
