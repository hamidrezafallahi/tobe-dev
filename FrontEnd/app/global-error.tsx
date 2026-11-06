"use client";

import { useEffect } from "react";

import { localeDir, readStoredLocale } from "@lib/i18n/locale";
import { translate } from "@lib/i18n/messages";

/** Replaces the root layout when that fails, so it brings its own document and no site styles or providers. */
export default function GlobalError({ error, retry }: { error: Error & { digest?: string }; retry: () => void }) {
  const locale = readStoredLocale();

  useEffect(() => {
    console.error(error);
  }, [error]);

  return (
    <html lang={locale} dir={localeDir(locale)}>
      <body style={{ margin: 0, fontFamily: "Vazirmatn, Tahoma, sans-serif", background: "#fff", color: "#0b2340" }}>
        <main role="alert" style={{ maxWidth: 520, margin: "0 auto", padding: "64px 16px", textAlign: "center" }}>
          <h1 style={{ fontSize: 24 }}>{translate(locale, "errors.client.boundaryTitle")}</h1>
          <p style={{ lineHeight: 1.8 }}>{translate(locale, "errors.client.boundaryBody")}</p>
          {error.digest ? (
            <p dir="ltr" style={{ fontSize: 13, opacity: 0.7 }}>
              {translate(locale, "errors.client.tracePrefix", { id: error.digest })}
            </p>
          ) : null}
          <button type="button" onClick={() => retry()} style={{ padding: "10px 20px", font: "inherit", cursor: "pointer" }}>
            {translate(locale, "errors.client.boundaryRetry")}
          </button>
        </main>
      </body>
    </html>
  );
}
