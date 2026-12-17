"use client";

import PhoneCountrySelect from "@components/site/PhoneCountrySelect";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { FormEvent, useEffect, useRef, useState } from "react";

import { Field, Icon } from "@components/ui/kit";
import { errorText, failureOf } from "@lib/errors";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction } from "@lib/useApi";
import { clearSession, setSession } from "@store/authSlice";
import { useAppDispatch, useAppSelector } from "@store/index";
import { useAuthReady } from "@store/provider";

const NAME_MAX = 60;

/**
 * Public class link. Signed in: get a pass for the session and go to the normal pre-join screen.
 * Not signed in: enter as a guest with just a name, or sign in first.
 */
export default function JoinClient({ token }: { token: string }) {
  const { t } = useI18n();
  const router = useRouter();
  const dispatch = useAppDispatch();
  const ready = useAuthReady();
  const signedIn = useAppSelector((s) => s.auth.isAuthenticated);
  const isGuest = useAppSelector((s) => s.auth.role === "Guest");
  const { run } = useAction();
  const [error, setError] = useState<string | null>(null);
  const [asGuest, setAsGuest] = useState(false);
  const [firstName, setFirstName] = useState("");
  const [lastName, setLastName] = useState("");
  const [phone, setPhone] = useState("");
  const [phoneCountryCode, setPhoneCountryCode] = useState("IR");
  const [isForeignNational, setIsForeignNational] = useState(false);
  const [busy, setBusy] = useState(false);
  const started = useRef(false);

  useEffect(() => {
    if (!ready || started.current) return;
    if (!signedIn) {
      setAsGuest(true);
      return;
    }
    started.current = true;
    void (async () => {
      const r = await run<{ sessionId: number }>(`LiveSessions/public/${encodeURIComponent(token)}/join`, "POST", {}, undefined, { silent: true });
      if (r.ok && r.data?.sessionId) router.replace(`/classroom/${r.data.sessionId}`);
      else if (r.status === 401) {
        // The saved session had already ended: offer guest entry or sign-in like any visitor.
        dispatch(clearSession());
        setAsGuest(true);
      } else
        setError(
          r.status === 404
            ? t("joinPage.linkGone")
            : r.status === 403
              ? t("joinPage.notAllowed")
              : r.error || t("joinPage.failed")
        );
    })();
  }, [ready, signedIn, token, router, run, dispatch, t]);

  async function joinAsGuest(e: FormEvent) {
    e.preventDefault();
    const fullName = `${firstName.trim()} ${lastName.trim()}`;
    if (!firstName.trim() || !lastName.trim() || !phone.trim()) return;
    setBusy(true);
    setError(null);
    try {
      const res = await fetch("/auth/guest-join", {
        method: "POST",
        credentials: "include",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ token, firstName, lastName, phone, phoneCountryCode, isForeignNational }),
      });
      const data = (await res.json().catch(() => ({}))) as {
        isSuccess?: boolean;
        data?: { sessionId?: number; userId?: string; fullName?: string };
      };
      if (!res.ok || !data.isSuccess || !data.data?.sessionId) {
        setError(
          res.status === 404
            ? t("joinPage.linkGone")
            : res.status === 403
              ? t("joinPage.locked")
              : errorText(failureOf(res.status, data))
        );
        return;
      }
      dispatch(
        setSession({
          role: "Guest",
          user: { id: String(data.data.userId ?? ""), fullName: data.data.fullName || fullName, email: "", role: "Guest" },
        })
      );
      router.replace(`/classroom/${data.data.sessionId}`);
    } catch {
      setError(t("joinPage.network"));
    } finally {
      setBusy(false);
    }
  }

  const loginHref = `/login?next=${encodeURIComponent(`/join/${token}`)}`;
  // A guest's own error still leaves the form, so they can try again once the teacher unlocks the room.
  const showForm = asGuest;
  const title = showForm ? t("joinPage.title") : error ? t("joinPage.failedTitle") : t("joinPage.joining");

  return (
    <main style={{ minHeight: "100dvh", display: "grid", placeItems: "center", background: "var(--paper)", padding: 20 }}>
      <div className="card flex flex-col gap-4" style={{ maxWidth: 480, width: "100%", alignItems: "center", textAlign: "center", padding: "36px 28px" }}>
        <span className={error && !showForm ? "ico l warn" : "ico l"} style={{ width: 64, height: 64, borderRadius: "50%" }}>
          <Icon name={error && !showForm ? "alert" : "video"} size="l" />
        </span>
        <h1 className="h2">{title}</h1>
        {showForm ? (
          <>
            <p className="mut">{t("registration.sub")}</p>
            {error ? (
              <div className="note bad" role="alert" style={{ width: "100%", textAlign: "start" }}>
                <Icon name="alert" />
                <span className="sm">{error}</span>
              </div>
            ) : null}
            <form className="flex flex-col gap-4" style={{ width: "100%", textAlign: "start" }} onSubmit={(e) => void joinAsGuest(e)}>
              <Field label={t("registration.firstName")} htmlFor="guest-name">
                <input
                  id="guest-name"
                  className="inp"
                  name="name"
                  autoComplete="given-name"
                  placeholder={t("joinPage.namePlaceholder")}
                  maxLength={NAME_MAX}
                  value={firstName}
                  onChange={(e) => setFirstName(e.target.value)}
                  required
                  autoFocus
                />
              </Field>
              <Field label={t("registration.lastName")}>
                <input className="inp" value={lastName} onChange={e => setLastName(e.target.value)} maxLength={NAME_MAX} required autoComplete="family-name" />
              </Field>
              <Field label={t("registration.phone")}>
                <PhoneCountrySelect value={phoneCountryCode} onChange={setPhoneCountryCode} />
                <input className="inp ltr" type="tel" value={phone} onChange={e => setPhone(e.target.value)} required maxLength={128} autoComplete="tel" />
              </Field>
              <label className="flex gap-2"><input type="checkbox" checked={isForeignNational} onChange={e => setIsForeignNational(e.target.checked)} />{t("identityAdmin.foreignNational")}</label>
              <button type="submit" className="btn pri block" disabled={busy || !firstName.trim() || !lastName.trim() || !phone.trim()}>
                <Icon name="video" size="s" />
                {busy ? t("joinPage.entering") : t("joinPage.asGuest")}
              </button>
            </form>
            <p className="sm mut">
              {t("joinPage.haveAccount")}{" "}
              <Link className="lnk" href={loginHref}>
                {t("joinPage.signIn")}
              </Link>
            </p>
          </>
        ) : (
          <>
            <p className="mut">{error ?? t("joinPage.wait")}</p>
            {error ? (
              <Link className="btn pri block" href={isGuest ? "/" : "/dashboard"}>
                {isGuest ? t("joinPage.backSite") : t("joinPage.backDashboard")}
              </Link>
            ) : null}
          </>
        )}
      </div>
    </main>
  );
}
