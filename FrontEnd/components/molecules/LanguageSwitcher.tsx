"use client";

import Button from "@components/atoms/Button";
import { useI18n } from "@lib/i18n/useI18n";
import type { Locale } from "@lib/i18n/locale";

export default function LanguageSwitcher({ className }: { className?: string }) {
  const { locale, setLocale, t } = useI18n();

  function toggle() {
    const next: Locale = locale === "fa" ? "en" : "fa";
    setLocale(next);
  }

  return (
    <Button
      type="button"
      variant="outline"
      size="sm"
      className={className}
      onClick={toggle}
      aria-label={t("lang.switch")}
      title={t("lang.switch")}
    >
      {locale === "fa" ? t("lang.en") : t("lang.fa")}
    </Button>
  );
}
