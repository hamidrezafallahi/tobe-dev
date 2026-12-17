"use client";

import Link from "next/link";
import { useState, type FormEvent } from "react";
import { Field, Logo } from "@components/ui/kit";
import { toLatinDigits } from "@lib/fa";
import { isIranianNationalCode, isForeignUsername, normalizeLoginName } from "@lib/loginName";
import { useI18n } from "@lib/i18n/useI18n";
import { useHydrated } from "@lib/useNow";
import { apiService } from "@services/apiService";
import { setSession } from "@store/authSlice";
import { persistor, useAppDispatch } from "@store/index";

export default function RegisterForm() {
  const { t, locale } = useI18n();
  const hydrated = useHydrated();
  const dispatch = useAppDispatch();
  const [nationality, setNationality] = useState<"iranian" | "foreign" | "">("");
  const [username, setUsername] = useState("");
  const [phoneCountryCode, setPhoneCountryCode] = useState("IR");
  const countryNames = new Intl.DisplayNames([locale], { type: "region" });
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const foreign = nationality === "foreign";
  const valid = nationality !== "" && (!username.trim() || (foreign ? isForeignUsername(username) : isIranianNationalCode(username)));

  async function submit(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    if (busy || !hydrated) return;
    setError("");
    const fields = new FormData(e.currentTarget);
    const fullName = String(fields.get("fullName") ?? "").trim();
    const email = String(fields.get("email") ?? "").trim();
    const rawPhone = toLatinDigits(String(fields.get("phone") ?? "")).trim();
    const password = String(fields.get("password") ?? "");
    if (!nationality) return setError(t("registration.chooseNationality"));
    if (!valid) return setError(t(foreign ? "identityAdmin.usernameInvalid" : "identityAdmin.nationalCodeInvalid"));
    if (!fullName || fullName.length > 200) return setError(t("registration.fullNameInvalid"));
    if (!rawPhone || rawPhone.length > 128 || !/^\+?[0-9 ()-]+$/.test(rawPhone)) return setError(t("registration.invalidPhone"));
    if (password.length < 8 || password.length > 256 || !password.trim()) return setError(t("identityAdmin.resetPasswordInvalid"));
    if (password !== fields.get("confirmPassword")) return setError(t("registration.passwordMismatch"));
    setBusy(true);
    try {
      const res = await fetch("/auth/register", {
        method: "POST", credentials: "same-origin", headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ fullName, email: email || null, phone: rawPhone, phoneCountryCode,
          password, isForeignNational: foreign, username: username.trim() ? normalizeLoginName(username) : null }),
      });
      const result = await res.json();
      if (!res.ok || !result.isSuccess || result.data?.role !== "Student" || !result.data?.userId) {
        setError(t(res.status === 429 ? "login.tooMany" : "registration.failed"));
        return;
      }
      dispatch(apiService.util.resetApiState());
      dispatch(setSession({
        role: "Student",
        user: { id: String(result.data.userId), fullName: String(result.data.fullName || fullName),
          email: String(result.data.email || ""), role: "Student" },
      }));
      await persistor?.flush();
      window.location.assign(result.data.mustChangePassword ? "/account/password?forced=1" : "/dashboard");
    } catch { setError(t("login.network")); }
    finally { setBusy(false); }
  }

  return (
    <main id="main" className="flex flex-col gap-6" style={{ maxWidth: 480, margin: "32px auto", padding: "0 16px" }}>
      <div className="flex items-center justify-between gap-3"><Logo /><Link className="lnk sm" href="/">{t("login.backToSite")}</Link></div>
      <h1 className="h1">{t("registration.title")}</h1>
      <p className="mut">{t("registration.sub")}</p>
      <form className="card raise flex flex-col gap-4" method="post" onSubmit={submit}>
        <Field label={t("registration.fullName")}>
          <input className="inp" name="fullName" autoComplete="name" required maxLength={200} />
        </Field>
        <fieldset className="flex flex-col gap-2">
          <legend className="lbl">{t("registration.nationality")}</legend>
          <label className="flex items-center gap-2"><input type="radio" name="nationality" checked={nationality === "iranian"} required onChange={() => {setNationality("iranian");setUsername("");}} />{t("registration.iranian")}</label>
          <label className="flex items-center gap-2"><input type="radio" name="nationality" checked={foreign} required onChange={() => {setNationality("foreign");setUsername("");}} />{t("registration.foreign")}</label>
        </fieldset>
        {nationality && <Field optional label={t(foreign ? "identityAdmin.username" : "identityAdmin.nationalCode")}
          hint={t(foreign ? "identityAdmin.usernameHint" : "identityAdmin.nationalCodeHint")}
          error={username && !valid ? t(foreign ? "identityAdmin.usernameInvalid" : "identityAdmin.nationalCodeInvalid") : undefined}>
          <input className="inp ltr" dir="ltr" type="text" name="username" value={username}
            inputMode={foreign ? "text" : "numeric"} autoComplete="username" autoCapitalize="none" spellCheck={false}
            maxLength={foreign ? 64 : 10} onChange={e => setUsername(toLatinDigits(e.target.value))} aria-invalid={Boolean(username && !valid)} />
        </Field>}
        <Field label={t("registration.email")} optional>
          <input className="inp ltr" type="email" name="email" autoComplete="email" maxLength={256} placeholder="name@example.com" />
        </Field>
        <Field label={locale === "fa" ? "کشور شماره تلفن" : "Phone country"}>
          <select className="inp" name="phoneCountryCode" value={phoneCountryCode} onChange={e => setPhoneCountryCode(e.target.value)}>
            {PHONE_COUNTRIES.map(code => <option key={code} value={code}>{countryNames.of(code)} ({code})</option>)}
          </select>
        </Field>
        <Field label={t("registration.phone")} hint={locale === "fa" ? "شماره محلی با انتخاب کشور، یا شماره بین‌المللی با +" : "National number with selected country, or international number starting with +"}>
          <input className="inp ltr" type="tel" name="phone" autoComplete="tel" inputMode="tel" maxLength={128} required placeholder="+98 912 123 4567" />
        </Field>
        <Field label={t("registration.password")} hint={t("registration.passwordHint")}>
          <input className="inp ltr" name="password" type="password" autoComplete="new-password" minLength={8} maxLength={256} required />
        </Field>
        <Field label={t("registration.confirmPassword")}>
          <input className="inp ltr" name="confirmPassword" type="password" autoComplete="new-password" minLength={8} maxLength={256} required />
        </Field>
        <p className="hint">{t("registration.privacy")}</p>
        {error && <div className="note bad" role="alert">{error}</div>}
        <button type="submit" className="btn pri lg block" disabled={!hydrated || busy}>{busy ? t("registration.submitting") : t("registration.submit")}</button>
      </form>
      <p className="sm mut">{t("registration.existing")} <Link href="/login" className="lnk">{t("registration.signIn")}</Link></p>
    </main>
  );
}

