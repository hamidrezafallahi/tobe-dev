"use client";

import { useEffect, useState } from "react";

import { Icon } from "@components/ui/kit";
import { useToast } from "@components/ui/overlay";
import { useI18n } from "@lib/i18n/useI18n";
import { INSTALLABLE_EVENT, canInstall, enablePush, getPushState, isStandalone, promptInstall, type PushState } from "@lib/push";

const SNOOZE_KEY = "tobe.appPrompt.snoozedUntil";
const SNOOZE_MS = 14 * 24 * 60 * 60 * 1000;

function isSnoozed() {
  try {
    return Number(localStorage.getItem(SNOOZE_KEY) ?? 0) > Date.now();
  } catch {
    return false;
  }
}

function snooze() {
  try {
    localStorage.setItem(SNOOZE_KEY, String(Date.now() + SNOOZE_MS));
  } catch {
    // Private mode: the card comes back on the next visit.
  }
}

type Card = "push" | "ios" | "install";

function cardFor(push: PushState | null, installable: boolean): Card | null {
  if (push === "ask") return "push";
  if (push === "needs-install") return "ios";
  if (installable) return "install";
  return null;
}

/**
 * The first screen after signing in invites the user to turn notifications on, and to install the app. The browser's
 * permission question opens from the button here: browsers block or hide one that appears without a click.
 */
export default function AppPrompt() {
  const { t } = useI18n();
  const toast = useToast();
  const [push, setPush] = useState<PushState | null>(null);
  const [installable, setInstallable] = useState(false);
  const [dismissed, setDismissed] = useState(true);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    let cancelled = false;
    setDismissed(isSnoozed());
    void getPushState().then((state) => {
      if (!cancelled) setPush(state);
    });
    const onInstallable = () => setInstallable(canInstall() && !isStandalone());
    onInstallable();
    window.addEventListener(INSTALLABLE_EVENT, onInstallable);
    return () => {
      cancelled = true;
      window.removeEventListener(INSTALLABLE_EVENT, onInstallable);
    };
  }, []);

  const card = dismissed ? null : cardFor(push, installable);
  if (!card) return null;

  const later = () => {
    snooze();
    setDismissed(true);
  };

  async function accept() {
    setBusy(true);
    try {
      if (card === "push") {
        const enabled = await enablePush();
        const state = await getPushState();
        setPush(state);
        // Refusing the browser's question is an answer, not a failure; the card goes away by itself then.
        if (!enabled && state !== "denied") toast(t("pwa.device.failed"), true);
      } else {
        await promptInstall();
        setInstallable(canInstall());
      }
    } catch {
      toast(t("pwa.device.failed"), true);
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="card s" role="region" aria-label={t(`pwa.${card}.title`)} style={{ marginBottom: 16 }}>
      <div className="row top">
        <span className="ico">
          <Icon name="bell" size="s" />
        </span>
        <div className="col grow" style={{ gap: 4 }}>
          <b className="sm">{t(`pwa.${card}.title`)}</b>
          <span className="xs mut">{t(`pwa.${card}.body`)}</span>
          <div className="row gap-xs" style={{ marginTop: 8, flexWrap: "wrap" }}>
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
