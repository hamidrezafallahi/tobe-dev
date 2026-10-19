"use client";

import { Provider } from "react-redux";

import { ToastProvider } from "@components/ui/overlay";
import { I18nProvider } from "@lib/i18n/useI18n";
import { store, useAppSelector } from "@store/index";

// Children render immediately (no PersistGate) so server HTML carries the real page content for
// SEO; components that need the persisted session wait for useAuthReady().
export default function ReduxProvider({ children }: { children: React.ReactNode }) {
  return (
    <Provider store={store}>
      <I18nProvider>
        <ToastProvider>{children}</ToastProvider>
      </I18nProvider>
    </Provider>
  );
}

/** True once redux-persist has restored the saved session on the client. */
export function useAuthReady(): boolean {
  return useAppSelector((s) => Boolean((s.auth as { _persist?: { rehydrated?: boolean } })._persist?.rehydrated));
}
