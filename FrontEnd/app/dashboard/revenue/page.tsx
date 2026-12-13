"use client";

import { useEffect, useMemo, useState } from "react";

import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Bar, ColsChart, Empty, ErrorNote, Field, Icon, Kpi, LoadingCards, PageHead } from "@components/ui/kit";
import { DateField } from "@components/ui/DateTime";
import { useI18n } from "@lib/i18n/useI18n";
import { useApi } from "@lib/useApi";
import { hasDirectorAccess } from "@lib/utils";
import { PAYMENT_METHOD_KEYS, type TermRevenueReport } from "@models/index";
import { useAppSelector } from "@store/index";

type Term = { id: number; name: string; startDate: string; endDate: string; status: string };

/** Director: invoiced vs collected vs outstanding for a term; discounts and credit notes shown apart from income. */
export default function DashboardRevenuePage() {
  const { t, pct, millions, currencyLabel } = useI18n();
  const M = (n?: number | null) => millions(n ?? 0);
  const role = useAppSelector((s) => s.auth.role);
  const canView = hasDirectorAccess(role);
  const terms = useApi<Term[]>(canView ? "Terms" : null, { id: "terms" });
  const termList = useMemo(() => [...(terms.data ?? [])].sort((a, b) => b.startDate.localeCompare(a.startDate)), [terms.data]);
  const [termId, setTermId] = useState("");
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  useEffect(() => {
    if (!termId && termList.length) {
      const term = termList.find((x) => x.status === "Open") ?? termList[0];
      setTermId(String(term.id));
      setFrom(term.startDate.slice(0, 10));
      setTo(term.endDate.slice(0, 10));
    }
  }, [termList, termId]);
  const url = termId ? `Invoices/revenue?termId=${termId}${from ? `&from=${from}` : ""}${to ? `&to=${to}` : ""}` : null;
  const { currentData: r, isLoading, isFetching, error, refetch } = useApi<TermRevenueReport>(canView ? url : null, { id: `revenue-${termId}-${from}-${to}`, fresh: true });
  const cur = currencyLabel(r?.currency);
  const programs = r?.byProgram ?? [];
  const label = (p: (typeof programs)[number]) => p.programId == null ? t("revenue.unassignedProgram") : p.programName ?? `#${p.programId}`;
  const max = Math.max(1, ...programs.map((c) => (c.collected + c.outstanding) / 1_000_000));

  function pickTerm(id: string) {
    setTermId(id);
    const term = termList.find((x) => String(x.id) === id);
    if (term) {
      setFrom(term.startDate.slice(0, 10));
      setTo(term.endDate.slice(0, 10));
    }
  }
  function exportCsv() {
    if (!r) return;
    const rows = [["Program ID", "Program", "Invoiced", "Collected", "Outstanding", "Invoices"], ...programs.map((c) => [c.programId ?? "", label(c), c.invoiced, c.collected, c.outstanding, c.invoiceCount])];
    const blob = new Blob(["﻿" + rows.map((x) => x.map((v) => (/[",\n]/.test(String(v)) ? `"${String(v).replace(/"/g, '""')}"` : String(v))).join(",")).join("\n")], { type: "text/csv;charset=utf-8" });
    const a = document.createElement("a");
    a.href = URL.createObjectURL(blob);
    a.download = `revenue-${r.termCode}.csv`;
    a.click();
    URL.revokeObjectURL(a.href);
  }

  return (
    <DashShell title={t("revenue.title")}>
      <PageHead
        title={t("revenue.title")}
        sub={r ? t("revenue.sub", { term: r.termName, currency: cur }) : t("revenue.subDefault")}
        actions={
          <>
            <label className="inpw" style={{ minWidth: 200 }}>
              <span className="sr-only">{t("revenue.term")}</span>
              <select data-testid="revenue-term" className="inp" value={termId} onChange={(e) => pickTerm(e.target.value)}>
                {termList.map((x) => (
                  <option key={x.id} value={x.id}>
                    {x.name}
                  </option>
                ))}
              </select>
            </label>
            <button type="button" data-testid="revenue-export" className="btn sec" disabled={isFetching || Boolean(error) || !programs.length} onClick={exportCsv}>
              <Icon name="download" size="s" />
              CSV
            </button>
          </>
        }
      />
      {!canView ? (
        <Empty icon="lock" title={t("revenue.directorOnly")} />
      ) : (
        <>
          <div className="flex items-center flex-wrap gap-2" style={{ alignItems: "flex-end" }}>
            <Field label={t("revenue.from")}>
              <DateField value={from} onChange={setFrom} style={{ height: 40, width: 160 }} />
            </Field>
            <Field label={t("revenue.to")}>
              <DateField value={to} onChange={setTo} style={{ height: 40, width: 160 }} />
            </Field>
          </div>
          {isLoading || isFetching || terms.isLoading ? (
            <LoadingCards n={3} />
          ) : error ? (
            <ErrorNote text={error} onRetry={() => void refetch()} />
          ) : !r ? (
            <Empty icon="trend" title={t("revenue.noTerm")} />
          ) : (
            <>
              <div className="grid grid-cols-2 gap-3 sm:gap-5 desktop:grid-cols-4">
                <Kpi label={t("revenue.invoiced")} value={M(r.invoicedTotal)} delta={t("revenue.invoicedDelta", { currency: cur, count: r.invoiceCount ?? 0 })} icon="receipt" />
                <Kpi label={t("revenue.collected")} value={M(r.paidTotal)} delta={t("revenue.payments", { count: r.paymentCount })} deltaTone="up" icon="checkC" tone="ok" />
                <Kpi label={t("revenue.remaining")} value={M(r.outstandingTotal)} delta={t("revenue.overdue", { value: M(r.overdueTotal) })} icon="alert" tone="warn" />
                <Kpi label={t("revenue.discounts")} value={M((r.discountTotal ?? 0) + r.creditNoteTotal)} delta={t("revenue.discountsDelta", { discounts: r.discountCount ?? 0, credits: r.creditNoteCount })} icon="receipt" tone="navy" />
              </div>

              <p className="xs mut">{t("revenue.periodNote")}</p>
              {r.byProgram == null ? <ErrorNote text={t("revenue.programDataUnavailable")} onRetry={() => void refetch()} /> : null}
              {programs.length ? (
                <section className="card flex flex-col gap-4">
                  <div className="flex items-center gap-3 justify-between flex-wrap">
                    <b className="h3">{t("revenue.byProgram")}</b>
                    <span className="flex items-center gap-4 xs mut">
                      <span className="flex items-center gap-1">
                        <i style={{ width: 12, height: 12, borderRadius: 3, background: "var(--teal)" }} />
                        {t("revenue.collectedLegend")}
                      </span>
                      <span className="flex items-center gap-1">
                        <i style={{ width: 12, height: 12, borderRadius: 3, background: "var(--line)" }} />
                        {t("revenue.remainingLegend")}
                      </span>
                    </span>
                  </div>
                  <ColsChart
                    series={programs.map((c) => ({ label: label(c), value: Math.round(c.collected / 100_000) / 10, value2: Math.round(c.outstanding / 100_000) / 10 }))}
                    max={Math.ceil(max)}
                    height={200}
                    ticks={[0, Math.ceil(max / 2), Math.ceil(max)]}
                    label={t("revenue.chartLabel")}
                  />
                </section>
              ) : null}

              <DataTable
                rows={programs}
                rowKey={(c) => c.programId ?? "unassigned"}
                empty={<p className="sm mut">{t("revenue.noInvoices")}</p>}
                columns={[
                  { header: t("revenue.colProgram"), cell: (c) => <b data-testid={`revenue-program-${c.programId ?? "unassigned"}`} className="sm">{label(c)}</b> },
                  { header: t("revenue.invoiced"), end: true, cell: (c) => <span className="tabular-nums">{M(c.invoiced)}</span> },
                  { header: t("revenue.collected"), end: true, cell: (c) => <span className="tabular-nums">{M(c.collected)}</span> },
                  { header: t("revenue.remaining"), end: true, cell: (c) => <span className="tabular-nums">{M(c.outstanding)}</span> },
                  {
                    header: t("revenue.colCollection"),
                    cell: (c) => {
                      const p = c.invoiced ? Math.round((c.collected / c.invoiced) * 100) : 0;
                      return (
                        <span className="flex items-center gap-2" style={{ minWidth: 110 }}>
                          <Bar value={p} tone={p < 50 ? "warn" : ""} small />
                          <span className="xs tabular-nums">{pct(p)}</span>
                        </span>
                      );
                    },
                  },
                ]}
              />

              {r.byMethod.length ? (
                <section className="card flex flex-col gap-2" style={{ maxWidth: 520 }}>
                  <b className="h4">{t("revenue.byMethod")}</b>
                  {r.byMethod.map((m) => (
                    <div key={m.method} className="flex items-center gap-3 justify-between sm">
                      <span>
                        {t("revenue.methodLine", {
                          method: m.method in PAYMENT_METHOD_KEYS ? t(PAYMENT_METHOD_KEYS[m.method as keyof typeof PAYMENT_METHOD_KEYS]) : m.method === "OnlineGateway" ? t("billing.gatewayMethod") : m.method,
                          count: m.count,
                        })}
                      </span>
                      <b className="tabular-nums">{M(m.amount)}</b>
                    </div>
                  ))}
                  <div className="m-0 h-px border-0 bg-(--line-2)" />
                  <div className="flex items-center gap-3 justify-between sm">
                    <span>{t("revenue.net")}</span>
                    <b className="tabular-nums">{M(r.netTotal)}</b>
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
