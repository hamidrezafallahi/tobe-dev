"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { Suspense, useState } from "react";

import { Icon, Logo, Money } from "@components/ui/kit";
import { fa } from "@lib/fa";
import { hasStaffAccess } from "@lib/utils";
import { useAction, useApi } from "@lib/useApi";
import type { InvoiceItem } from "@models/index";
import { useAppSelector } from "@store/index";

type Outcome = "" | "ok" | "no";

/** Local test gateway (no real PSP). Students verify their own payment; staff can verify any. */
function SandboxInner() {
  const role = useAppSelector((s) => s.auth.role);
  const isStudent = role === "Student";
  const staff = hasStaffAccess(role);
  const authority = useSearchParams().get("authority") ?? "";
  const { run, busy } = useAction();
  const [outcome, setOutcome] = useState<Outcome>("");
  const [invoice, setInvoice] = useState<InvoiceItem | null>(null);
  const { data: mine } = useApi<InvoiceItem[]>(isStudent ? "Invoices/mine" : null, { id: "invoices-mine" });
  const pending = (mine ?? []).find((i) => ["Issued", "PartiallyPaid", "Overdue"].includes(String(i.status)));
  const shown = invoice ?? pending ?? null;

  async function finish(success: boolean) {
    if (!authority) return;
    const r = await run<InvoiceItem>(isStudent ? "Invoices/mine/gateway/verify" : "Invoices/gateway/verify", "POST", { authority, success });
    if (r.ok) {
      if (r.data) setInvoice(r.data);
      setOutcome(success ? "ok" : "no");
    }
  }

  const back = isStudent ? "/dashboard/invoices" : "/dashboard/debtors";

  return (
    <div style={{ minHeight: "100dvh", background: "var(--paper)" }}>
      <div role="note" style={{ background: "var(--warn-1)", color: "var(--warn)", padding: "10px 16px", textAlign: "center", fontWeight: 600, fontSize: 13.5 }}>
        <Icon name="alert" size="s" /> درگاه آزمایشی محلی · بدون پرداخت واقعی · فقط برای تست
      </div>
      <main className="col gap-l" style={{ maxWidth: 520, margin: "0 auto", padding: "40px 16px" }}>
        <div className="row between wrap-r gap-s">
          <Logo sub="درگاه پرداخت" href={null} />
          <span className="xs mut ltr num">Authority: {authority || "—"}</span>
        </div>
        {!isStudent && !staff ? (
          <div className="card col gap-m" style={{ textAlign: "center" }}>
            <b className="h3">به این درگاه دسترسی ندارید</b>
            <Link className="btn sec" href="/dashboard">
              بازگشت
            </Link>
          </div>
        ) : !authority ? (
          <div className="card col gap-m" style={{ alignItems: "center", textAlign: "center" }}>
            <span className="ico l warn" style={{ width: 64, height: 64, borderRadius: "50%" }}>
              <Icon name="alert" size="l" />
            </span>
            <b className="h3">شناسهٔ پرداخت در نشانی نیست</b>
            <p className="sm mut">از صفحهٔ فاکتورها دوباره «پرداخت آنلاین» را بزنید.</p>
            <Link className="btn pri block" href={back}>
              بازگشت به فاکتورها
            </Link>
          </div>
        ) : outcome === "ok" ? (
          <div className="card col gap-m" style={{ alignItems: "center", textAlign: "center" }}>
            <span className="ico l ok" style={{ width: 64, height: 64, borderRadius: "50%" }}>
              <Icon name="check" size="l" />
            </span>
            <b className="h2">پرداخت با موفقیت ثبت شد</b>
            <p className="sm mut">
              {invoice ? `فاکتور INV-${fa(invoice.id)} به‌روز شد` : "فاکتور به‌روز شد"}؛ اگر شهریه کامل پرداخت شده باشد، ثبت‌نام فعال می‌شود.
            </p>
            <Link className="btn pri block" href={back}>
              بازگشت به فاکتورها
            </Link>
          </div>
        ) : outcome === "no" ? (
          <div className="card col gap-m" style={{ alignItems: "center", textAlign: "center" }}>
            <span className="ico l bad" style={{ width: 64, height: 64, borderRadius: "50%" }}>
              <Icon name="x" size="l" />
            </span>
            <b className="h2">پرداخت لغو شد</b>
            <p className="sm mut">فاکتور بدون تغییر ماند. می‌توانید از صفحهٔ فاکتورها دوباره تلاش کنید.</p>
            <Link className="btn pri block" href={back}>
              فاکتورها
            </Link>
          </div>
        ) : (
          <div className="card col gap-l" style={{ boxShadow: "var(--sh-l)" }}>
            {shown ? (
              <div className="col gap-xs" style={{ alignItems: "center", textAlign: "center" }}>
                <span className="xs mut">مبلغ قابل پرداخت</span>
                <b className="h-xl" style={{ fontSize: 34 }}>
                  <Money amount={shown.remainingAmount ?? shown.netAmount} currency={shown.currency} />
                </b>
              </div>
            ) : null}
            <dl className="kv">
              <dt>پذیرنده</dt>
              <dd>کالج زبان tobe</dd>
              {shown ? (
                <>
                  <dt>فاکتور</dt>
                  <dd className="ltr num" style={{ textAlign: "left" }}>
                    INV-{fa(shown.id)}
                  </dd>
                  {shown.classTitle ? (
                    <>
                      <dt>بابت</dt>
                      <dd>شهریهٔ {shown.classTitle}</dd>
                    </>
                  ) : null}
                </>
              ) : null}
            </dl>
            <div className="col gap-s">
              <button type="button" className="btn pri lg block" disabled={busy} onClick={() => void finish(true)}>
                پرداخت موفق
              </button>
              <button type="button" className="btn sec lg block" disabled={busy} onClick={() => void finish(false)}>
                لغو / ناموفق
              </button>
            </div>
          </div>
        )}
      </main>
    </div>
  );
}

export default function GatewaySandboxPage() {
  return (
    <Suspense fallback={null}>
      <SandboxInner />
    </Suspense>
  );
}
