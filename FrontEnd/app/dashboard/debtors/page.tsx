"use client";

import Link from "next/link";
import { useMemo, useState } from "react";

import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Av, Empty, ErrorNote, Field, Icon, Kpi, LoadingCards, Money, PageHead, Pill, SearchBox, Seg, Tabs } from "@components/ui/kit";
import { Modal, useToast } from "@components/ui/overlay";
import { currencyLabel, dayDateFa, fa, grp, millions, toLatinDigits } from "@lib/fa";
import { downloadApiFile } from "@lib/download";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import { PAYMENT_METHOD_LABELS, type InvoiceItem } from "@models/index";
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
      const t = toLatinDigits(q.trim()).toLowerCase();
      return !t || i.studentName.toLowerCase().includes(t) || i.studentEmail.toLowerCase().includes(t) || (i.studentPhone ?? "").includes(t) || (i.classTitle ?? "").toLowerCase().includes(t);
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
    if (!amount) return toast("مبلغ را وارد کنید.", true);
    const r = await run(`Invoices/${pay.inv.id}/payments`, "POST", { amount, method: pay.method, referenceCode: pay.ref.trim() || null }, "پرداخت ثبت شد؛ رسید صادر شد.");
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
    <DashShell title="بدهکاران">
      <PageHead
        title="بدهکاران و معوقه"
        actions={
          <button type="button" className="btn sec" disabled={!list.length} onClick={exportCsv}>
            <Icon name="download" size="s" />
            خروجی CSV
          </button>
        }
      />
      {!staff ? (
        <Empty icon="lock" title="این بخش برای پذیرش و مدیر است" />
      ) : isLoading ? (
        <LoadingCards n={3} />
      ) : error ? (
        <ErrorNote onRetry={() => void refetch()} />
      ) : (
        <>
          <div className="g" style={{ ["--c" as string]: 3, ["--ct" as string]: 3, ["--cm" as string]: 1 }}>
            <Kpi label="کل مانده" value={<Money amount={total} currency={cur} />} delta={`${fa(open.length)} فاکتور باز`} icon="receipt" tone="navy" />
            <Kpi label="معوق (سررسید گذشته)" value={`${millions(overdueSum)} م`} delta={`${fa(overdue.length)} فاکتور · میلیون ${currencyLabel(cur)}`} deltaTone={overdue.length ? "dn" : undefined} icon="alert" tone="bad" />
            <Kpi
              label="بدهکاران"
              value={
                <>
                  {fa(debtors)} <small>نفر</small>
                </>
              }
              delta={late14 ? `${fa(late14)} نفر بیش از ۱۴ روز` : "کسی بیش از ۱۴ روز معوق نیست"}
              icon="users"
              tone="warn"
            />
          </div>
          <div className="row between wrap-r gap-s">
            <Tabs<View>
              items={[
                { value: "overdue", label: "معوق", count: overdue.length },
                { value: "unpaid", label: "همهٔ پرداخت‌نشده‌ها", count: open.length },
              ]}
              value={view}
              onChange={setView}
              label="نمای بدهکاران"
            />
          </div>
          <div className="toolbar">
            <SearchBox value={q} onChange={setQ} placeholder="نام، ایمیل، تلفن یا کلاس" className="search" />
          </div>
          <DataTable
            rows={list}
            rowKey={(i) => i.id}
            empty={<Empty icon="checkC" title={view === "overdue" ? "فاکتور معوقی نیست" : "فاکتور پرداخت‌نشده‌ای نیست"} />}
            columns={[
              {
                header: "زبان‌آموز",
                cell: (i) => (
                  <span className="row gap-s">
                    <Av name={i.studentName} size="s" />
                    <span className="col" style={{ gap: 0 }}>
                      <b className="sm">{i.studentName}</b>
                      <span className="xs mut num ltr" style={{ userSelect: "all", textAlign: "start" }}>
                        {i.studentPhone || i.studentEmail}
                      </span>
                    </span>
                  </span>
                ),
              },
              {
                header: "کلاس",
                cell: (i) =>
                  i.classId ? (
                    <Link className="xs lnk" href={`/dashboard/classes/${i.classId}/enrollments`}>
                      {i.classTitle}
                    </Link>
                  ) : (
                    <span className="xs mut">—</span>
                  ),
              },
              { header: "فاکتور", cell: (i) => <span className="xs num ltr">INV-{fa(i.id)}</span> },
              {
                header: "سررسید",
                cell: (i) => {
                  const d = daysOverdue(i);
                  return d ? <Pill tone={d > 14 ? "bad" : "warn"}>{fa(d)} روز گذشته</Pill> : <Pill tone="out">سررسید {dayDateFa(i.dueDate)}</Pill>;
                },
              },
              { header: "مانده", end: true, cell: (i) => <b className="num">{grp(remainingOf(i))}</b> },
              {
                header: "",
                end: true,
                cell: (i) => (
                  <span className="row gap-xs" style={{ justifyContent: "flex-end" }}>
                    <button type="button" className="btn pri xs" onClick={() => setPay({ inv: i, amount: String(remainingOf(i)), method: "Card", ref: "" })}>
                      ثبت پرداخت
                    </button>
                    <button type="button" className="btn ghost xs ic" aria-label="PDF فاکتور" onClick={() => void downloadApiFile(`Invoices/${i.id}/invoice.pdf`, `invoice-${i.id}.pdf`).then((ok) => !ok && toast("دانلود ممکن نشد.", true))}>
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
        title="ثبت پرداخت"
        footer={
          <>
            <button type="button" className="btn sec grow" onClick={() => setPay(null)}>
              انصراف
            </button>
            <button type="button" className="btn pri grow" disabled={busy} onClick={() => void record()}>
              ثبت پرداخت
            </button>
          </>
        }
      >
        {pay ? (
          <div className="col gap-m">
            <div className="well row between sm wrap-r gap-s">
              <span>
                {pay.inv.studentName} · INV-{fa(pay.inv.id)}
              </span>
              <b>
                مانده <Money amount={remainingOf(pay.inv)} currency={pay.inv.currency} />
              </b>
            </div>
            <Field label="مبلغ پرداخت" hint={`پرداخت جزئی مجاز است · ${grp(Number(toLatinDigits(pay.amount).replace(/[^\d]/g, "")) || 0)} ${currencyLabel(pay.inv.currency)}`}>
              <input className="inp num ltr" inputMode="numeric" value={pay.amount} onChange={(e) => setPay({ ...pay, amount: e.target.value })} autoFocus />
            </Field>
            <div className="col gap-s">
              <span className="lbl">روش</span>
              <Seg<string> items={Object.entries(PAYMENT_METHOD_LABELS).map(([value, label]) => ({ value, label }))} value={pay.method} onChange={(v) => setPay({ ...pay, method: v })} label="روش پرداخت" stretch />
            </div>
            <Field label="کد پیگیری" optional>
              <input className="inp ltr" value={pay.ref} onChange={(e) => setPay({ ...pay, ref: e.target.value })} maxLength={100} />
            </Field>
            <p className="xs mut">دریافت‌کننده شما ثبت می‌شوید. پرداخت ثبت‌شده حذف نمی‌شود؛ اشتباه را با باطل کردن فاکتور و سند بستانکار اصلاح کنید.</p>
          </div>
        ) : null}
      </Modal>
    </DashShell>
  );
}
