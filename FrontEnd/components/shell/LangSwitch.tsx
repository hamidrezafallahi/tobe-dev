"use client";

import { Icon, cx } from "@components/ui/kit";
import type { Locale } from "@lib/i18n/locale";
import { useI18n } from "@lib/i18n/useI18n";

/** fa ⇄ en toggle (P089). Flips document dir; shell labels come from the i18n dictionary. */
export default function LangSwitch({ className }: { className?: string }) {
  const { locale, setLocale, t } = useI18n();
  return (
    <button
      type="button"
      className={cx("langsw", className)}
      onClick={() => setLocale((locale === "fa" ? "en" : "fa") as Locale)}
      aria-label={t("lang.switch")}
      title={t("lang.switch")}
    >
      <Icon name="globe" size="s" />
      {locale === "fa" ? "EN" : "فا"}
    </button>
  );
}
