"use client";

import { useEffect, useState } from "react";

import { useToast } from "@components/ui/overlay";
import { useI18n } from "@lib/i18n/useI18n";
import { disablePush, enablePush, getPushState, type PushState } from "@lib/push";

/** The device's notification switch, at the foot of the bell menu. */
export default function PushToggle() {
  const { t } = useI18n();
  const toast = useToast();
  const [state, setState] = useState<PushState | null>(null);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    let cancelled = false;
    void getPushState().then((next) => {
      if (!cancelled) setState(next);
    });
    return () => {
      cancelled = true;
    };
  }, []);

  if (!state || state === "unsupported") return null;

  async function flip() {
    setBusy(true);
    try {
      if (state === "on") await disablePush();
      else if (!(await enablePush())) toast(t("pwa.device.failed"), true);
      setState(await getPushState());
    } catch {
      toast(t("pwa.device.failed"), true);
    } finally {
      setBusy(false);
    }
  }

  const canFlip = state === "on" || state === "off" || state === "ask";
  return (
    <div className="row between" style={{ padding: "12px 16px", borderTop: "1px solid var(--line-2)", gap: 12 }}>
      <span className="xs mut">{t(`pwa.device.${state}`)}</span>
      {canFlip ? (
        <button type="button" className="lnk sm" style={{ flex: "none" }} disabled={busy} onClick={() => void flip()}>
          {t(state === "on" ? "pwa.device.turnOff" : "pwa.device.turnOn")}
        </button>
      ) : null}
    </div>
  );
}
