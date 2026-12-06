"use client";

import { useState } from "react";

import PushToggle from "@components/pwa/PushToggle";
import DashShell from "@components/shell/DashShell";
import { ErrorNote, Icon, LoadingCards, PageHead, Switch, type IconName } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import type { NotificationCategory, NotificationPreferenceItem } from "@models/index";

const ICONS: Record<NotificationCategory, IconName> = {
  Classes: "video",
  Homework: "inbox",
  Billing: "card",
  Enrollment: "users",
  Admin: "note",
};

/** Each user's device notification switches, one per category; the bell keeps everything either way. */
export default function NotificationSettingsPage() {
  const { t } = useI18n();
  const { data, error, isLoading, refetch } = useApi<NotificationPreferenceItem[]>("Notifications/preferences", { id: "notif-prefs" });
  const { run } = useAction();
  // Shown until the server answers; a failed save falls back to what the server still holds.
  const [saving, setSaving] = useState<Partial<Record<NotificationCategory, boolean>>>({});

  async function flip(category: NotificationCategory, pushEnabled: boolean) {
    if (saving[category] !== undefined) return;
    setSaving((s) => ({ ...s, [category]: pushEnabled }));
    await run("Notifications/preferences", "PUT", { category, pushEnabled });
    await refetch();
    setSaving((s) => {
      const next = { ...s };
      delete next[category];
      return next;
    });
  }

  return (
    <DashShell title={t("notif.settings")}>
      <PageHead title={t("notif.settings")} sub={t("notif.prefs.sub")} />
      {isLoading ? (
        <LoadingCards n={3} />
      ) : error ? (
        <ErrorNote text={error} onRetry={() => void refetch()} />
      ) : (
        <div className="flex flex-col gap-4">
          <section className="card" style={{ padding: 0 }}>
            {(data ?? []).map((item) => {
              const label = t(`notif.prefs.cat.${item.category}.label`);
              return (
                <div key={item.category} className="flex items-center gap-3 justify-between" style={{ padding: "14px 16px", borderBottom: "1px solid var(--line-2)", gap: 12 }}>
                  <span className="ico">
                    <Icon name={ICONS[item.category]} size="s" />
                  </span>
                  <span className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 2 }}>
                    <b className="sm">{label}</b>
                    <span className="xs mut">{t(`notif.prefs.cat.${item.category}.hint`)}</span>
                  </span>
                  <Switch label={label} on={saving[item.category] ?? item.pushEnabled} onChange={(on) => void flip(item.category, on)} />
                </div>
              );
            })}
            <PushToggle />
          </section>
          <div className="note navy">
            <Icon name="info" />
            <span className="flex flex-col gap-3" style={{ gap: 2 }}>
              <b className="sm">{t("notif.prefs.alwaysT")}</b>
              <span className="sm">{t("notif.prefs.alwaysS")}</span>
            </span>
          </div>
        </div>
      )}
    </DashShell>
  );
}
