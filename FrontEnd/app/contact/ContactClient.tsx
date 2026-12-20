"use client";

import { trackPublicEvent } from "@lib/publicAnalytics";

import Link from "next/link";
import { useState, type FormEvent } from "react";

import { Field, Icon, cx } from "@components/ui/kit";
import { errorText, failureFromRtk } from "@lib/errors";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
import { publicContactPhoneForApi } from "@lib/fa";
import { useCUDDataMutation } from "@services/apiService";

type Form = {
  firstName: string;
  lastName: string;
  phone: string;
  email: string;
  address: string;
  preferredContactTime: string;
  message: string;
  /** Honeypot: hidden from people; bots tend to fill it. */
  website: string;
};

const EMPTY: Form = { firstName: "", lastName: "", phone: "", email: "", address: "", preferredContactTime: "", message: "", website: "" };
const MESSAGE_MAX = 2000;
/** Inputs that can show an error, in form order, so a failed submit can move focus to the first one. */
const FIELD_IDS: Partial<Record<keyof Form, string>> = { firstName: "cr-first", lastName: "cr-last", phone: "cr-phone", email: "cr-email", message: "cr-message" };

/** Field errors as dictionary keys (contactForm.err*). */
function validate(f: Form): Partial<Record<keyof Form, MessageKey>> {
  const e: Partial<Record<keyof Form, MessageKey>> = {};
  if (f.firstName.trim().length < 2) e.firstName = "contactForm.errFirst";
  if (f.lastName.trim().length < 2) e.lastName = "contactForm.errLast";
  if (!f.phone.trim()) e.phone = "contactForm.errPhoneRequired";
  else if (!publicContactPhoneForApi(f.phone)) e.phone = "contactForm.errPhone";
  if (f.email.trim() && !/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(f.email.trim())) e.email = "contactForm.errEmail";
  if (f.message.length > MESSAGE_MAX) e.message = "contactForm.errMessage";
  return e;
}

/** The success card replaces a taller form, so bring it into view instead of leaving the page scrolled past it. */
function reveal(el: HTMLDivElement | null) {
  el?.scrollIntoView({ block: "center" });
}

