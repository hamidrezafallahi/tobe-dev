"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";

import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Bar, Empty, ErrorNote, INVOICE_TONE, Icon, Kpi, LoadingCards, Money, PageHead, StatusPill } from "@components/ui/kit";
import { useToast } from "@components/ui/overlay";
import { downloadApiFile } from "@lib/download";
import { errorText } from "@lib/errors";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import { PAYMENT_METHOD_KEYS, type InvoiceItem, type PaymentMethod } from "@models/index";
import { useAppSelector } from "@store/index";

const OPEN = new Set(["Issued", "PartiallyPaid", "Overdue"]);

export default function StudentInvoicesPage() {
  const { t, num, pct, fmtDayDate, fmtTime } = useI18n();
  const methodFa = (m: string) => {
    const key = PAYMENT_METHOD_KEYS[m as Exclude<PaymentMethod, "OnlineGateway">];
    return key ? t(key) : m === "OnlineGateway" ? t("billing.gatewayMethod") : m;
  };
  const router = useRouter();
  const toast = useToast();
  const role = useAppSelector((s) => s.auth.role);
  const isStudent = role === "Student";
  const { data, isLoading, error, refetch } = useApi<InvoiceItem[]>(isStudent ? "Invoices/mine" : null, { id: "invoices-mine" });
  const { data: policy } = useApi<{ onlineGatewayEnabled: boolean }>(isStudent ? "Invoices/mine/policy" : null, { id: "billing-policy-mine" });
  const { run, busy } = useAction();
  const [downloading, setDownloading] = useState<string | null>(null);

  const rows = [...(data ?? [])].sort((a, b) => b.issueDate.localeCompare(a.issueDate));
  const open = rows.filter((i) => OPEN.has(String(i.status)));
  const remaining = open.reduce((sum, i) => sum + (i.remainingAmount ?? i.netAmount - (i.paidAmount ?? 0)), 0);
  const paid = rows.reduce((sum, i) => sum + (i.paidAmount ?? 0), 0);
  const payments = rows.reduce((n, i) => n + (i.payments?.length ?? 0), 0);
  const nextDue = open.sort((a, b) => a.dueDate.localeCompare(b.dueDate))[0];
  const currency = rows[0]?.currency;

  async function pay(inv: InvoiceItem) {
    const r = await run<{ paymentUrl: string }>(`Invoices/mine/${inv.id}/gateway/start`, "POST", {});
    if (r.ok && r.data?.paymentUrl) window.location.assign(r.data.paymentUrl);
  }
  async function download(path: string, name: string, key: string) {
    setDownloading(key);
    const failure = await downloadApiFile(path, name);
    setDownloading(null);
    if (failure) toast(errorText(failure), true);
  }

  return (
    <DashShell title={t("myInvoices.shellTitle")}>
      <PageHead title={t("myInvoices.title")} sub={t("myInvoices.sub")} />
      {!isStudent && role ? (
        <Empty icon="receipt" title={t("myInvoices.studentsOnlyT")} text={t("myInvoices.studentsOnlyS")} />
      ) : isLoading ? (
        <LoadingCards n={3} />
      ) : error ? (
        <ErrorNote text={error} onRetry={() => void refetch()} />
      ) : rows.length === 0 ? (
        <Empty icon="receipt" title={t("myInvoices.emptyT")} text={t("myInvoices.emptyS")} />
      ) : (
        <>
          <div className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-3">
            <Kpi label={t("myInvoices.remaining")} value={<Money amount={remaining} currency={currency} />} delta={nextDue ? t("myInvoices.nextDue", { date: fmtDayDate(nextDue.dueDate) }) : t("myInvoices.noDebt")} icon="alert" tone={remaining ? "warn" : "ok"} />
            <Kpi label={t("myInvoices.paid")} value={<Money amount={paid} currency={currency} />} delta={t("myInvoices.payments", { count: payments })} icon="checkC" tone="ok" />
            <Kpi label={t("myInvoices.open")} value={num(open.length)} delta={open.map((i) => i.classTitle).filter(Boolean).slice(0, 2).join(t("fmt.listSep")) || undefined} icon="receipt" tone="navy" />
          </div>

          <DataTable
            rows={rows}
            rowKey={(i) => i.id}
            columns={[
              { header: t("myInvoices.colInvoice"), cell: (i) => <b className="tabular-nums ltr">INV-{num(i.id)}</b> },
              { header: t("myInvoices.colClass"), cell: (i) => i.classTitle ?? "—" },
              { header: t("myInvoices.colDue"), cell: (i) => fmtDayDate(i.dueDate) },
              { header: t("myInvoices.colAmount"), end: true, cell: (i) => <Money amount={i.netAmount} currency={i.currency} /> },
              {
                header: t("myInvoices.colPaid"),
                cell: (i) => {
                  const p = i.netAmount ? Math.round(((i.paidAmount ?? 0) / i.netAmount) * 100) : 100;
                  return (
                    <div className="flex items-center gap-2" style={{ minWidth: 120 }}>
                      <Bar value={p} tone={p < 100 && String(i.status) === "Overdue" ? "bad" : ""} small />
                      <span className="xs mut tabular-nums">{pct(p)}</span>
                    </div>
                  );
                },
              },
              { header: t("myInvoices.colStatus"), cell: (i) => <StatusPill map={INVOICE_TONE} status={String(i.status)} /> },
              {
                header: "",
                end: true,
                cell: (i) => (
                  <span className="flex items-center gap-1 flex-wrap" style={{ justifyContent: "flex-end" }}>
                    {OPEN.has(String(i.status)) && policy?.onlineGatewayEnabled ? (
                      <button type="button" className="btn pri xs" disabled={busy} onClick={() => void pay(i)}>
                        {t("myInvoices.payOnline")}
                      </button>
                    ) : null}
                    {(i.payments ?? []).map((p) => (
                      <button
                        key={p.id}
                        type="button"
                        className="btn ghost xs"
                        disabled={downloading === `r${p.id}`}
                        title={`${methodFa(String(p.method))} · ${fmtDayDate(p.paidAt)} ${fmtTime(p.paidAt)}${p.referenceCode ? ` · ${p.referenceCode}` : ""}`}
                        onClick={() => void download(`Invoices/mine/${i.id}/payments/${p.id}/receipt.pdf`, `receipt-${p.id}.pdf`, `r${p.id}`)}
                      >
                        <Icon name="receipt" size="s" />
                        {t("myInvoices.receipt")}
                        {(i.payments?.length ?? 0) > 1 ? ` ${fmtDayDate(p.paidAt)}` : ""}
                      </button>
                    ))}
                    <button type="button" className="btn ghost xs ic" aria-label={t("myInvoices.downloadPdf")} disabled={downloading === `i${i.id}`} onClick={() => void download(`Invoices/mine/${i.id}/invoice.pdf`, `invoice-${i.id}.pdf`, `i${i.id}`)}>
                      <Icon name="download" size="s" />
                    </button>
                  </span>
                ),
              },
            ]}
          />
          <div className="note navy">
            <Icon name="info" />
            <span className="sm">{t("myInvoices.inPerson")}</span>
          </div>
        </>
      )}
    </DashShell>
  );
}
