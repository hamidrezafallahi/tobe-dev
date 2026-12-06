"use client";

import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Empty, ErrorNote, Icon, LoadingCards, PageHead, Pill, type IconName } from "@components/ui/kit";
import { useToast } from "@components/ui/overlay";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
import { useApi } from "@lib/useApi";
import { hasDeveloperAccess } from "@lib/utils";
import { useAppSelector } from "@store/index";
import { useAuthReady } from "@store/provider";

/** InstituteFeatureItemDto / InstituteFeaturesDto (GET Features, Developer only). */
type FeatureItem = { name: string; configKey: string; value: string };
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
type Meta = { name: MessageKey; hint: MessageKey; unit?: string };
type Group = { key: string; title: string; icon: IconName; items: FeatureItem[] };

/** Config-key prefixes with a label (flags.group.*) and icon. */
const GROUPS: Record<string, IconName> = {
  Billing: "receipt",
  Smtp: "mail",
  RateLimiting: "shield",
  Certificates: "award",
};
const META: Record<string, Meta> = {
  "Billing:ActivateOnPay": { name: "flags.meta.activateOnPay", hint: "flags.meta.activateOnPayHint" },
  "Billing:OnlineGatewayEnabled": { name: "flags.meta.gateway", hint: "flags.meta.gatewayHint" },
  "Smtp:Enabled": { name: "flags.meta.email", hint: "flags.meta.emailHint" },
  "RateLimiting:Enabled": { name: "flags.meta.rateLimit", hint: "flags.meta.rateLimitHint" },
  "Certificates:MinAttendancePercent": { name: "flags.meta.minAttendance", hint: "flags.meta.minAttendanceHint", unit: "%" },
  "Certificates:MinFinalPercent": { name: "flags.meta.minFinal", hint: "flags.meta.minFinalHint", unit: "%" },
};
const envName = (key: string) => key.replace(/:/g, "__");
/** Values are strings from the API ("true" / "false" / invariant numbers); guard against null anyway. */
const norm = (v: string | null | undefined) => String(v ?? "").trim();

function ValuePill({ item }: { item: FeatureItem }) {
  const { t, num, pct } = useI18n();
  const raw = norm(item.value);
  const v = raw.toLowerCase();
  if (v === "true")
    return (
      <Pill tone="ok" dot title={raw}>
        {t("flags.on")}
      </Pill>
    );
  if (v === "false")
    return (
      <Pill tone="out" title={raw}>
        {t("flags.off")}
      </Pill>
    );
  if (!raw) return <span className="mut">—</span>;
  const unit = META[item.configKey]?.unit;
  return (
    <Pill tone="navy" title={raw} style={{ maxWidth: "100%" }}>
      {/^-?\d+(\.\d+)?$/.test(raw) ? (
        <span className="tabular-nums">{unit === "%" ? pct(Number(raw)) : num(raw)}</span>
      ) : (
        <span className="ltr" style={{ overflow: "hidden", textOverflow: "ellipsis" }}>
          {raw}
        </span>
      )}
    </Pill>
  );
}

