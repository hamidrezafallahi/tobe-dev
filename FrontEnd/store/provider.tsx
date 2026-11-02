"use client";

import { Provider } from "react-redux";

import { ToastProvider } from "@components/ui/overlay";
import type { Locale } from "@lib/i18n/locale";
import { I18nProvider } from "@lib/i18n/useI18n";
import { serverState, store, useAppSelector } from "@store/index";

// Children render immediately (no PersistGate) so server HTML carries the real page content for
// SEO. While React hydrates, selectors read serverState (signed out, as on the server) instead of
// the session redux-persist has usually restored by then; React re-renders with the session right
// after. Components that need the session wait for useAuthReady().
export default function ReduxProvider({ locale, children }: { locale: Locale; children: React.ReactNode }) {
  return (
    <Provider store={store} serverState={serverState}>
      <I18nProvider initialLocale={locale}>
        <ToastProvider>{children}</ToastProvider>
      </I18nProvider>
    </Provider>
  );
}

/** True once redux-persist has restored the saved session on the client; false on the server and while hydrating. */
export function useAuthReady(): boolean {
  return useAppSelector((s) => Boolean((s.auth as { _persist?: { rehydrated?: boolean } })._persist?.rehydrated));
}
