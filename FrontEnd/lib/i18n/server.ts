import { cookies } from "next/headers";
import { cache } from "react";

import { formatterFor } from "@lib/i18n/format";
import { DEFAULT_LOCALE, isLocale, LOCALE_COOKIE_NAME, localeDir, type Locale } from "@lib/i18n/locale";
import { translate, type MessageKey, type MessageVars } from "@lib/i18n/messages";

/**
 * The visitor's language for server components: the li_locale cookie the language switch writes, Persian when it
 * is missing (crawlers send no cookie, so search engines always get the Persian page). Reading the cookie renders
 * the page per request; API data keeps its own fetch cache (serverGet's revalidate).
 */
export const getLocale = cache(async (): Promise<Locale> => {
  const value = (await cookies()).get(LOCALE_COOKIE_NAME)?.value;
  return isLocale(value) ? value : DEFAULT_LOCALE;
});

/** Server counterpart of useI18n(): locale, dir, t() and the locale's number/date formatters. */
export async function getI18n() {
  const locale = await getLocale();
  return {
    locale,
    dir: localeDir(locale),
    t: (path: MessageKey, vars?: MessageVars) => translate(locale, path, vars),
    ...formatterFor(locale),
  };
}
