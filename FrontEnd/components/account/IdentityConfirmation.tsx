"use client";

import { useState, type FormEvent } from "react";
import { Field, Pill } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";
import { identityRequest, leaveChangedSession, type IdentityTicket } from "@lib/identityClient";
import { toLatinDigits } from "@lib/fa";

export default function IdentityConfirmation() {
  const {t,locale}=useI18n();
  const [ticket,setTicket]=useState<IdentityTicket|null>(null);
  const [notice,setNotice]=useState("");
  const [error,setError]=useState("");
  const [busy,setBusy]=useState(false);
  async function check() {
    if(busy)return;
    setBusy(true);setError("");setNotice("");setTicket(null);
    try {
      const r=await identityRequest<IdentityTicket>("Identity/changes/pending",locale);
      if(r.ok && r.data) setTicket(r.data);
      else if(!r.ok && r.status===404) setNotice(t("identityAdmin.noPending"));
      else if(!r.ok) setError(r.status===503?t("identityAdmin.changeUnavailable"):r.error);
    } finally {setBusy(false);}
  }
  async function confirm(e:FormEvent<HTMLFormElement>) {
    e.preventDefault();
    if(!ticket||busy)return;
    const form=e.currentTarget;
    const data=new FormData(form);
    const oldCode=toLatinDigits(String(data.get("oldCode")??"").trim());
    const newCode=toLatinDigits(String(data.get("newCode")??"").trim());
    if(!/^[0-9]{8}$/.test(oldCode)||!/^[0-9]{8}$/.test(newCode)) {
      setError(t("identityAdmin.codeFormat"));return;
    }
    setBusy(true);setError("");
    try {
      const r=await identityRequest(`Identity/changes/${encodeURIComponent(ticket.requestId)}/confirm`,locale,{
        currentPassword:String(data.get("currentPassword")??""),oldCode,newCode
      });
      form.reset();
      if(!r.ok){setError(r.status===503?t("identityAdmin.changeUnavailable"):r.error);return;}
      setTicket(null);setNotice(t("identityAdmin.changed"));await leaveChangedSession();
    } finally {setBusy(false);}
  }
  return <section className="card flex flex-col gap-4" style={{maxWidth:560}} aria-labelledby="identity-confirm-heading">
    <h2 className="h2" id="identity-confirm-heading">{t("identityAdmin.pendingTitle")}</h2>
    <p className="sm mut">{t("identityAdmin.pendingHint")}</p>
    <button type="button" className="btn sec self-start" disabled={busy} onClick={()=>void check()}>{t("identityAdmin.checkPending")}</button>
    {notice && <p className="note navy sm" role="status">{notice}</p>}
    {error && <p className="note bad sm" role="alert">{error}</p>}
    {ticket && <form method="post" className="flex flex-col gap-3" onSubmit={confirm} key={ticket.requestId}>
      <div className="flex flex-wrap items-center gap-2"><Pill tone="navy">{t(ticket.kind==="email"?"usersAdmin.email":"usersAdmin.phone")}</Pill>
        <span className="xs mut">{t("identityAdmin.expires",{time:new Intl.DateTimeFormat(locale==="fa"?"fa-IR":"en-GB",{dateStyle:"short",timeStyle:"short"}).format(new Date(ticket.expiresAt))})}</span></div>
      <Field label={t("identityAdmin.password")}><input type="password" name="currentPassword" className="inp ltr" autoComplete="current-password" required maxLength={256} disabled={busy}/></Field>
      <Field label={t("identityAdmin.oldCode")}><input type="text" name="oldCode" className="inp ltr" dir="ltr" inputMode="numeric" autoComplete="one-time-code" maxLength={8} required disabled={busy}/></Field>
      <Field label={t("identityAdmin.newCode")}><input type="text" name="newCode" className="inp ltr" dir="ltr" inputMode="numeric" autoComplete="off" maxLength={8} required disabled={busy}/></Field>
      <button type="submit" className="btn pri self-start" disabled={busy}>{t("identityAdmin.confirmChange")}</button>
    </form>}
  </section>;
}
