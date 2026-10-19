"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";

import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Bar, Empty, ErrorNote, INVOICE_TONE, Icon, Kpi, LoadingCards, Money, PageHead, StatusPill } from "@components/ui/kit";
import { useToast } from "@components/ui/overlay";
import { dayDateFa, fa, pct, timeFa } from "@lib/fa";
import { downloadApiFile } from "@lib/download";
import { useAction, useApi } from "@lib/useApi";
import { PAYMENT_METHOD_LABELS, type InvoiceItem, type PaymentMethod } from "@models/index";
import { useAppSelector } from "@store/index";

const OPEN = new Set(["Issued", "PartiallyPaid", "Overdue"]);

function methodFa(m: string) {
  return PAYMENT_METHOD_LABELS[m as Exclude<PaymentMethod, "OnlineGateway">] ?? (m === "OnlineGateway" ? "درگاه آنلاین" : m);
}

export default function StudentInvoicesPage() {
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
    const r = await run<{ sandboxPath: string }>(`Invoices/mine/${inv.id}/gateway/start`, "POST", {});
    if (r.ok && r.data?.sandboxPath) router.push(r.data.sandboxPath);
  }
  async function download(path: string, name: string, key: string) {
    setDownloading(key);
    const ok = await downloadApiFile(path, name);
    setDownloading(null);
    if (!ok) toast("دانلود ممکن نشد. دوباره تلاش کنید.", true);
  }

  return (
    <DashShell title="فاکتورها">
      <PageHead title="فاکتورهای من" sub="شهریه و پرداخت‌های ترم‌های شما" />
      {!isStudent && role ? (
        <Empty icon="receipt" title="این صفحه برای زبان‌آموزان است" text="فاکتورهای زبان‌آموزان را از بخش بدهکاران یا ثبت‌نام کلاس ببینید." />
      ) : isLoading ? (
        <LoadingCards n={3} />
      ) : error ? (
        <ErrorNote onRetry={() => void refetch()} />
      ) : rows.length === 0 ? (
        <Empty icon="receipt" title="فاکتوری ثبت نشده است" text="پس از ثبت‌نام در کلاس، فاکتور شهریه اینجا نمایش داده می‌شود." />
      ) : (
        <>
          <div className="g" style={{ ["--c" as string]: 3, ["--ct" as string]: 3, ["--cm" as string]: 1 }}>
            <Kpi label="مانده بدهی" value={<Money amount={remaining} currency={currency} />} delta={nextDue ? `سررسید بعدی ${dayDateFa(nextDue.dueDate)}` : "بدهی ندارید"} icon="alert" tone={remaining ? "warn" : "ok"} />
            <Kpi label="پرداخت‌شده" value={<Money amount={paid} currency={currency} />} delta={`${fa(payments)} پرداخت`} icon="checkC" tone="ok" />
            <Kpi label="فاکتورهای باز" value={fa(open.length)} delta={open.map((i) => i.classTitle).filter(Boolean).slice(0, 2).join("، ") || undefined} icon="receipt" tone="navy" />
          </div>

          <DataTable
            rows={rows}
            rowKey={(i) => i.id}
            columns={[
              { header: "فاکتور", cell: (i) => <b className="num ltr">INV-{fa(i.id)}</b> },
              { header: "کلاس", cell: (i) => i.classTitle ?? "—" },
              { header: "سررسید", cell: (i) => dayDateFa(i.dueDate) },
              { header: "مبلغ", end: true, cell: (i) => <Money amount={i.netAmount} currency={i.currency} /> },
              {
                header: "پرداخت",
                cell: (i) => {
                  const p = i.netAmount ? Math.round(((i.paidAmount ?? 0) / i.netAmount) * 100) : 100;
                  return (
                    <div className="row gap-s" style={{ minWidth: 120 }}>
                      <Bar value={p} tone={p < 100 && String(i.status) === "Overdue" ? "bad" : ""} small />
                      <span className="xs mut num">{pct(p)}</span>
                    </div>
                  );
                },
              },
              { header: "وضعیت", cell: (i) => <StatusPill map={INVOICE_TONE} status={String(i.status)} /> },
              {
                header: "",
                end: true,
                cell: (i) => (
                  <span className="row gap-xs wrap-r" style={{ justifyContent: "flex-end" }}>
                    {OPEN.has(String(i.status)) && policy?.onlineGatewayEnabled ? (
                      <button type="button" className="btn pri xs" disabled={busy} onClick={() => void pay(i)}>
                        پرداخت آنلاین
                      </button>
                    ) : null}
                    {(i.payments ?? []).map((p) => (
                      <button
                        key={p.id}
                        type="button"
                        className="btn ghost xs"
                        disabled={downloading === `r${p.id}`}
                        title={`${methodFa(String(p.method))} · ${dayDateFa(p.paidAt)} ${timeFa(p.paidAt)}${p.referenceCode ? ` · ${p.referenceCode}` : ""}`}
                        onClick={() => void download(`Invoices/mine/${i.id}/payments/${p.id}/receipt.pdf`, `receipt-${p.id}.pdf`, `r${p.id}`)}
                      >
                        <Icon name="receipt" size="s" />
                        رسید{(i.payments?.length ?? 0) > 1 ? ` ${dayDateFa(p.paidAt)}` : ""}
                      </button>
                    ))}
                    <button type="button" className="btn ghost xs ic" aria-label="دانلود PDF فاکتور" disabled={downloading === `i${i.id}`} onClick={() => void download(`Invoices/mine/${i.id}/invoice.pdf`, `invoice-${i.id}.pdf`, `i${i.id}`)}>
                      <Icon name="download" size="s" />
                    </button>
                  </span>
                ),
              },
            ]}
          />
          <div className="note navy">
            <Icon name="info" />
            <span className="sm">پرداخت حضوری یا کارت‌به‌کارت را پذیرش ثبت می‌کند و رسید همین‌جا نمایش داده می‌شود.</span>
          </div>
        </>
      )}
    </DashShell>
  );
}