const PHONE_COUNTRIES = "AD AE AF AG AI AL AM AO AQ AR AS AT AU AW AX AZ BA BB BD BE BF BG BH BI BJ BL BM BN BO BQ BR BS BT BV BW BY BZ CA CC CD CF CG CH CI CK CL CM CN CO CR CU CV CW CX CY CZ DE DJ DK DM DO DZ EC EE EG EH ER ES ET FI FJ FK FM FO FR GA GB GD GE GF GG GH GI GL GM GN GP GQ GR GS GT GU GW GY HK HM HN HR HT HU ID IE IL IM IN IO IQ IR IS IT JE JM JO JP KE KG KH KI KM KN KP KR KW KY KZ LA LB LC LI LK LR LS LT LU LV LY MA MC MD ME MF MG MH MK ML MM MN MO MP MQ MR MS MT MU MV MW MX MY MZ NA NC NE NF NG NI NL NO NP NR NU NZ OM PA PE PF PG PH PK PL PM PN PR PS PT PW PY QA RE RO RS RU RW SA SB SC SD SE SG SH SI SJ SK SL SM SN SO SR SS ST SV SX SY SZ TC TD TF TG TH TJ TK TL TM TN TO TR TT TV TW TZ UA UG UM US UY UZ VA VC VE VG VI VN VU WF WS XK YE YT ZA ZM ZW".split(" ");
