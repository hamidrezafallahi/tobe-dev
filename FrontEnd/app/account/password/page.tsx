"use client";

import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { FormEvent, Suspense, useState } from "react";

import DashShell from "@components/shell/DashShell";
import { Field, Icon, PageHead, cx } from "@components/ui/kit";
import { useToast } from "@components/ui/overlay";

function strength(pw: string): number {
  let s = 0;
  if (pw.length >= 8) s++;
  if (pw.length >= 12) s++;
  if (/[a-zA-Z]/.test(pw) && /\d/.test(pw)) s++;
  if (/[^a-zA-Z0-9]/.test(pw)) s++;
  return s;
}
const STRENGTH = ["ضعیف", "ضعیف", "متوسط", "خوب", "قوی"];

function PasswordForm() {
  const router = useRouter();
  const forced = useSearchParams().get("forced") === "1";
  const toast = useToast();
  const [current, setCurrent] = useState("");
  const [next, setNext] = useState("");
  const [confirm, setConfirm] = useState("");
  const [show, setShow] = useState(false);
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(false);
  const [touchedConfirm, setTouchedConfirm] = useState(false);

  const rules: Array<[string, boolean]> = [
    ["حداقل ۸ کاراکتر", next.length >= 8],
    ["با رمز فعلی فرق دارد", next.length > 0 && next !== current],
    ["ترکیب حرف و عدد (پیشنهادی)", /[a-zA-Z]/.test(next) && /\d/.test(next)],
  ];
  const s = strength(next);
  const mismatch = touchedConfirm && confirm.length > 0 && confirm !== next;

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    setError("");
    if (next.length < 8) return setError("رمز تازه باید حداقل ۸ کاراکتر باشد.");
    if (next === current) return setError("رمز تازه باید با رمز فعلی فرق داشته باشد.");
    if (next !== confirm) return setError("تکرار رمز با رمز تازه یکی نیست.");
    setLoading(true);
    try {
      const res = await fetch("/auth/bff/Identity/change-password", {
        method: "POST",
        credentials: "include",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ currentPassword: current, newPassword: next }),
      });
      const data = await res.json().catch(() => ({}));
      if (!res.ok || !data.isSuccess) {
        setError(data.error === "Current password is incorrect." ? "رمز فعلی درست نیست." : data.error || "تغییر رمز انجام نشد.");
        return;
      }
      toast("رمز عبور تغییر کرد.");
      router.push("/dashboard");
    } catch {
      setError("ارتباط با سرور برقرار نشد.");
    } finally {
      setLoading(false);
    }
  }

  return (
    <>
      <PageHead title="تغییر رمز عبور" sub="رمز تازه باید حداقل ۸ کاراکتر باشد." crumbs={[["حساب کاربری"], ["تغییر رمز"]]} />
      {forced ? (
        <div className="note warn">
          <Icon name="alert" />
          <span className="sm">مدیر سامانه خواسته است پیش از ادامه، رمز عبورتان را عوض کنید.</span>
        </div>
      ) : null}
      <form className="card col gap-l" style={{ maxWidth: 560 }} onSubmit={onSubmit}>
        <Field label="رمز فعلی">
          <input className="inp ltr" type={show ? "text" : "password"} autoComplete="current-password" value={current} onChange={(e) => setCurrent(e.target.value)} required />
        </Field>
        <Field label="رمز تازه">
          <span className="inpw">
            <Icon name="key" size="s" />
            <input className="inp ltr" type={show ? "text" : "password"} autoComplete="new-password" value={next} onChange={(e) => setNext(e.target.value)} required minLength={8} />
            <button type="button" className="btn ghost sm ic end" onClick={() => setShow((v) => !v)} aria-label={show ? "پنهان کردن رمز" : "نمایش رمز"}>
              <Icon name={show ? "eyeOff" : "eye"} size="s" />
            </button>
          </span>
        </Field>
        <div className="col gap-s" aria-live="polite">
          <div className="row gap-xs">
            {[0, 1, 2, 3].map((i) => (
              <span key={i} className="grow" style={{ height: 6, borderRadius: 3, background: i < s ? (s >= 3 ? "var(--teal)" : "var(--warn)") : "var(--line-2)" }} />
            ))}
          </div>
          {next ? (
            <span className="xs mut">
              قدرت رمز: <b className="tl">{STRENGTH[s]}</b>
            </span>
          ) : null}
          <ul className="col gap-xs sm">
            {rules.map(([t, ok]) => (
              <li key={t} className="row gap-s" style={{ color: ok ? "var(--ok)" : "var(--muted)" }}>
                <Icon name={ok ? "checkC" : "info"} size="s" />
                {t}
              </li>
            ))}
          </ul>
        </div>
        <Field label="تکرار رمز تازه" error={mismatch ? "با رمز تازه یکی نیست." : null}>
          <input
            className={cx("inp ltr", mismatch && "err")}
            type={show ? "text" : "password"}
            autoComplete="new-password"
            value={confirm}
            onChange={(e) => setConfirm(e.target.value)}
            onBlur={() => setTouchedConfirm(true)}
            required
          />
        </Field>
        {error ? (
          <div className="note bad" role="alert">
            <Icon name="alert" />
            <span className="sm">{error}</span>
          </div>
        ) : null}
        <div className="row gap-s">
          <button type="submit" className="btn pri" disabled={loading}>
            {loading ? "در حال ذخیره…" : "ذخیرهٔ رمز تازه"}
          </button>
          {!forced ? (
            <Link className="btn ghost" href="/dashboard">
              انصراف
            </Link>
          ) : null}
        </div>
      </form>
    </>
  );
}

export default function ChangePasswordPage() {
  return (
    <DashShell title="تغییر رمز" back="/dashboard">
      <Suspense fallback={null}>
        <PasswordForm />
      </Suspense>
    </DashShell>
  );
}
