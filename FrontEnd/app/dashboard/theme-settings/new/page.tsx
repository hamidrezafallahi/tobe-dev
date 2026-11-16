"use client";

import { useState } from "react";

import DashShell from "@components/shell/DashShell";
import ThemeStudio from "@components/settings/ThemeStudio";
import { Empty, LoadingCards } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";
import { DEFAULT_PALETTE, toPalette, toTypography } from "@lib/theme";
import { useApi } from "@lib/useApi";
import { hasDirectorAccess } from "@lib/utils";
import type { ThemeSetting } from "@models/siteContent";
import { useAppSelector } from "@store/index";

/** A new theme; `?from=<id>` starts it as a copy of an existing one. */
export default function NewThemePage() {
  const { t } = useI18n();
  const role = useAppSelector((s) => s.auth.role);
  const director = hasDirectorAccess(role);
  // Read once on the client; the first render is the role check, so server and client markup still match.
  const [from] = useState<number | null>(() => {
    if (typeof window === "undefined") return null;
    const raw = new URLSearchParams(window.location.search).get("from");
    return raw && /^\d+$/.test(raw) ? Number(raw) : null;
  });
  const source = useApi<ThemeSetting>(director && from ? `ThemeSettings/${from}` : null, { id: `theme-${from}` });
  const waiting = from !== null && source.isLoading;

  return (
    <DashShell title={t("theme.new")} back="/dashboard/theme-settings">
      {!director ? (
        <Empty icon="lock" title={t("theme.directorOnlyT")} text={t("theme.directorOnlyS")} />
      ) : waiting ? (
        <LoadingCards n={2} h={260} />
      ) : (
        <ThemeStudio
          key={source.data?.id ?? "blank"}
          initialName={source.data ? t("theme.copyName", { name: source.data.name }) : ""}
          initialPalette={source.data ? toPalette(source.data) : DEFAULT_PALETTE}
          initialTypography={toTypography(source.data)}
        />
      )}
    </DashShell>
  );
}
