"use client";

import { useSearchParams } from "next/navigation";
import { useEffect, useState } from "react";

import { Field, Icon, Logo, Pill, cx } from "@components/ui/kit";
import { dateFa, fa, faT } from "@lib/fa";
import { browserApiBaseUrl } from "@lib/api";
import type { CertificatePublicVerify } from "@models/index";

export default function VerifyClient() {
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
      if (!res.ok || !json.isSuccess || !json.data) setNotFound(true);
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
        className="card raise col gap-m"
        onSubmit={(e) => {
          e.preventDefault();
          void verify(serial, hash);
        }}
      >
        <div className="row gap-s m-col" style={{ alignItems: "flex-end" }}>
          <div className="grow">
            <Field label="کد سریال">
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
            {busy ? "در حال بررسی…" : "بررسی اعتبار"}
          </button>
        </div>
        <button type="button" className="lnk sm" style={{ alignSelf: "flex-start" }} onClick={() => setShowHash((s) => !s)} aria-expanded={showHash}>
          <Icon name={showHash ? "chevU" : "chevD"} size="s" />
          اثر انگشت داده (اختیاری)
        </button>
        {showHash ? (
          <Field label="اثر انگشت" hint="اگر روی گواهی چاپ شده، برای اطمینان بیشتر وارد کنید.">
            <input className="inp ltr" value={hash} onChange={(e) => setHash(e.target.value)} placeholder="برای ضدجعل ساده" spellCheck={false} />
          </Field>
        ) : null}
      </form>

      {netError ? (
        <div className="note bad" role="alert">
          <Icon name="alert" />
          <span className="sm">ارتباط با سرور برقرار نشد. اتصال اینترنت را بررسی و دوباره تلاش کنید.</span>
        </div>
      ) : null}

      {notFound ? (
        <div className="note bad" role="alert">
          <Icon name="alert" />
          <div className="col gap-xs">
            <b>گواهی با این کد پیدا نشد.</b>
            <span className="sm">کد را دوباره با گواهی مقایسه کنید: حروف انگلیسی بزرگ و خط تیره‌ها مهم‌اند. مثال: ATT-20260815-AB12CD34</span>
          </div>
        </div>
      ) : null}

      {result ? (
        <div className="col gap-m" role="status">
          <div className="note ok">
            <Icon name="checkC" />
            <b>{result.valid ? "این گواهی معتبر است." : "این گواهی معتبر نیست."}</b>
          </div>
          <div className="card raise col gap-l" style={{ borderTop: "6px solid var(--teal)" }}>
            <div className="row between wrap-r gap-m">
              <Logo href={null} />
              <Pill tone="teal">{result.type === "Completion" ? "گواهی پایان دوره" : "گواهی حضور"}</Pill>
            </div>
            <div className="col gap-xs">
              <span className="xs mut">این گواهی به</span>
              <b className="h1">{result.studentName}</b>
              <span className="sm mut">
                برای دورهٔ <b style={{ color: "var(--ink)" }}>{result.classTitle}</b>
              </span>
            </div>
            <div className="g" style={{ ["--c" as string]: 4, ["--ct" as string]: 2, ["--cm" as string]: 2, gap: 12 }}>
              <div className="well col" style={{ gap: 0 }}>
                <span className="xs mut">تاریخ صدور</span>
                <b className="num">{dateFa(result.issuedAt)}</b>
              </div>
              <div className="well col" style={{ gap: 0 }}>
                <span className="xs mut">حضور</span>
                <b className="num">٪{fa(result.attendancePercent)}</b>
              </div>
              {result.finalPercent != null ? (
                <div className="well col" style={{ gap: 0 }}>
                  <span className="xs mut">نمرهٔ نهایی</span>
                  <b className="num">{fa(result.finalPercent)} از ۱۰۰</b>
                </div>
              ) : null}
            </div>
            <div className="row between wrap-r gap-s xs mut">
              <span className="ltr num">{faT(result.serialNumber)}</span>
              {result.hashMatches === true ? (
                <Pill tone="ok" icon="check">
                  اثر انگشت داده مطابقت دارد
                </Pill>
              ) : result.hashMatches === false ? (
                <Pill tone="bad" icon="alert">
                  اثر انگشت مطابقت ندارد
                </Pill>
              ) : null}
            </div>
          </div>
        </div>
      ) : null}
    </>
  );
}