/** Developer tool: read-only institute policy flags from server configuration (no runtime toggles). */
export default function DashboardFeaturesPage() {
  const { t, num } = useI18n();
  const ready = useAuthReady();
  const role = useAppSelector((s) => s.auth.role);
  const dev = hasDeveloperAccess(role);
  const toast = useToast();
  const { data, isLoading, isFetching, error, refetch } = useApi<InstituteFeatures>(dev ? "Features" : null, { id: "institute-features" });

  const items = Array.isArray(data?.items) ? data.items : [];
  const source = data?.source ?? "config";
  const onCount = items.filter((i) => norm(i.value).toLowerCase() === "true").length;
  const offCount = items.filter((i) => norm(i.value).toLowerCase() === "false").length;

  const groups = items.reduce<Group[]>((list, item) => {
    const prefix = norm(item.configKey).split(":")[0] || "Other";
    let g = list.find((x) => x.key === prefix);
    if (!g) {
      const title = prefix in GROUPS ? t(`flags.group.${prefix}` as MessageKey) : prefix;
      const icon = GROUPS[prefix] ?? ("sliders" as IconName);
      g = { key: prefix, title, icon, items: [] };
      list.push(g);
    }
    g.items.push(item);
    return list;
  }, []);

  async function copy(text: string) {
    try {
      await navigator.clipboard.writeText(text);
      toast(t("flags.copied"));
    } catch {
      toast(t("flags.copyFailed"), true);
    }
  }

  return (
    <DashShell title={t("flags.title")}>
      <PageHead
        title={t("flags.title")}
        sub={t("flags.sub")}
        actions={
          dev ? (
            <button type="button" className="btn sec" disabled={isFetching} onClick={() => void refetch()}>
              <Icon name="rotate" size="s" />
              {t("flags.refresh")}
            </button>
          ) : null
        }
      />
      {!ready ? (
        <LoadingCards n={3} />
      ) : !dev ? (
        <Empty icon="lock" title={t("flags.devOnly")} />
      ) : isLoading ? (
        <LoadingCards n={3} />
      ) : error ? (
        <ErrorNote text={error} onRetry={() => void refetch()} />
      ) : (
        <>
          <div className="note navy">
            <Icon name="info" />
            <span className="sm min-w-0 flex-1">
              {t("flags.readOnly", { file: "appsettings.json", env: "Billing__ActivateOnPay" })}
            </span>
          </div>

          {items.length ? (
            <div className="flex items-center flex-wrap gap-2 sm">
              <Pill tone="navy" icon="toggle">
                {t("flags.count", { count: items.length })}
              </Pill>
              <Pill tone="ok">{t("flags.onCount", { count: onCount })}</Pill>
              <Pill tone="out">{t("flags.offCount", { count: offCount })}</Pill>
              <span className="xs mut">
                {t("flags.source")} <span className="ltr font-(family-name:--fm)">{source}</span>
              </span>
            </div>
          ) : null}

          {groups.length === 0 ? (
            <Empty icon="toggle" title={t("flags.noneT")} />
          ) : (
            groups.map((g) => (
              <section key={g.key} className="flex flex-col gap-2" aria-labelledby={`grp-${g.key}`}>
                <div className="flex items-center gap-2">
                  <span className="ico sm navy">
                    <Icon name={g.icon} size="s" />
                  </span>
                  <b className="h3" id={`grp-${g.key}`}>
                    {g.title}
                  </b>
                  <span className="xs mut">{t("flags.items", { count: g.items.length })}</span>
                </div>
                <DataTable
                  rows={g.items}
                  rowKey={(i) => i.configKey}
                  caption={t("flags.settingsOf", { group: g.title })}
                  columns={[
                    {
                      header: t("flags.colName"),
                      cell: (i) => {
                        const m = META[i.configKey];
                        return (
                          <span className="flex flex-col gap-3" style={{ gap: 0, minWidth: 0 }}>
                            {m ? <b className="sm">{t(m.name)}</b> : <b className="sm lat ltr" style={{ textAlign: "start" }}>{i.name}</b>}
                            {m ? <span className="xs mut">{t(m.hint)}</span> : null}
                          </span>
                        );
                      },
                    },
                    {
                      header: t("flags.colKey"),
                      cell: (i) => (
                        <span className="flex flex-col gap-3" style={{ gap: 0, minWidth: 0 }}>
                          <code className="font-(family-name:--fm) xs ltr" style={{ wordBreak: "break-all", textAlign: "start" }}>
                            {i.configKey}
                          </code>
                          <span className="xs faint font-(family-name:--fm) ltr" style={{ wordBreak: "break-all", textAlign: "start" }} title={t("flags.envName")}>
                            <span className="sr-only">{t("flags.envNameSr")}</span>
                            {envName(i.configKey)}
                          </span>
                        </span>
                      ),
                    },
                    { header: t("flags.colValue"), cell: (i) => <ValuePill item={i} /> },
                    {
                      header: t("flags.colSource"),
                      cell: () =>
                        source === "config" ? (
                          <span className="xs mut">
                            <span className="ltr">appsettings.json</span> {t("flags.or")} <span className="ltr">env</span>
                          </span>
                        ) : (
                          <span className="xs mut ltr">{source}</span>
                        ),
                    },
                    {
                      header: "",
                      end: true,
                      cell: (i) => (
                        <button type="button" className="btn ghost xs ic" aria-label={t("flags.copyKey", { key: i.configKey })} title={t("flags.copyKeyTitle")} onClick={() => void copy(i.configKey)}>
                          <Icon name="copy" size="s" />
                        </button>
                      ),
                    },
                  ]}
                />
              </section>
            ))
          )}

          <p className="xs mut">
            {t("flags.precedence", { a: "appsettings.json", b: "appsettings.{Environment}.json" })}
          </p>
        </>
      )}
    </DashShell>
  );
}
