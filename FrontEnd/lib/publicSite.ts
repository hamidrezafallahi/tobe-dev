import type { Locale } from "@lib/i18n/locale";
import { localeIntlTag } from "@lib/i18n/locale";
import { translate } from "@lib/i18n/messages";
import type {
  ReviewStatus,
  TeachingMode,
} from "@models/index";

/** i18n key for a teaching mode label (site.mode*). */
export function teachingModeKey(mode: TeachingMode | "Any"): string {
  return `site.mode${mode}`;
}

export function reviewStatusKey(status: ReviewStatus): string {
  return `site.status${status}`;
}

export function formatNumber(value: number, locale: Locale): string {
  try {
    return new Intl.NumberFormat(localeIntlTag(locale)).format(value);
  } catch {
    return String(value);
  }
}

/** Tuition: IRR amounts are shown as "۴٬۵۰۰٬۰۰۰ ریال" (fa) / "4,500,000 IRR" (en). */
export function formatFee(
  amount: number | null | undefined,
  currency: string | null | undefined,
  locale: Locale
): string | null {
  if (amount == null) return null;
  const cur = currency || "IRR";
  const unit = cur === "IRR" ? translate(locale, "fmt.rial") : cur;
  return `${formatNumber(amount, locale)} ${unit}`;
}

export function formatDate(iso: string, locale: Locale): string {
  try {
    return new Intl.DateTimeFormat(localeIntlTag(locale), { dateStyle: "medium" }).format(
      new Date(iso)
    );
  } catch {
    return iso;
  }
}
