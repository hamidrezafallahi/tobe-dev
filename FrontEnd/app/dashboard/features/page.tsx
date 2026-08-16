"use client";

import DashboardLayout from "@components/templates/DashboardLayout";
import { useI18n } from "@lib/i18n/useI18n";
import { hasDeveloperAccess } from "@lib/utils";
import { useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

type FeatureItem = {
  name: string;
  configKey: string;
  value: string;
};

type InstituteFeatures = {
  source: string;
  activateOnPay: boolean;
  onlineGatewayEnabled: boolean;
  emailNotifications: boolean;
  rateLimitingEnabled: boolean;
  certificateMinAttendancePercent: number;
  certificateMinFinalPercent: number;
  items: FeatureItem[];
};

export default function DashboardFeaturesPage() {
  const role = useAppSelector((s) => s.auth.role);
  const canView = hasDeveloperAccess(role);
  const { t } = useI18n();
  const { data, isLoading, isError, refetch } = useGetData<InstituteFeatures>({
    url: "Features",
    skip: !canView,
    id: "institute-features",
  });

  const items = Array.isArray(data?.data?.items) ? data.data.items : [];
  const source = data?.data?.source ?? "config";

  if (!canView) {
    return (
      <DashboardLayout title={t("features.title")}>
        <p className="text-sm text-[var(--color-ink-muted)]">{t("features.denied")}</p>
      </DashboardLayout>
    );
  }

  return (
    <DashboardLayout title={t("features.title")}>
      <div className="space-y-4">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <p className="text-sm text-[var(--color-ink-muted)]">
            {t("features.intro")} {t("features.source")}: <span className="font-medium text-[var(--color-ink)]">{source}</span>
            . {t("features.restartHint")}
          </p>
          <button
            type="button"
            className="rounded-lg border border-[var(--color-border)] bg-white px-3 py-1.5 text-sm hover:bg-black/5 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--color-teal)]"
            onClick={() => void refetch?.()}
          >
            {t("features.refresh")}
          </button>
        </div>

        {isLoading ? (
          <p className="text-sm text-[var(--color-ink-muted)]">{t("features.loading")}</p>
        ) : null}
        {isError ? (
          <p className="text-sm text-red-600" role="alert">
            {t("features.error")}
          </p>
        ) : null}

        <div className="overflow-x-auto rounded-xl border border-[var(--color-border)] bg-white">
          <table className="min-w-full text-sm">
            <caption className="sr-only">{t("features.title")}</caption>
            <thead className="bg-black/5 text-start text-[var(--color-ink-muted)]">
              <tr>
                <th scope="col" className="px-4 py-3 font-medium">
                  {t("features.colName")}
                </th>
                <th scope="col" className="px-4 py-3 font-medium">
                  {t("features.colKey")}
                </th>
                <th scope="col" className="px-4 py-3 font-medium">
                  {t("features.colValue")}
                </th>
              </tr>
            </thead>
            <tbody>
              {items.map((item) => (
                <tr key={item.configKey} className="border-t border-[var(--color-border)]">
                  <td className="px-4 py-3 font-medium text-[var(--color-ink)]">{item.name}</td>
                  <td className="px-4 py-3 font-mono text-xs text-[var(--color-ink-muted)]">
                    {item.configKey}
                  </td>
                  <td className="px-4 py-3 text-[var(--color-ink)]">{item.value}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
    </DashboardLayout>
  );
}
