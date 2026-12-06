"use client";

import Link from "next/link";
import { useEffect } from "react";

import { contactDetails } from "@components/site/contact";
import { Icon } from "@components/ui/kit";
import { clearAllClassroomKickedFlags } from "@lib/classroomKick";
import { useI18n } from "@lib/i18n/useI18n";

export default function ClassroomRemovedPage() {
  const { t } = useI18n();
  useEffect(() => {
    clearAllClassroomKickedFlags();
  }, []);

  return (
    <main style={{ minHeight: "100dvh", display: "grid", placeItems: "center", background: "var(--paper)", padding: 20 }}>
      <div className="card flex flex-col gap-4" style={{ maxWidth: 480, width: "100%", alignItems: "center", textAlign: "center", padding: "36px 28px" }}>
        <span className="ico l bad" style={{ width: 64, height: 64, borderRadius: "50%" }}>
          <Icon name="door" size="l" />
        </span>
        <h1 className="h2">{t("roomPage.removedH")}</h1>
        <p className="mut">{t("roomPage.removedS")}</p>
        <Link className="btn pri block" href="/dashboard/classes">
          {t("roomPage.backClasses")}
        </Link>
        <p className="xs mut">
          {t("roomPage.removedContact")} <b className="tabular-nums">{contactDetails(t).phone}</b>
        </p>
      </div>
    </main>
  );
}
