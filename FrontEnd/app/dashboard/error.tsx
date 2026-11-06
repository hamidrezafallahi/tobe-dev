"use client";

import Link from "next/link";
import { useEffect } from "react";

import { useI18n } from "@lib/i18n/useI18n";

/** A panel page that fails to render; the digest matches the server log and the error text is never shown. */
export default function DashboardError({ error, retry }: { error: Error & { digest?: string }; retry: () => void }) {
  const { t } = useI18n();

  useEffect(() => {
    console.error(error);
  }, [error]);

  return (
    <main className="wrap col gap-m" role="alert" style={{ alignItems: "center", textAlign: "center", paddingBlock: 64 }}>
      <h1 className="h1">{t("errors.client.boundaryTitle")}</h1>
      <p className="lead">{t("errors.client.boundaryBody")}</p>
      {error.digest ? <p className="xs mut ltr">{t("errors.client.tracePrefix", { id: error.digest })}</p> : null}
      <div className="row gap-s">
        <button type="button" className="btn pri" onClick={() => retry()}>
          {t("errors.client.boundaryRetry")}
        </button>
        <Link className="btn sec" href="/dashboard">
          {t("errors.client.boundaryPanel")}
        </Link>
      </div>
    </main>
  );
}
