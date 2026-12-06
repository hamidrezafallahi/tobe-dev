"use client";

import Link from "next/link";
import { useMemo, useState } from "react";

import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Av, Empty, ErrorNote, Field, Icon, Kpi, LoadingCards, Money, PageHead, Pill, SearchBox, Seg, Tabs } from "@components/ui/kit";
import { Modal, useToast } from "@components/ui/overlay";
import { toLatinDigits } from "@lib/fa";
import { useI18n } from "@lib/i18n/useI18n";
import { downloadApiFile } from "@lib/download";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import { PAYMENT_METHOD_KEYS, type InvoiceItem } from "@models/index";
import { useAppSelector } from "@store/index";

type View = "overdue" | "unpaid";
type Inv = InvoiceItem & { studentPhone?: string | null };
type Pay = { inv: Inv; amount: string; method: string; ref: string };

const remainingOf = (i: InvoiceItem) => i.remainingAmount ?? i.netAmount - (i.paidAmount ?? 0);
function daysOverdue(i: InvoiceItem) {
  const due = new Date(`${i.dueDate.slice(0, 10)}T23:59:59`);
  return Math.max(0, Math.floor((Date.now() - due.getTime()) / 86_400_000));
}

/** Chase overdue invoices and record payments (partial allowed; payments are never deleted). */
export default function DashboardDebtorsPage() {
  const { t, num, grp, millions, currencyLabel, fmtDayDate } = useI18n();
  const role = useAppSelector((s) => s.auth.role);
  const toast = useToast();
  const staff = hasStaffAccess(role);
  const { data, isLoading, error, refetch } = useApi<Inv[]>(staff ? "Invoices?unpaid=true" : null, { id: "debtors-unpaid" });
  const { run, busy } = useAction();
  const [view, setView] = useState<View>("overdue");
  const [q, setQ] = useState("");
  const [pay, setPay] = useState<Pay | null>(null);

  const open = useMemo(() => (data ?? []).filter((i) => remainingOf(i) > 0 && String(i.status) !== "Void"), [data]);
  const overdue = open.filter((i) => String(i.status) === "Overdue" || daysOverdue(i) > 0);
  const list = (view === "overdue" ? overdue : open)
    .filter((i) => {
      const term = toLatinDigits(q.trim()).toLowerCase();
      return !term || i.studentName.toLowerCase().includes(term) || i.studentEmail.toLowerCase().includes(term) || (i.studentPhone ?? "").includes(term) || (i.classTitle ?? "").toLowerCase().includes(term);
    })
    .sort((a, b) => daysOverdue(b) - daysOverdue(a) || remainingOf(b) - remainingOf(a));
  const cur = open[0]?.currency ?? "IRR";
  const total = open.reduce((n, i) => n + remainingOf(i), 0);
  const overdueSum = overdue.reduce((n, i) => n + remainingOf(i), 0);
  const debtors = new Set(open.map((i) => i.studentUserId)).size;
  const late14 = new Set(overdue.filter((i) => daysOverdue(i) > 14).map((i) => i.studentUserId)).size;

  async function record() {
    if (!pay) return;
    const amount = Number(toLatinDigits(pay.amount).replace(/[^\d]/g, ""));
    if (!amount) return toast(t("billing.enterAmount"), true);
    const r = await run(`Invoices/${pay.inv.id}/payments`, "POST", { amount, method: pay.method, referenceCode: pay.ref.trim() || null }, t("debtors.paymentRecorded"));
    if (r.ok) {
      setPay(null);
      void refetch();
    }
  }
  function exportCsv() {
    const head = ["InvoiceId", "Student", "Email", "Phone", "Class", "DueDate", "DaysOverdue", "Remaining", "Currency"];
    const esc = (v: string | number) => (/[",\n]/.test(String(v)) ? `"${String(v).replace(/"/g, '""')}"` : String(v));
    const lines = [head.join(","), ...list.map((i) => [i.id, i.studentName, i.studentEmail, i.studentPhone ?? "", i.classTitle ?? "", i.dueDate.slice(0, 10), daysOverdue(i), remainingOf(i), i.currency].map(esc).join(","))];
    const blob = new Blob(["﻿" + lines.join("\n")], { type: "text/csv;charset=utf-8" });
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url;
    a.download = `debtors-${view}.csv`;
    a.click();
    URL.revokeObjectURL(url);
  }

  return (
    <DashShell title={t("debtors.shellTitle")}>
      <PageHead
        title={t("debtors.title")}
        actions={
          <button type="button" className="btn sec" disabled={!list.length} onClick={exportCsv}>
            <Icon name="download" size="s" />
            {t("debtors.csv")}
          </button>
        }
      />
      {!staff ? (
        <Empty icon="lock" title={t("debtors.staffOnly")} />
      ) : isLoading ? (
        <LoadingCards n={3} />
      ) : error ? (
        <ErrorNote text={error} onRetry={() => void refetch()} />
      ) : (
        <>
          <div className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-3">
            <Kpi label={t("debtors.total")} value={<Money amount={total} currency={cur} />} delta={t("debtors.openInvoices", { count: open.length })} icon="receipt" tone="navy" />
            <Kpi label={t("debtors.overdue")} value={t("debtors.overdueValue", { value: millions(overdueSum) })} delta={t("debtors.overdueDelta", { count: overdue.length, currency: currencyLabel(cur) })} deltaTone={overdue.length ? "dn" : undefined} icon="alert" tone="bad" />
            <Kpi
              label={t("debtors.debtors")}
              value={
                <>
                  {num(debtors)} <small>{t("debtors.people")}</small>
                </>
              }
              delta={late14 ? t("debtors.late14", { count: late14 }) : t("debtors.noneLate14")}
              icon="users"
              tone="warn"
            />
          </div>
          <div className="flex items-center justify-between flex-wrap gap-2">
            <Tabs<View>
              items={[
                { value: "overdue", label: t("debtors.tabOverdue"), count: overdue.length },
                { value: "unpaid", label: t("debtors.tabUnpaid"), count: open.length },
              ]}
              value={view}
              onChange={setView}
              label={t("debtors.viewLabel")}
            />
          </div>
          <div className="toolbar">
            <SearchBox value={q} onChange={setQ} placeholder={t("debtors.search")} className="search" />
          </div>
          <DataTable
            rows={list}
            rowKey={(i) => i.id}
            empty={<Empty icon="checkC" title={view === "overdue" ? t("debtors.noneOverdue") : t("debtors.noneUnpaid")} />}
            columns={[
              {
                header: t("debtors.colStudent"),
                cell: (i) => (
                  <span className="flex items-center gap-2">
                    <Av name={i.studentName} size="s" />
                    <span className="flex flex-col gap-3" style={{ gap: 0 }}>
                      <b className="sm">{i.studentName}</b>
                      <span className="xs mut tabular-nums ltr" style={{ userSelect: "all", textAlign: "start" }}>
                        {i.studentPhone || i.studentEmail}
                      </span>
                    </span>
                  </span>
                ),
              },
              {
                header: t("debtors.colClass"),
                cell: (i) =>
                  i.classId ? (
                    <Link className="xs lnk" href={`/dashboard/classes/${i.classId}/enrollments`}>
                      {i.classTitle}
                    </Link>
                  ) : (
                    <span className="xs mut">—</span>
                  ),
              },
              { header: t("debtors.colInvoice"), cell: (i) => <span className="xs tabular-nums ltr">INV-{num(i.id)}</span> },
              {
                header: t("debtors.colDue"),
                cell: (i) => {
                  const d = daysOverdue(i);
                  return d ? <Pill tone={d > 14 ? "bad" : "warn"}>{t("debtors.daysPast", { count: d })}</Pill> : <Pill tone="out">{t("debtors.dueOn", { date: fmtDayDate(i.dueDate) })}</Pill>;
                },
              },
              { header: t("debtors.colRemaining"), end: true, cell: (i) => <b className="tabular-nums">{grp(remainingOf(i))}</b> },
              {
                header: "",
                end: true,
                cell: (i) => (
                  <span className="flex items-center gap-1" style={{ justifyContent: "flex-end" }}>
                    <button type="button" className="btn pri xs" onClick={() => setPay({ inv: i, amount: String(remainingOf(i)), method: "Card", ref: "" })}>
                      {t("debtors.record")}
                    </button>
                    <button type="button" className="btn ghost xs ic" aria-label={t("debtors.invoicePdf")} onClick={() => void downloadApiFile(`Invoices/${i.id}/invoice.pdf`, `invoice-${i.id}.pdf`).then((ok) => !ok && toast(t("billing.downloadFailed"), true))}>
                      <Icon name="download" size="s" />
                    </button>
                  </span>
                ),
              },
            ]}
          />
        </>
      )}

      <Modal
        open={pay !== null}
        onClose={() => setPay(null)}
        title={t("debtors.record")}
        footer={
          <>
            <button type="button" className="btn sec min-w-0 flex-1" onClick={() => setPay(null)}>
              {t("common.cancel")}
            </button>
            <button type="button" className="btn pri min-w-0 flex-1" disabled={busy} onClick={() => void record()}>
              {t("debtors.record")}
            </button>
          </>
        }
      >
        {pay ? (
          <div className="flex flex-col gap-4">
            <div className="well flex items-center justify-between sm flex-wrap gap-2">
              <span>
                {pay.inv.studentName} · INV-{num(pay.inv.id)}
              </span>
              <b>
                {t("debtors.remaining")} <Money amount={remainingOf(pay.inv)} currency={pay.inv.currency} />
              </b>
            </div>
            <Field label={t("debtors.amount")} hint={t("debtors.amountHint", { amount: grp(Number(toLatinDigits(pay.amount).replace(/[^\d]/g, "")) || 0), currency: currencyLabel(pay.inv.currency) })}>
              <input className="inp tabular-nums ltr" inputMode="numeric" value={pay.amount} onChange={(e) => setPay({ ...pay, amount: e.target.value })} autoFocus />
            </Field>
            <div className="flex flex-col gap-2">
              <span className="lbl">{t("debtors.method")}</span>
              <Seg<string> items={Object.entries(PAYMENT_METHOD_KEYS).map(([value, label]) => ({ value, label: t(label) }))} value={pay.method} onChange={(v) => setPay({ ...pay, method: v })} label={t("debtors.methodLabel")} stretch />
            </div>
            <Field label={t("debtors.ref")} optional>
              <input className="inp ltr" value={pay.ref} onChange={(e) => setPay({ ...pay, ref: e.target.value })} maxLength={100} />
            </Field>
            <p className="xs mut">{t("debtors.receiverNote")}</p>
          </div>
        ) : null}
      </Modal>
    </DashShell>
  );
}
