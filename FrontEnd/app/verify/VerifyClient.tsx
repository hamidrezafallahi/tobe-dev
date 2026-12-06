"use client";

import { useSearchParams } from "next/navigation";
import { useEffect, useState } from "react";

import { Field, Icon, Logo, Pill, cx } from "@components/ui/kit";
import { browserApiBaseUrl } from "@lib/api";
import { useI18n } from "@lib/i18n/useI18n";
import type { CertificatePublicVerify } from "@models/index";

export default function VerifyClient() {
  const { t, num, digits, pct, fmtDate } = useI18n();
  const sp = useSearchParams();
  const [serial, setSerial] = useState("");
  const [hash, setHash] = useState("");
  const [showHash, setShowHash] = useState(false);
  const [busy, setBusy] = useState(false);
  const [result, setResult] = useState<CertificatePublicVerify | null>(null);
  const [notFound, setNotFound] = useState(false);
  const [netError, setNetError] = useState(false);

  async function verify(code: string, fp: string) {
    setResult(null);
    setNotFound(false);
    setNetError(false);
    if (!code.trim()) return;
    setBusy(true);
    try {
      const params = new URLSearchParams({ serial: code.trim() });
      if (fp.trim()) params.set("hash", fp.trim());
      const res = await fetch(`${browserApiBaseUrl}/Certificates/verify?${params.toString()}`, { credentials: "include" });
      const json = (await res.json()) as { isSuccess?: boolean; data?: CertificatePublicVerify };
      if (res.status >= 500) setNetError(true);
      else if (!res.ok || !json.isSuccess || !json.data) setNotFound(true);
      else setResult(json.data);
    } catch {
      setNetError(true);
    } finally {
      setBusy(false);
    }
  }

  useEffect(() => {
    const s = sp.get("serial");
    if (s) {
      setSerial(s);
      void verify(s, sp.get("hash") ?? "");
    }
  }, [sp]);

  return (
    <>
      <form
        className="card raise flex flex-col gap-4"
        onSubmit={(e) => {
          e.preventDefault();
          void verify(serial, hash);
        }}
      >
        <div className="flex items-center gap-2 m-col" style={{ alignItems: "flex-end" }}>
          <div className="min-w-0 flex-1">
            <Field label={t("verifyPage.serial")}>
              <input
                className={cx("inp ltr", notFound && "err")}
                placeholder="ATT-20260815-AB12CD34"
                value={serial}
                onChange={(e) => setSerial(e.target.value)}
                autoComplete="off"
                spellCheck={false}
                required
              />
            </Field>
          </div>
          <button type="submit" className="btn pri" style={{ height: 46 }} disabled={busy}>
            {busy ? t("verifyPage.checking") : t("verifyPage.check")}
          </button>
        </div>
        <button type="button" className="lnk sm" style={{ alignSelf: "flex-start" }} onClick={() => setShowHash((s) => !s)} aria-expanded={showHash}>
          <Icon name={showHash ? "chevU" : "chevD"} size="s" />
          {t("verifyPage.fingerprintToggle")}
        </button>
        {showHash ? (
          <Field label={t("verifyPage.fingerprint")} hint={t("verifyPage.fingerprintHint")}>
            <input className="inp ltr" value={hash} onChange={(e) => setHash(e.target.value)} placeholder={t("verifyPage.fingerprintPlaceholder")} spellCheck={false} />
          </Field>
        ) : null}
      </form>

      {netError ? (
        <div className="note bad" role="alert">
          <Icon name="alert" />
          <span className="sm">{t("verifyPage.network")}</span>
        </div>
      ) : null}

      {notFound ? (
        <div className="note bad" role="alert">
          <Icon name="alert" />
          <div className="flex flex-col gap-1">
            <b>{t("verifyPage.notFound")}</b>
            <span className="sm">{t("verifyPage.notFoundHint")}</span>
          </div>
        </div>
      ) : null}

      {result ? (
        <div className="flex flex-col gap-4" role="status">
          <div className="note ok">
            <Icon name="checkC" />
            <b>{result.valid ? t("verifyPage.valid") : t("verifyPage.invalid")}</b>
          </div>
          <div className="card raise flex flex-col gap-6" style={{ borderTop: "6px solid var(--teal)" }}>
            <div className="flex items-center justify-between flex-wrap gap-4">
              <Logo href={null} />
              <Pill tone="teal">{result.type === "Completion" ? t("verifyPage.completion") : t("verifyPage.attendanceCert")}</Pill>
            </div>
            <div className="flex flex-col gap-1">
              <span className="xs mut">{t("verifyPage.issuedTo")}</span>
              <b className="h1">{result.studentName}</b>
              <span className="sm mut">
                {t("verifyPage.forCourse")} <b style={{ color: "var(--ink)" }}>{result.classTitle}</b>
              </span>
            </div>
            <div className="grid grid-cols-2 gap-3 desktop:grid-cols-4">
              <div className="well flex flex-col gap-3" style={{ gap: 0 }}>
                <span className="xs mut">{t("verifyPage.issuedAt")}</span>
                <b className="tabular-nums">{fmtDate(result.issuedAt)}</b>
              </div>
              <div className="well flex flex-col gap-3" style={{ gap: 0 }}>
                <span className="xs mut">{t("verifyPage.attendance")}</span>
                <b className="tabular-nums">{pct(result.attendancePercent)}</b>
              </div>
              {result.finalPercent != null ? (
                <div className="well flex flex-col gap-3" style={{ gap: 0 }}>
                  <span className="xs mut">{t("verifyPage.finalGrade")}</span>
                  <b className="tabular-nums">{t("verifyPage.outOf100", { value: num(result.finalPercent) })}</b>
                </div>
              ) : null}
            </div>
            <div className="flex items-center justify-between flex-wrap gap-2 xs mut">
              <span className="ltr tabular-nums">{digits(result.serialNumber)}</span>
              {result.hashMatches === true ? (
                <Pill tone="ok" icon="check">
                  {t("verifyPage.hashMatch")}
                </Pill>
              ) : result.hashMatches === false ? (
                <Pill tone="bad" icon="alert">
                  {t("verifyPage.hashMismatch")}
                </Pill>
              ) : null}
            </div>
          </div>
        </div>
      ) : null}
    </>
  );
}