/** The «تماس با ما» form: name and mobile are required, everything else optional. Lands in /dashboard/contact-requests. */
export default function ContactClient() {
  const { t, num } = useI18n();
  const [f, setF] = useState<Form>(EMPTY);
  const [errors, setErrors] = useState<Partial<Record<keyof Form, MessageKey>>>({});
  const [serverError, setServerError] = useState("");
  const [done, setDone] = useState<null | { phone: string }>(null);
  const [cud, { isLoading }] = useCUDDataMutation();

  function set<K extends keyof Form>(k: K, v: Form[K]) {
    setF((p) => ({ ...p, [k]: v }));
    if (errors[k]) setErrors((e) => ({ ...e, [k]: undefined }));
  }

  function check(k: keyof Form) {
    const e = validate(f)[k];
    setErrors((prev) => ({ ...prev, [k]: e }));
  }

  async function submit(e: FormEvent) {
    e.preventDefault();
    setServerError("");
    const found = validate(f);
    setErrors(found);
    const firstBad = (Object.keys(FIELD_IDS) as (keyof Form)[]).find((k) => found[k]);
    if (firstBad) {
      document.getElementById(FIELD_IDS[firstBad]!)?.focus();
      return;
    }

    const phone = publicContactPhoneForApi(f.phone)!;
    const opt = (v: string) => (v.trim() ? v.trim() : null);
    const result = await cud({
      url: "ContactRequests",
      method: "POST",
      id: "contact-request",
      body: {
        firstName: f.firstName.trim(),
        lastName: f.lastName.trim(),
        phoneNumber: phone,
        email: opt(f.email),
        address: opt(f.address),
        preferredContactTime: opt(f.preferredContactTime),
        message: opt(f.message),
        website: opt(f.website),
      },
    });
    const failure = failureFromRtk(result);
    if (!failure) {
      trackPublicEvent("contact", "contact_request_completed");
      setDone({ phone });
      setF(EMPTY);
      return;
    }
    setServerError(errorText(failure));
  }

  if (done) {
    return (
      <div ref={reveal} className="card raise flex flex-col gap-6" style={{ alignItems: "center", textAlign: "center", paddingBlock: 36 }} role="status">
        <span className="ico l ok" style={{ width: 72, height: 72, borderRadius: "50%" }}>
          <Icon name="check" size="xl" />
        </span>
        <h2 className="h1">{t("contactForm.doneH")}</h2>
        <p className="lead" style={{ textAlign: "center" }}>
          {t("contactForm.doneText", { phone: num(done.phone) })}
        </p>
        <div className="flex items-center flex-wrap gap-2" style={{ justifyContent: "center" }}>
          <Link className="btn pri" href="/faq">
            {t("contactForm.faq")}
          </Link>
          <button type="button" className="btn sec" onClick={() => setDone(null)}>
            {t("contactForm.another")}
          </button>
        </div>
      </div>
    );
  }

  const inp = (k: keyof Form) => cx("inp", errors[k] && "err");
  const err = (k: keyof Form) => (errors[k] ? t(errors[k], { max: num(MESSAGE_MAX) }) : undefined);

  return (
    <form className="card raise flex flex-col gap-6" onSubmit={(e) => void submit(e)} noValidate>
      <div className="fgrid">
        <Field label={t("contactForm.firstName")} error={err("firstName")} htmlFor="cr-first">
          <input id="cr-first" className={inp("firstName")} autoComplete="given-name" maxLength={100} value={f.firstName} onChange={(e) => set("firstName", e.target.value)} onBlur={() => check("firstName")} aria-invalid={Boolean(errors.firstName)} />
        </Field>
        <Field label={t("contactForm.lastName")} error={err("lastName")} htmlFor="cr-last">
          <input id="cr-last" className={inp("lastName")} autoComplete="family-name" maxLength={100} value={f.lastName} onChange={(e) => set("lastName", e.target.value)} onBlur={() => check("lastName")} aria-invalid={Boolean(errors.lastName)} />
        </Field>
        <Field label={t("contactForm.mobile")} error={err("phone")} hint={t("contactForm.mobileHint")} htmlFor="cr-phone">
          <input id="cr-phone" className={cx(inp("phone"), "ltr")} type="tel" inputMode="tel" autoComplete="tel" maxLength={128} placeholder={t("contactForm.mobilePlaceholder")} value={f.phone} onChange={(e) => set("phone", e.target.value)} onBlur={() => check("phone")} aria-invalid={Boolean(errors.phone)} />
        </Field>
        <Field label={t("contactForm.email")} optional error={err("email")} htmlFor="cr-email">
          <input id="cr-email" className={cx(inp("email"), "ltr")} type="email" autoComplete="email" maxLength={200} placeholder="name@example.com" value={f.email} onChange={(e) => set("email", e.target.value)} onBlur={() => check("email")} aria-invalid={Boolean(errors.email)} />
        </Field>
        <Field label={t("contactForm.address")} optional htmlFor="cr-address">
          <input id="cr-address" className="inp" autoComplete="address-level2" maxLength={500} placeholder={t("contactForm.addressPlaceholder")} value={f.address} onChange={(e) => set("address", e.target.value)} />
        </Field>
        <Field label={t("contactForm.time")} optional htmlFor="cr-time">
          <input id="cr-time" className="inp" maxLength={200} placeholder={t("contactForm.timePlaceholder")} value={f.preferredContactTime} onChange={(e) => set("preferredContactTime", e.target.value)} />
        </Field>
        <Field label={t("contactForm.message")} optional error={err("message")} hint={t("contactForm.messageCount", { count: f.message.length, max: MESSAGE_MAX })} className="full" htmlFor="cr-message">
          <textarea id="cr-message" className={inp("message")} rows={4} maxLength={MESSAGE_MAX} placeholder={t("contactForm.messagePlaceholder")} value={f.message} onChange={(e) => set("message", e.target.value)} />
        </Field>
      </div>
      <div aria-hidden="true" style={{ position: "absolute", width: 1, height: 1, overflow: "hidden", clip: "rect(0 0 0 0)" }}>
        <label htmlFor="cr-website">Website</label>
        <input id="cr-website" type="text" tabIndex={-1} autoComplete="off" value={f.website} onChange={(e) => set("website", e.target.value)} />
      </div>
      {serverError ? (
        <div className="note bad" role="alert">
          <Icon name="alert" />
          <span className="sm">{serverError}</span>
        </div>
      ) : null}
      <div className="flex items-center justify-between flex-wrap gap-4">
        <span className="xs mut flex items-center gap-1">
          <Icon name="shield" size="s" />
          {t("contactForm.privacy")}
        </span>
        <button type="submit" className="btn pri lg m-block" disabled={isLoading}>
          {isLoading ? t("common.sending") : t("contactForm.send")}
        </button>
      </div>
    </form>
  );
}
