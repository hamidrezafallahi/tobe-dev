"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { FormEvent, Suspense, useState } from "react";

import DashShell from "@components/shell/DashShell";
import IdentityConfirmation from "@components/account/IdentityConfirmation";
import { leaveChangedSession } from "@lib/identityClient";
import { Field, Icon, PageHead, cx } from "@components/ui/kit";
import { useToast } from "@components/ui/overlay";
import { errorText, failureOf } from "@lib/errors";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";

function strength(pw: string): number {
  let s = 0;
  if (pw.length >= 8) s++;
  if (pw.length >= 12) s++;
  if (/[a-zA-Z]/.test(pw) && /\d/.test(pw)) s++;
  if (/[^a-zA-Z0-9]/.test(pw)) s++;
  return s;
}
const STRENGTH: MessageKey[] = ["passwordPage.strength.weak", "passwordPage.strength.weak", "passwordPage.strength.medium", "passwordPage.strength.good", "passwordPage.strength.strong"];

function PasswordForm() {
  const { t } = useI18n();
  const forced = useSearchParams().get("forced") === "1";
  const toast = useToast();
  const [current, setCurrent] = useState("");
  const [next, setNext] = useState("");
  const [confirm, setConfirm] = useState("");
  const [show, setShow] = useState(false);
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(false);
  const [touchedConfirm, setTouchedConfirm] = useState(false);

  const rules: Array<[MessageKey, boolean]> = [
    ["passwordPage.ruleLength", next.length >= 8],
    ["passwordPage.ruleDifferent", next.length > 0 && next !== current],
    ["passwordPage.ruleMix", /[a-zA-Z]/.test(next) && /\d/.test(next)],
  ];
  const s = strength(next);
  const mismatch = touchedConfirm && confirm.length > 0 && confirm !== next;

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    setError("");
    if (next.length < 8) return setError(t("passwordPage.errLength"));
    if (next === current) return setError(t("passwordPage.errSame"));
    if (next !== confirm) return setError(t("passwordPage.errConfirm"));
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
        setError(errorText(failureOf(res.status, data)));
        return;
      }
      toast(t("passwordPage.changed"));
      await leaveChangedSession();
    } catch {
      setError(t("passwordPage.network"));
    } finally {
      setLoading(false);
    }
  }

  return (
    <>
      <PageHead title={t("passwordPage.title")} sub={t("passwordPage.sub")} crumbs={[[t("passwordPage.crumbAccount")], [t("passwordPage.crumbChange")]]} />
      {forced ? (
        <div className="note warn">
          <Icon name="alert" />
          <span className="sm">{t("passwordPage.forced")}</span>
        </div>
      ) : null}
      <form method="post" className="card flex flex-col gap-6" style={{ maxWidth: 560 }} onSubmit={onSubmit}>
        <Field label={t("passwordPage.current")}>
          <input className="inp ltr" type={show ? "text" : "password"} autoComplete="current-password" value={current} onChange={(e) => setCurrent(e.target.value)} required />
        </Field>
        <Field label={t("passwordPage.next")}>
          <span className="inpw">
            <Icon name="key" size="s" />
            <input className="inp ltr" type={show ? "text" : "password"} autoComplete="new-password" value={next} onChange={(e) => setNext(e.target.value)} required minLength={8} />
            <button type="button" className="btn ghost sm ic end" onClick={() => setShow((v) => !v)} aria-label={show ? t("passwordPage.hide") : t("passwordPage.show")}>
              <Icon name={show ? "eyeOff" : "eye"} size="s" />
            </button>
          </span>
        </Field>
        <div className="flex flex-col gap-2" aria-live="polite">
          <div className="flex items-center gap-1">
            {[0, 1, 2, 3].map((i) => (
              <span key={i} className="min-w-0 flex-1" style={{ height: 6, borderRadius: 3, background: i < s ? (s >= 3 ? "var(--teal)" : "var(--warn)") : "var(--line-2)" }} />
            ))}
          </div>
          {next ? (
            <span className="xs mut">
              {t("passwordPage.strengthLabel")} <b className="tl">{t(STRENGTH[s])}</b>
            </span>
          ) : null}
          <ul className="flex flex-col gap-1 sm">
            {rules.map(([rule, ok]) => (
              <li key={rule} className="flex items-center gap-2" style={{ color: ok ? "var(--ok)" : "var(--muted)" }}>
                <Icon name={ok ? "checkC" : "info"} size="s" />
                {t(rule)}
              </li>
            ))}
          </ul>
        </div>
        <Field label={t("passwordPage.confirm")} error={mismatch ? t("passwordPage.mismatch") : null}>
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
        <div className="flex items-center gap-2">
          <button type="submit" className="btn pri" disabled={loading}>
            {loading ? t("common.saving") : t("passwordPage.save")}
          </button>
          {!forced ? (
            <Link className="btn ghost" href="/dashboard">
              {t("common.cancel")}
            </Link>
          ) : null}
        </div>
      </form>
      {!forced && <IdentityConfirmation />}
    </>
  );
}

export default function ChangePasswordPage() {
  const { t } = useI18n();
  return (
    <DashShell title={t("identityAdmin.accountSecurity")} back="/dashboard">
      <Suspense fallback={null}>
        <PasswordForm />
      </Suspense>
    </DashShell>
  );
}
