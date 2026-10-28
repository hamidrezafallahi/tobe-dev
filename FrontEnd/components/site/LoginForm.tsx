"use client";

import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { FormEvent, useEffect, useState } from "react";

import { contactPhone } from "@components/site/contact";
import { Field, Icon, Logo, cx } from "@components/ui/kit";
import type { UserRole } from "@models/index";
import { clearSession, setSession } from "@store/authSlice";
import { useAppDispatch } from "@store/index";

/** Sign-in with a calm brand panel on desktop; form only on tablet/phone. */
export default function LoginForm() {
  const router = useRouter();
  const sp = useSearchParams();
  const dispatch = useAppDispatch();
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [show, setShow] = useState(false);
  const [error, setError] = useState("");
  const [help, setHelp] = useState(false);
  const [loading, setLoading] = useState(false);
  const expired = Boolean(sp.get("expired"));

  // Arriving from an ended session (the proxy redirects without touching the saved state): forget the old user.
  useEffect(() => {
    if (expired) dispatch(clearSession());
  }, [expired, dispatch]);

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    setError("");
    setLoading(true);
    try {
      const res = await fetch("/auth/login", {
        method: "POST",
        credentials: "include",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ email, password }),
      });
      const data = await res.json();
      if (!res.ok || !data.isSuccess) {
        setError(res.status === 429 ? "تعداد تلاش‌ها زیاد است؛ یک دقیقه بعد دوباره تلاش کنید." : "ایمیل یا رمز عبور درست نیست. اگر رمز را فراموش کرده‌اید با پذیرش تماس بگیرید.");
        return;
      }
      const role = (data.data?.role as UserRole) || "Student";
      dispatch(
        setSession({
          role,
          user: {
            id: String(data.data?.userId || ""),
            fullName: String(data.data?.fullName || email.split("@")[0] || "کاربر"),
            email: String(data.data?.email || email),
            role,
          },
        })
      );
      const next = sp.get("next");
      router.push(data.data?.mustChangePassword ? "/account/password?forced=1" : next && next.startsWith("/") && !next.startsWith("//") ? next : "/dashboard");
    } catch {
      setError("ارتباط با سرور برقرار نشد. اتصال اینترنت را بررسی کنید.");
    } finally {
      setLoading(false);
    }
  }

  return (
    <div className="login">
      <div className="col" style={{ overflow: "auto", padding: "28px clamp(16px,5vw,72px)" }}>
        <div className="row between">
          <Logo />
          <Link className="lnk sm" href="/">
            بازگشت به سایت
            <Icon name="arrowL" size="s" />
          </Link>
        </div>
        <main id="main" className="col gap-l" style={{ margin: "auto 0", width: "100%", maxWidth: 420, alignSelf: "center", paddingBlock: 32 }}>
          <div className="col gap-s">
            <h1 className="h1">ورود به سامانه</h1>
            <p className="mut">با ایمیلی که مؤسسه برایتان ثبت کرده وارد شوید.</p>
          </div>
          {sp.get("expired") && !error ? (
            <div className="note navy" role="status">
              <Icon name="alert" />
              <span className="sm">نشست شما به پایان رسیده است؛ برای ادامه دوباره وارد شوید.</span>
            </div>
          ) : null}
          {error ? (
            <div className="note bad" role="alert">
              <Icon name="alert" />
              <span className="sm">{error}</span>
            </div>
          ) : null}
          <form className="col gap-m" onSubmit={onSubmit}>
            <Field label="ایمیل">
              <input
                className={cx("inp ltr", error && "err")}
                type="email"
                name="email"
                autoComplete="username"
                placeholder="name@example.com"
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                required
              />
            </Field>
            <div className="fld">
              <span className="row between">
                <label className="lbl" htmlFor="login-password">
                  رمز عبور
                </label>
                <button type="button" className="lnk xs" onClick={() => setHelp((h) => !h)}>
                  رمز را فراموش کرده‌ام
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
                  value={password}
                  onChange={(e) => setPassword(e.target.value)}
                  required
                />
                <button type="button" className="btn ghost sm ic end" onClick={() => setShow((s) => !s)} aria-label={show ? "پنهان کردن رمز" : "نمایش رمز"}>
                  <Icon name={show ? "eyeOff" : "eye"} size="s" />
                </button>
              </span>
            </div>
            {help ? (
              <div className="note navy">
                <Icon name="phone" />
                <span className="sm">
                  بازیابی رمز از طریق پذیرش انجام می‌شود: <b className="ltr">{contactPhone}</b>
                </span>
              </div>
            ) : null}
            <button type="submit" className="btn pri lg block" disabled={loading}>
              {loading ? "در حال ورود…" : "ورود"}
            </button>
          </form>
        </main>
        <p className="xs faint">
          حساب ندارید؟ حساب‌ها را پذیرش می‌سازد.{" "}
          <Link className="lnk" href="/placement-request">
            درخواست تعیین سطح
          </Link>
        </p>
      </div>
      <div className="d-only" style={{ background: "var(--ink)", padding: 40, display: "flex", flexDirection: "column", justifyContent: "center", gap: 24, color: "#C9D7E4" }}>
        <span className="eyebrow" style={{ color: "var(--teal-l)" }}>
          بعد از ورود
        </span>
        <h2 className="h1" style={{ color: "#fff", maxWidth: "18ch" }}>
          کلاس بعدی‌تان یک کلیک فاصله دارد
        </h2>
        <ul className="col gap-m" style={{ maxWidth: 420 }}>
          {(
            [
              ["video", "ورود به کلاس زنده از صفحهٔ خانه"],
              ["inbox", "تکالیف با مهلت و بازخورد استاد"],
              ["words", "واژه‌های هر جلسه با فلش‌کارت"],
              ["receipt", "فاکتورها و پرداخت آنلاین"],
            ] as const
          ).map(([icon, t]) => (
            <li key={t} className="row gap-m">
              <span className="ico" style={{ background: "rgba(255,255,255,.08)", color: "var(--teal-l)" }}>
                <Icon name={icon} />
              </span>
              <span>{t}</span>
            </li>
          ))}
        </ul>
      </div>
    </div>
  );
}
