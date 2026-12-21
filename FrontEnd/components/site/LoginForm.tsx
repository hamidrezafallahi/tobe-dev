"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { FormEvent, useEffect, useState } from "react";

import { contactDetails } from "@components/site/contact";
import { Field, Icon, Logo, cx } from "@components/ui/kit";
import { errorText, failureOf } from "@lib/errors";
import { toLatinDigits } from "@lib/fa";
import { useI18n } from "@lib/i18n/useI18n";
import { useHydrated } from "@lib/useNow";
import type { UserRole } from "@models/index";
import { apiService } from "@services/apiService";
import { clearSession, setSession } from "@store/authSlice";
import { persistor, useAppDispatch } from "@store/index";

/** Sign-in with a calm brand panel on desktop; form only on tablet/phone. */
export default function LoginForm() {
  const { t } = useI18n();
  const sp = useSearchParams();
  const dispatch = useAppDispatch();
  const hydrated = useHydrated();
  const [show, setShow] = useState(false);
  const [error, setError] = useState("");
  const [help, setHelp] = useState(false);
  const [loading, setLoading] = useState(false);
  const expired = Boolean(sp.get("expired"));

  // Arriving from an ended session (the proxy redirects without touching the saved state): forget the old user.
  useEffect(() => {
    if (expired) dispatch(clearSession());
  }, [expired, dispatch]);

  async function onSubmit(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    // The fields hold the text: what was typed before hydration is there, but React state never saw it.
    const fields = new FormData(e.currentTarget);
    const raw = String(fields.get("identifier") ?? "").trim();
    const identifier = raw.includes("@") ? raw : toLatinDigits(raw);
    const password = String(fields.get("password"));
    setError("");
    setLoading(true);
    try {
      const res = await fetch("/auth/login", {
        method: "POST",
        credentials: "include",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ identifier, password }),
      });
      const data = await res.json();
      if (!res.ok || !data.isSuccess) {
        setError(res.status === 401 ? t("login.wrong") : errorText(failureOf(res.status, data)));
        return;
      }
      const role = (data.data?.role as UserRole) || "Student";
      dispatch(apiService.util.resetApiState());
      dispatch(
        setSession({
          role,
          user: {
            id: String(data.data?.userId || ""),
            fullName: String(data.data?.fullName || (identifier.includes("@") ? identifier.split("@")[0] : t("shell.userFallback"))),
            email: String(data.data?.email || ""),
            role,
          },
        })
      );
      const next = sp.get("next");
      await persistor?.flush();
      window.location.assign(data.data?.mustChangePassword ? "/account/password?forced=1" : next && next.startsWith("/") && !next.startsWith("//") ? next : "/dashboard");
    } catch {
      setError(t("login.network"));
    } finally {
      setLoading(false);
    }
  }

  return (
    <div className="login">
      <div className="flex flex-col gap-3" style={{ overflow: "auto", padding: "28px clamp(16px,5vw,72px)" }}>
        <div className="flex items-center gap-3 justify-between">
          <Logo />
          <Link className="lnk sm" href="/">
            {t("login.backToSite")}
            <Icon name="arrowL" size="s" />
          </Link>
        </div>
        <main id="main" className="flex flex-col gap-6" style={{ margin: "auto 0", width: "100%", maxWidth: 420, alignSelf: "center", paddingBlock: 32 }}>
          <div className="flex flex-col gap-2">
            <h1 className="h1">{t("login.title")}</h1>
            <p className="mut">{t("login.sub")}</p>
          </div>
          {sp.get("expired") && !error ? (
            <div className="note navy" role="status">
              <Icon name="alert" />
              <span className="sm">{t("login.expired")}</span>
            </div>
          ) : null}
          {error ? (
            <div className="note bad" role="alert">
              <Icon name="alert" />
              <span className="sm">{error}</span>
            </div>
          ) : null}
          {/* Before hydration the browser would send this form itself. The disabled button stops that; POST keeps the password out of the URL if a script submits it anyway. */}
          <form className="flex flex-col gap-4" method="post" onSubmit={onSubmit}>
            <Field label={t("login.email")}>
              <input
                className={cx("inp ltr", error && "err")}
                type="text"
                name="identifier"
                dir="ltr"
                autoCapitalize="none"
                spellCheck={false}
                maxLength={256}
                autoComplete="username"
                placeholder="username / name@example.com / +98…"
                required
              />
            </Field>
            <div className="fld">
              <span className="flex items-center gap-3 justify-between">
                <label className="lbl" htmlFor="login-password">
                  {t("login.password")}
                </label>
                <button type="button" className="lnk xs" onClick={() => setHelp((h) => !h)}>
                  {t("login.forgot")}
                </button>
              </span>
              <span className="inpw">
                <Icon name="key" size="s" />
                <input
                  id="login-password"
                  className={cx("inp ltr", error && "err")}
                  type={show ? "text" : "password"}
                  name="password"
                  autoComplete="current-password"
                  required
                />
                <button type="button" className="btn ghost sm ic end" onClick={() => setShow((s) => !s)} aria-label={show ? t("login.hide") : t("login.show")}>
                  <Icon name={show ? "eyeOff" : "eye"} size="s" />
                </button>
              </span>
            </div>
            {help ? (
              <div className="note navy">
                <Icon name="phone" />
                <span className="sm">
                  {t("login.recovery")} <b className="ltr">{contactDetails(t).phone}</b>
                </span>
              </div>
            ) : null}
            <button type="submit" className="btn pri lg block" disabled={!hydrated || loading}>
              {loading ? t("login.submitting") : hydrated ? t("login.submit") : t("site.loading")}
            </button>
          </form>
        </main>
        <p className="xs faint">
          {t("login.noAccount")}{" "}
          <Link className="lnk" href={sp.get("next") === "/dashboard/placement" ? "/register?next=%2Fdashboard%2Fplacement" : "/register"}>{t("login.register")}</Link>
          {" · "}
          <Link className="lnk" href="/placement-request">
            {t("login.placement")}
          </Link>
        </p>
      </div>
      <div className="d-only" style={{ background: "var(--ink)", padding: 40, display: "flex", flexDirection: "column", justifyContent: "center", gap: 24, color: "#fff" }}>
        <span className="eyebrow" style={{ color: "#fff" }}>
          {t("login.afterEyebrow")}
        </span>
        <h2 className="h1" style={{ color: "#fff", maxWidth: "18ch" }}>
          {t("login.afterTitle")}
        </h2>
        <ul className="flex flex-col gap-4" style={{ maxWidth: 420 }}>
          {(
            [
              ["video", "login.perkLive"],
              ["inbox", "login.perkHomework"],
              ["words", "login.perkWords"],
              ["receipt", "login.perkInvoices"],
            ] as const
          ).map(([icon, key]) => (
            <li key={key} className="flex items-center gap-4">
              <span className="ico" style={{ background: "#fff", color: "var(--ink)" }}>
                <Icon name={icon} />
              </span>
              <span>{t(key)}</span>
            </li>
          ))}
        </ul>
      </div>
    </div>
  );
}
