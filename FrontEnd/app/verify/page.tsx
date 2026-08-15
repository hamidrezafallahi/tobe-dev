"use client";

import { FormEvent, Suspense, useMemo, useState } from "react";
import { useSearchParams } from "next/navigation";

import Button from "@components/atoms/Button";
import Input from "@components/atoms/Input";
import PublicLayout from "@components/templates/PublicLayout";
import { browserApiBaseUrl } from "@lib/api";
import { localeIntlTag } from "@lib/i18n/locale";
import { useI18n } from "@lib/i18n/useI18n";
import type { CertificatePublicVerify } from "@models/index";

function VerifyCertificateForm() {
  const searchParams = useSearchParams();
  const { t, locale } = useI18n();
  const initialSerial = searchParams.get("serial")?.trim() ?? "";
  const initialHash = searchParams.get("hash")?.trim() ?? "";

  const [serial, setSerial] = useState(initialSerial);
  const [hash, setHash] = useState(initialHash);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [result, setResult] = useState<CertificatePublicVerify | null>(null);

  const hashHint = useMemo(() => {
    if (!result) return null;
    if (result.hashMatches === true) return t("verify.hashMatch");
    if (result.hashMatches === false) return t("verify.hashMismatch");
    return null;
  }, [result, t]);

  function typeLabel(type: string) {
    switch (type) {
      case "Attendance":
        return t("verify.typeAttendance");
      case "Completion":
        return t("verify.typeCompletion");
      default:
        return type;
    }
  }

  function formatIssued(value: string) {
    const d = new Date(value);
    if (Number.isNaN(d.getTime())) return value;
    return new Intl.DateTimeFormat(localeIntlTag(locale), {
      dateStyle: "medium",
      timeStyle: "short",
    }).format(d);
  }

  async function onVerify(e: FormEvent) {
    e.preventDefault();
    setError("");
    setResult(null);
    const code = serial.trim();
    if (!code) {
      setError(t("verify.serialRequired"));
      return;
    }

    setBusy(true);
    try {
      const params = new URLSearchParams();
      params.set("serial", code);
      if (hash.trim()) params.set("hash", hash.trim());
      const res = await fetch(
        `${browserApiBaseUrl}/Certificates/verify?${params.toString()}`,
        { credentials: "include" }
      );
      const json = (await res.json()) as {
        isSuccess?: boolean;
        error?: string;
        data?: CertificatePublicVerify;
      };
      if (!res.ok || !json.isSuccess || !json.data) {
        setError(json.error || t("verify.notFound"));
        return;
      }
      setResult(json.data);
    } catch {
      setError(t("verify.networkError"));
    } finally {
      setBusy(false);
    }
  }

  return (
    <>
      <form
        onSubmit={onVerify}
        className="space-y-3 rounded-2xl border border-[var(--color-border)] bg-white p-5"
      >
        <Input
          label={t("verify.serial")}
          value={serial}
          onChange={(e) => setSerial(e.target.value)}
          placeholder={t("verify.serialPlaceholder")}
          autoComplete="off"
        />
        <Input
          label={t("verify.hash")}
          value={hash}
          onChange={(e) => setHash(e.target.value)}
          placeholder={t("verify.hashPlaceholder")}
          autoComplete="off"
        />
        <Button type="submit" disabled={busy} className="w-full">
          {busy ? t("verify.submitting") : t("verify.submit")}
        </Button>
      </form>

      {error ? (
        <p className="mt-4 text-sm text-[var(--color-danger)]">{error}</p>
      ) : null}

      {result?.valid ? (
        <div className="mt-6 space-y-2 rounded-2xl border border-emerald-200 bg-emerald-50/60 p-5 text-sm">
          <p className="font-semibold text-emerald-900">{t("verify.valid")}</p>
          <p>
            <span className="text-[var(--color-ink-muted)]">{t("verify.type")}: </span>
            {typeLabel(result.type)}
          </p>
          <p>
            <span className="text-[var(--color-ink-muted)]">{t("verify.student")}: </span>
            {result.studentName}
          </p>
          <p>
            <span className="text-[var(--color-ink-muted)]">{t("verify.class")}: </span>
            {result.classTitle}
          </p>
          <p>
            <span className="text-[var(--color-ink-muted)]">{t("verify.serialLabel")}: </span>
            <span className="font-mono text-xs">{result.serialNumber}</span>
          </p>
          <p>
            <span className="text-[var(--color-ink-muted)]">{t("verify.issuedAt")}: </span>
            {formatIssued(result.issuedAt)}
          </p>
          <p>
            <span className="text-[var(--color-ink-muted)]">{t("verify.attendance")}: </span>
            {result.attendancePercent}%
            {result.finalPercent != null
              ? ` · ${t("verify.finalGrade")}: ${result.finalPercent}%`
              : ""}
          </p>
          <p className="font-mono text-xs text-[var(--color-ink-muted)]">
            {t("verify.fingerprint")}: {result.payloadFingerprint}
          </p>
          {hashHint ? (
            <p
              className={
                result.hashMatches
                  ? "text-emerald-800"
                  : "text-[var(--color-danger)]"
              }
            >
              {hashHint}
            </p>
          ) : null}
        </div>
      ) : null}
    </>
  );
}

export default function VerifyCertificatePage() {
  const { t } = useI18n();
  return (
    <PublicLayout>
      <div className="mx-auto max-w-xl px-4 py-12">
        <h1 className="mb-2 font-[family-name:var(--font-display)] text-3xl font-bold text-[var(--color-navy)]">
          {t("verify.title")}
        </h1>
        <p className="mb-6 text-sm text-[var(--color-ink-muted)]">
          {t("verify.subtitle")}
        </p>
        <Suspense fallback={<p className="text-sm text-[var(--color-ink-muted)]">{t("verify.loading")}</p>}>
          <VerifyCertificateForm />
        </Suspense>
      </div>
    </PublicLayout>
  );
}
