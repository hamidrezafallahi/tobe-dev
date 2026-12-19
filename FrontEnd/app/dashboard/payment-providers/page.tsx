"use client";
import { useState, useEffect, type FormEvent } from "react";
import DashShell from "@components/shell/DashShell";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";

export default function PaymentProvidersPage() {
  const {locale} = useI18n(); const fa = locale === "fa";
  const {run,busy} = useAction();
  const [apiKey,setApiKey] = useState("");
  const [webhookSecret,setWebhookSecret] = useState("");
  const [enabled,setEnabled] = useState(false);
  const settings = useApi<Array<{providerKey:string;enabled:boolean;configured:boolean;lastCheckStatus:string}>>("payment-providers");
  const current = settings.data?.find(p=>p.providerKey === "kartik");
  useEffect(()=>{if(current) setEnabled(current.enabled);},[current]);
  async function save(e:FormEvent) {
    e.preventDefault();
    const result = await run("payment-providers/kartik","PUT",{apiKey,webhookSecret,enabled});
    if(result.ok) {setApiKey("");setWebhookSecret("");void settings.refetch();}
  }
  return <DashShell title={fa ? "تنظیمات پرداخت" : "Payment settings"}>
    <form className="card flex flex-col gap-4" onSubmit={save}>
      <h1 className="h2">Kartik</h1>
      <p>{current?.configured ? (fa ? "پیکربندی شده" : "Configured") : (fa ? "پیکربندی نشده" : "Not configured")}</p>
      <label>{fa ? "کلید API" : "API key"}<input className="inp" type="password" autoComplete="new-password" required value={apiKey} onChange={e=>setApiKey(e.target.value)}/></label>
      <label>{fa ? "رمز امضای وبهوک" : "Webhook signing secret"}<input className="inp" type="password" autoComplete="new-password" required value={webhookSecret} onChange={e=>setWebhookSecret(e.target.value)}/></label>
      <label><input type="checkbox" checked={enabled} onChange={e=>setEnabled(e.target.checked)}/>{fa ? "فعال" : "Enabled"}</label>
      <button className="btn pri" disabled={busy}>{fa ? "ذخیره" : "Save"}</button>
      <button className="btn sec" type="button" disabled={busy} onClick={()=>void run("payment-providers/reconcile","POST",{})}>{fa ? "تطبیق پرداخت‌ها" : "Reconcile payments"}</button>
    </form>
  </DashShell>;
}
