"use client";

import { Icon } from "@components/ui/kit";
import { usePushDevice } from "@hooks/usePushDevice";
import { useI18n } from "@lib/i18n/useI18n";
import { hasStaffAccess } from "@lib/utils";
import { useAppSelector } from "@store/index";

/** The device's notification switch, at the foot of the bell menu. Always says why when it can't be turned on. */
export default function PushToggle() {
  const { t } = useI18n();
  const role = useAppSelector((s) => s.auth.role);
  const { state, busy, turnOn, turnOff } = usePushDevice();

  if (!state) return null;

  const frame = { padding: "12px 16px", borderTop: "1px solid var(--line-2)" };

  if (state === "ask" || state === "off") {
    return (
      <div className="flex flex-col gap-1" style={frame}>
        <span className="xs mut">{t(`pwa.device.${state}`)}</span>
        <button type="button" className="btn pri sm" disabled={busy} onClick={() => void turnOn()}>
          <Icon name="bell" size="s" />
          {busy ? t("pwa.working") : t(state === "off" ? "pwa.device.turnOn" : "pwa.device.request")}
        </button>
      </div>
    );
  }

  if (state === "on") {
    return (
      <div className="flex items-center gap-3 justify-between" style={{ ...frame, gap: 12 }}>
        <span className="xs mut">{t("pwa.device.on")}</span>
        <button type="button" className="lnk sm" style={{ flex: "none" }} disabled={busy} onClick={() => void turnOff()}>
          {t("pwa.device.turnOff")}
        </button>
      </div>
    );
  }

  return (
    <div className="flex flex-col gap-1" style={frame}>
      <span className="xs mut">{t(`pwa.device.${state}`)}</span>
      {state === "unavailable" && hasStaffAccess(role) ? <span className="xs faint">{t("pwa.device.adminHint")}</span> : null}
    </div>
  );
}
