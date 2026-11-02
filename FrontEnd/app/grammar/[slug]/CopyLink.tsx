"use client";

import { useState } from "react";

import { Icon } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";

export default function CopyLink() {
  const { t } = useI18n();
  const [done, setDone] = useState(false);
  return (
    <button
      type="button"
      className="btn ghost sm"
      onClick={async () => {
        try {
          await navigator.clipboard.writeText(window.location.href);
          setDone(true);
          window.setTimeout(() => setDone(false), 2000);
        } catch {
          /* clipboard blocked: ignore */
        }
      }}
    >
      <Icon name={done ? "check" : "copy"} size="s" />
      {done ? t("lessonPage.copied") : t("lessonPage.copyLink")}
    </button>
  );
}
