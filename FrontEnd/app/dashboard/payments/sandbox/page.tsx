"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { Suspense, useState } from "react";

import { Icon, Logo, Money } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";
import { hasStaffAccess } from "@lib/utils";
import { useAction, useApi } from "@lib/useApi";
import type { InvoiceItem } from "@models/index";
import { useAppSelector } from "@store/index";

type Outcome = "" | "ok" | "no";

/** Local test gateway (no real PSP). Students verify their own payment; staff can verify any. */
function SandboxInner() {
  const { t, num } = useI18n();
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
        <Icon name="alert" size="s" /> {t("sandbox.banner")}
      </div>
      <main className="flex flex-col gap-6" style={{ maxWidth: 520, margin: "0 auto", padding: "40px 16px" }}>
        <div className="flex items-center justify-between flex-wrap gap-2">
          <Logo sub={t("sandbox.gateway")} href={null} />
          <span className="xs mut ltr tabular-nums">Authority: {authority || "—"}</span>
        </div>
        {!isStudent && !staff ? (
          <div className="card flex flex-col gap-4" style={{ textAlign: "center" }}>
            <b className="h3">{t("sandbox.noAccess")}</b>
            <Link className="btn sec" href="/dashboard">
              {t("sandbox.back")}
            </Link>
          </div>
        ) : !authority ? (
          <div className="card flex flex-col gap-4" style={{ alignItems: "center", textAlign: "center" }}>
            <span className="ico l warn" style={{ width: 64, height: 64, borderRadius: "50%" }}>
              <Icon name="alert" size="l" />
            </span>
            <b className="h3">{t("sandbox.noAuthorityT")}</b>
            <p className="sm mut">{t("sandbox.noAuthorityS")}</p>
            <Link className="btn pri block" href={back}>
              {t("sandbox.backToInvoices")}
            </Link>
          </div>
        ) : outcome === "ok" ? (
          <div className="card flex flex-col gap-4" style={{ alignItems: "center", textAlign: "center" }}>
            <span className="ico l ok" style={{ width: 64, height: 64, borderRadius: "50%" }}>
              <Icon name="check" size="l" />
            </span>
            <b className="h2">{t("sandbox.successT")}</b>
            <p className="sm mut">
              {invoice ? t("sandbox.invoiceUpdated", { id: invoice.id }) : t("sandbox.updated")}
              {t("sandbox.successTail")}
            </p>
            <Link className="btn pri block" href={back}>
              {t("sandbox.backToInvoices")}
            </Link>
          </div>
        ) : outcome === "no" ? (
          <div className="card flex flex-col gap-4" style={{ alignItems: "center", textAlign: "center" }}>
            <span className="ico l bad" style={{ width: 64, height: 64, borderRadius: "50%" }}>
              <Icon name="x" size="l" />
            </span>
            <b className="h2">{t("sandbox.cancelledT")}</b>
            <p className="sm mut">{t("sandbox.cancelledS")}</p>
            <Link className="btn pri block" href={back}>
              {t("sandbox.invoices")}
            </Link>
          </div>
        ) : (
          <div className="card flex flex-col gap-6" style={{ boxShadow: "var(--sh-l)" }}>
            {shown ? (
              <div className="flex flex-col gap-1" style={{ alignItems: "center", textAlign: "center" }}>
                <span className="xs mut">{t("sandbox.payable")}</span>
                <b className="h-xl" style={{ fontSize: 34 }}>
                  <Money amount={shown.remainingAmount ?? shown.netAmount} currency={shown.currency} />
                </b>
              </div>
            ) : null}
            <dl className="kv">
              <dt>{t("sandbox.merchant")}</dt>
              <dd>{t("sandbox.merchantName")}</dd>
              {shown ? (
                <>
                  <dt>{t("sandbox.invoice")}</dt>
                  <dd className="ltr tabular-nums" style={{ textAlign: "left" }}>
                    INV-{num(shown.id)}
                  </dd>
                  {shown.classTitle ? (
                    <>
                      <dt>{t("sandbox.for")}</dt>
                      <dd>{t("sandbox.tuitionFor", { title: shown.classTitle })}</dd>
                    </>
                  ) : null}
                </>
              ) : null}
            </dl>
            <div className="flex flex-col gap-2">
              <button type="button" className="btn pri lg block" disabled={busy} onClick={() => void finish(true)}>
                {t("sandbox.succeed")}
              </button>
              <button type="button" className="btn sec lg block" disabled={busy} onClick={() => void finish(false)}>
                {t("sandbox.fail")}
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
