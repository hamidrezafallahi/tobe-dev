"use client";

import { useCallback, useEffect, useState } from "react";

import { useToast } from "@components/ui/overlay";
import { useI18n } from "@lib/i18n/useI18n";
import { PUSH_CHANGED_EVENT, disablePush, enablePush, getPushState, type PushState } from "@lib/push";

/** This device's notification state, kept current across the card, the bell and the settings page. */
export function usePushDevice() {
  const { t } = useI18n();
  const toast = useToast();
  const [state, setState] = useState<PushState | null>(null);
  const [busy, setBusy] = useState(false);

  const refresh = useCallback(async () => {
    const next = await getPushState();
    setState(next);
    return next;
  }, []);

  useEffect(() => {
    let cancelled = false;
    const read = () => {
      void getPushState().then((next) => {
        if (!cancelled) setState(next);
      });
    };
    read();
    window.addEventListener(PUSH_CHANGED_EVENT, read);
    return () => {
      cancelled = true;
      window.removeEventListener(PUSH_CHANGED_EVENT, read);
    };
  }, []);

  const turnOn = useCallback(async () => {
    setBusy(true);
    try {
      const enabled = await enablePush();
      const next = await refresh();
      // Refusing the browser's question is an answer, not a failure; the state already says so.
      if (!enabled && next !== "denied") toast(t("pwa.device.failed"), true);
    } catch {
      toast(t("pwa.device.failed"), true);
    } finally {
      setBusy(false);
    }
  }, [refresh, t, toast]);

  const turnOff = useCallback(async () => {
    setBusy(true);
    try {
      await disablePush();
      await refresh();
    } catch {
      toast(t("pwa.device.failed"), true);
    } finally {
      setBusy(false);
    }
  }, [refresh, t, toast]);

  return { state, busy, turnOn, turnOff };
}
