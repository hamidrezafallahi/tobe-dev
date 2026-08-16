"use client";

import { Provider } from "react-redux";
import { PersistGate } from "redux-persist/integration/react";

import { I18nProvider } from "@lib/i18n/useI18n";
import { persistor, store } from "@store/index";

export default function ReduxProvider({
  children,
}: {
  children: React.ReactNode;
}) {
  return (
    <Provider store={store}>
      <PersistGate
        loading={
          <div
            role="status"
            aria-label="Loading"
            className="flex min-h-screen items-center justify-center bg-[var(--color-surface)]"
          >
            <div
              className="h-12 w-12 animate-spin rounded-full border-2 border-[var(--color-teal)] border-t-transparent"
              aria-hidden
            />
          </div>
        }
        persistor={persistor}
      >
        <I18nProvider>{children}</I18nProvider>
      </PersistGate>
    </Provider>
  );
}
