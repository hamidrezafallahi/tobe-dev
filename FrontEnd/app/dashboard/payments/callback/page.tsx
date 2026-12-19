"use client";

import { Suspense, useState } from "react";
import { useSearchParams } from "next/navigation";
import Link from "next/link";
import { useAction } from "@lib/useApi";
import { useAppSelector } from "@store/index";
import { useI18n } from "@lib/i18n/useI18n";

function Callback() {
  const search = useSearchParams();
  const role = useAppSelector(s => s.auth.role);
  const { locale } = useI18n();
  const { run, busy } = useAction();
  const [verified, setVerified] = useState(false);
  const fa = locale === "fa";
  async function verify() {
    const paymentId = search.get("paymentId");
    if (!paymentId) return;
    const result = await run(role === "Student" ? "Invoices/mine/gateway/verify" : "Invoices/gateway/verify",
      "POST", { authority: paymentId, success: true });
    setVerified(result.ok);
  }
  return <main className="card s"><h1>{fa ? "بررسی پرداخت" : "Verify payment"}</h1>
    <p>{verified ? (fa ? "پرداخت تأیید شد." : "Payment verified.") :
      (fa ? "برای بررسی پرداخت، تأیید را بزنید." : "Confirm to check your payment with the provider.")}</p>
    <button className="btn pri" disabled={busy || verified} onClick={() => void verify()}>{fa ? "تأیید" : "Confirm"}</button>
    <Link href="/dashboard">{fa ? "داشبورد" : "Dashboard"}</Link>
  </main>;
}
export default function PaymentCallbackPage() { return <Suspense><Callback /></Suspense>; }
