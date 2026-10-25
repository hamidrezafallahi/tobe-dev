"use client";

import Link from "next/link";
import { useState, type FormEvent } from "react";

import { Field, Icon, cx } from "@components/ui/kit";
import { fa } from "@lib/fa";
import { apiErrorOf, normalizeIranMobile } from "@lib/publicSite";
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

function validate(f: Form): Partial<Record<keyof Form, string>> {
  const e: Partial<Record<keyof Form, string>> = {};
  if (f.firstName.trim().length < 2) e.firstName = "نام را بنویسید (دست‌کم دو حرف).";
  if (f.lastName.trim().length < 2) e.lastName = "نام خانوادگی را بنویسید (دست‌کم دو حرف).";
  if (!f.phone.trim()) e.phone = "شماره موبایل لازم است.";
  else if (!normalizeIranMobile(f.phone)) e.phone = "شماره باید شبیه ۰۹۱۲۱۲۳۴۵۶۷ باشد.";
  if (f.email.trim() && !/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(f.email.trim())) e.email = "ایمیل درست نیست.";
  if (f.message.length > MESSAGE_MAX) e.message = `پیام حداکثر ${fa(MESSAGE_MAX)} نویسه است.`;
  return e;
}

/** The success card replaces a taller form, so bring it into view instead of leaving the page scrolled past it. */
function reveal(el: HTMLDivElement | null) {
  el?.scrollIntoView({ block: "center" });
}

/** The «تماس با ما» form: name and mobile are required, everything else optional. Lands in /dashboard/contact-requests. */
export default function ContactClient() {
  const [f, setF] = useState<Form>(EMPTY);
  const [errors, setErrors] = useState<Partial<Record<keyof Form, string>>>({});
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

    const phone = normalizeIranMobile(f.phone)!;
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
    const err = apiErrorOf(result);
    if (!err) {
      setDone({ phone });
      setF(EMPTY);
      return;
    }
    setServerError(err.status === 429 ? "تعداد پیام‌ها زیاد است؛ چند دقیقه بعد دوباره تلاش کنید." : err.message || "ارسال پیام ممکن نشد. دوباره تلاش کنید.");
  }

  if (done) {
    return (
      <div ref={reveal} className="card raise col gap-l" style={{ alignItems: "center", textAlign: "center", paddingBlock: 36 }} role="status">
        <span className="ico l ok" style={{ width: 72, height: 72, borderRadius: "50%" }}>
          <Icon name="check" size="xl" />
        </span>
        <h2 className="h1">پیام شما رسید</h2>
        <p className="lead" style={{ textAlign: "center" }}>
          همکاران ما در اولین فرصت با شمارهٔ <b className="num ltr">{fa(done.phone)}</b> تماس می‌گیرند.
        </p>
        <div className="row wrap-r gap-s" style={{ justifyContent: "center" }}>
          <Link className="btn pri" href="/faq">
            پرسش‌های پرتکرار
          </Link>
          <button type="button" className="btn sec" onClick={() => setDone(null)}>
            ارسال پیام دیگر
          </button>
        </div>
      </div>
    );
  }

  const inp = (k: keyof Form) => cx("inp", errors[k] && "err");

  return (
    <form className="card raise col gap-l" onSubmit={(e) => void submit(e)} noValidate>
      <div className="fgrid">
        <Field label="نام" error={errors.firstName} htmlFor="cr-first">
          <input id="cr-first" className={inp("firstName")} autoComplete="given-name" maxLength={100} value={f.firstName} onChange={(e) => set("firstName", e.target.value)} onBlur={() => check("firstName")} aria-invalid={Boolean(errors.firstName)} />
        </Field>
        <Field label="نام خانوادگی" error={errors.lastName} htmlFor="cr-last">
          <input id="cr-last" className={inp("lastName")} autoComplete="family-name" maxLength={100} value={f.lastName} onChange={(e) => set("lastName", e.target.value)} onBlur={() => check("lastName")} aria-invalid={Boolean(errors.lastName)} />
        </Field>
        <Field label="شماره موبایل" error={errors.phone} hint="برای تماس از همین شماره استفاده می‌کنیم." htmlFor="cr-phone">
          <input id="cr-phone" className={cx(inp("phone"), "ltr")} type="tel" inputMode="tel" autoComplete="tel" maxLength={20} placeholder="۰۹۱۲۱۲۳۴۵۶۷" value={f.phone} onChange={(e) => set("phone", e.target.value)} onBlur={() => check("phone")} aria-invalid={Boolean(errors.phone)} />
        </Field>
        <Field label="ایمیل" optional error={errors.email} htmlFor="cr-email">
          <input id="cr-email" className={cx(inp("email"), "ltr")} type="email" autoComplete="email" maxLength={200} placeholder="name@example.com" value={f.email} onChange={(e) => set("email", e.target.value)} onBlur={() => check("email")} aria-invalid={Boolean(errors.email)} />
        </Field>
        <Field label="شهر یا نشانی" optional htmlFor="cr-address">
          <input id="cr-address" className="inp" autoComplete="address-level2" maxLength={500} placeholder="مثلاً تهران" value={f.address} onChange={(e) => set("address", e.target.value)} />
        </Field>
        <Field label="زمان مناسب برای تماس" optional htmlFor="cr-time">
          <input id="cr-time" className="inp" maxLength={200} placeholder="مثلاً شنبه تا چهارشنبه، ۱۰ تا ۱۳" value={f.preferredContactTime} onChange={(e) => set("preferredContactTime", e.target.value)} />
        </Field>
        <Field label="پیام شما" optional error={errors.message} hint={`${fa(f.message.length)} از ${fa(MESSAGE_MAX)} نویسه`} className="full" htmlFor="cr-message">
          <textarea id="cr-message" className={inp("message")} rows={4} maxLength={MESSAGE_MAX} placeholder="دربارهٔ چه دوره یا موضوعی سؤال دارید؟" value={f.message} onChange={(e) => set("message", e.target.value)} />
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
      <div className="row between wrap-r gap-m">
        <span className="xs mut row gap-xs">
          <Icon name="shield" size="s" />
          اطلاعات شما فقط برای پاسخ و هماهنگی استفاده می‌شود.
        </span>
        <button type="submit" className="btn pri lg m-block" disabled={isLoading}>
          {isLoading ? "در حال ارسال…" : "ارسال پیام"}
        </button>
      </div>
    </form>
  );
}
