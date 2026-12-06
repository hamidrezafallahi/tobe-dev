"use client";

import { useEffect, useState } from "react";

import { Icon } from "@components/ui/kit";
import { useToast } from "@components/ui/overlay";
import { usePushDevice } from "@hooks/usePushDevice";
import { useI18n } from "@lib/i18n/useI18n";
import { INSTALLABLE_EVENT, canInstall, isStandalone, promptInstall, type PushState } from "@lib/push";

type Card = "push" | "ios" | "install";

const DAY_MS = 24 * 60 * 60 * 1000;
/** Notifications are worth asking about again soon; the install invitation can rest. */
const SNOOZE: Record<Card, { key: string; ms: number }> = {
  push: { key: "tobe.appPrompt.push.snoozedUntil", ms: DAY_MS },
  ios: { key: "tobe.appPrompt.snoozedUntil", ms: 14 * DAY_MS },
  install: { key: "tobe.appPrompt.snoozedUntil", ms: 14 * DAY_MS },
};

function isSnoozed(card: Card) {
  try {
    return Number(localStorage.getItem(SNOOZE[card].key) ?? 0) > Date.now();
  } catch {
    return false;
  }
}

function snooze(card: Card) {
  try {
    localStorage.setItem(SNOOZE[card].key, String(Date.now() + SNOOZE[card].ms));
  } catch {
    // Private mode: the card comes back on the next visit.
  }
}

function cardFor(push: PushState | null, installable: boolean): Card | null {
  const offered: Card[] = [];
  if (push === "ask") offered.push("push");
  if (push === "needs-install") offered.push("ios");
  if (installable) offered.push("install");
  return offered.find((card) => !isSnoozed(card)) ?? null;
}

/**
 * The first screen after signing in invites the user to turn notifications on, and to install the app. Chrome and Edge
 * also open their own question by themselves (PwaProvider); Safari and Firefox open it only from a click on this button.
 */
export default function AppPrompt() {
  const { t } = useI18n();
  const toast = useToast();
  const { state: push, busy: pushBusy, turnOn } = usePushDevice();
  const [installable, setInstallable] = useState(false);
  const [hidden, setHidden] = useState(false);
  const [installing, setInstalling] = useState(false);

  useEffect(() => {
    const onInstallable = () => setInstallable(canInstall() && !isStandalone());
    onInstallable();
    window.addEventListener(INSTALLABLE_EVENT, onInstallable);
    return () => window.removeEventListener(INSTALLABLE_EVENT, onInstallable);
  }, []);

  const card = hidden ? null : cardFor(push, installable);
  if (!card) return null;

  const busy = pushBusy || installing;

  const later = () => {
    snooze(card);
    setHidden(true);
  };

  async function accept() {
    if (card === "push") {
      await turnOn();
      return;
    }
    setInstalling(true);
    try {
      await promptInstall();
      setInstallable(canInstall());
    } catch {
      toast(t("pwa.device.failed"), true);
    } finally {
      setInstalling(false);
    }
  }

  return (
    <div className="card s" role="region" aria-label={t(`pwa.${card}.title`)} style={{ marginBottom: 16 }}>
      <div className="flex items-start gap-3">
        <span className="ico">
          <Icon name="bell" size="s" />
        </span>
        <div className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 4 }}>
          <b className="sm">{t(`pwa.${card}.title`)}</b>
          <span className="xs mut">{t(`pwa.${card}.body`)}</span>
          <div className="flex items-center gap-1" style={{ marginTop: 8, flexWrap: "wrap" }}>
            {card === "ios" ? null : (
              <button type="button" className="btn pri sm" disabled={busy} onClick={() => void accept()}>
                {busy ? t("pwa.working") : t(`pwa.${card}.action`)}
              </button>
            )}
            <button type="button" className="btn ghost sm" onClick={later}>
              {t("pwa.later")}
            </button>
          </div>
        </div>
      </div>
    </div>
  );
}
