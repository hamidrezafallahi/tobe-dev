"use client";

import { useRouter } from "next/navigation";
import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from "react";

import { formatterFor, type Formatter } from "@lib/i18n/format";
import { applyDocumentLocale, localeDir, type Locale, persistLocale } from "@lib/i18n/locale";
import { translate, type MessageKey, type MessageVars } from "@lib/i18n/messages";

export type TFunction = (path: MessageKey, vars?: MessageVars) => string;

type I18nContextValue = Formatter & {
  locale: Locale;
  dir: "rtl" | "ltr";
  setLocale: (locale: Locale) => void;
  t: TFunction;
};

const I18nContext = createContext<I18nContextValue | null>(null);

/**
 * Holds the UI language. The first value comes from the server (the li_locale cookie read in the root layout), so
 * the server HTML and the first client render agree; switching writes the cookie and refreshes the server
 * components so they render in the new language too.
 */
export function I18nProvider({ initialLocale, children }: { initialLocale: Locale; children: ReactNode }) {
  const [locale, setLocaleState] = useState<Locale>(initialLocale);
  const router = useRouter();

  useEffect(() => {
    applyDocumentLocale(locale);
  }, [locale]);

  const setLocale = useCallback(
    (next: Locale) => {
      setLocaleState(next);
      persistLocale(next);
      applyDocumentLocale(next);
      router.refresh();
    },
    [router]
  );

  const t = useCallback<TFunction>((path, vars) => translate(locale, path, vars), [locale]);

  const value = useMemo(
    () => ({ ...formatterFor(locale), locale, dir: localeDir(locale), setLocale, t }),
    [locale, setLocale, t]
  );

  return <I18nContext.Provider value={value}>{children}</I18nContext.Provider>;
}

export function useI18n(): I18nContextValue {
  const ctx = useContext(I18nContext);
  if (!ctx) {
    throw new Error("useI18n must be used within I18nProvider");
  }
  return ctx;
}
