"use client";

import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Empty, ErrorNote, Icon, LoadingCards, PageHead, Pill, type IconName } from "@components/ui/kit";
import { useToast } from "@components/ui/overlay";
import { fa } from "@lib/fa";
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
type Meta = { fa: string; hint: string; unit?: string };
type Group = { key: string; title: string; icon: IconName; items: FeatureItem[] };

const GROUPS: Record<string, [title: string, icon: IconName]> = {
  Billing: ["مالی", "receipt"],
  Smtp: ["ایمیل", "mail"],
  RateLimiting: ["محدودیت نرخ", "shield"],
  Certificates: ["گواهی", "award"],
};
const META: Record<string, Meta> = {
  "Billing:ActivateOnPay": { fa: "فعال‌سازی ثبت‌نام با پرداخت", hint: "ثبت‌نام تازه «در انتظار پرداخت» می‌ماند و با پرداخت کامل فاکتور فعال می‌شود." },
  "Billing:OnlineGatewayEnabled": { fa: "درگاه پرداخت آنلاین (آزمایشی)", hint: "درگاه sandbox محلی؛ فقط برای staging و توسعه روشن شود." },
  "Smtp:Enabled": { fa: "اعلان‌های ایمیلی", hint: "ارسال ایمیل‌های سیستم از طریق SMTP." },
  "RateLimiting:Enabled": { fa: "محدودیت نرخ درخواست", hint: "سیاست‌های ورود و بارگذاری؛ محدودیت چت کلاس مستقل از این تنظیم است." },
  "Certificates:MinAttendancePercent": { fa: "حد نصاب حضور", hint: "درصد حاضر + غیبت موجه برای گواهی حضور و پایان دوره.", unit: "٪" },
  "Certificates:MinFinalPercent": { fa: "حداقل نمرهٔ پایان دوره", hint: "درصد نمرهٔ وزنی نهایی برای گواهی پایان دوره.", unit: "٪" },
};
const envName = (key: string) => key.replace(/:/g, "__");
/** Values are strings from the API ("true" / "false" / invariant numbers); guard against null anyway. */
const norm = (v: string | null | undefined) => String(v ?? "").trim();

function ValuePill({ item }: { item: FeatureItem }) {
  const raw = norm(item.value);
  const v = raw.toLowerCase();
  if (v === "true")
    return (
      <Pill tone="ok" dot title={raw}>
        روشن
      </Pill>
    );
  if (v === "false")
    return (
      <Pill tone="out" title={raw}>
        خاموش
      </Pill>
    );
  if (!raw) return <span className="mut">—</span>;
  const unit = META[item.configKey]?.unit;
  return (
    <Pill tone="navy" title={raw} style={{ maxWidth: "100%" }}>
      {/^-?\d+(\.\d+)?$/.test(raw) ? (
        <span className="num">
          {fa(raw)}
          {unit ?? ""}
        </span>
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
      const [title, icon] = GROUPS[prefix] ?? [prefix, "sliders" as IconName];
      g = { key: prefix, title, icon, items: [] };
      list.push(g);
    }
    g.items.push(item);
    return list;
  }, []);

  async function copy(text: string) {
    try {
      await navigator.clipboard.writeText(text);
      toast("کپی شد");
    } catch {
      toast("کپی ممکن نشد.", true);
    }
  }

  return (
    <DashShell title="پرچم‌ها و تنظیمات">
      <PageHead
        title="پرچم‌ها و تنظیمات"
        sub="این مقادیر از پیکربندی سرور می‌آیند."
        actions={
          dev ? (
            <button type="button" className="btn sec" disabled={isFetching} onClick={() => void refetch()}>
              <Icon name="rotate" size="s" />
              نوسازی
            </button>
          ) : null
        }
      />
      {!ready ? (
        <LoadingCards n={3} />
      ) : !dev ? (
        <Empty icon="lock" title="فقط نقش توسعه‌دهنده این صفحه را می‌بیند" />
      ) : isLoading ? (
        <LoadingCards n={3} />
      ) : error ? (
        <ErrorNote text="دریافت پرچم‌ها ناموفق بود." onRetry={() => void refetch()} />
      ) : (
        <>
          <div className="note navy">
            <Icon name="info" />
            <span className="sm grow">
              این صفحه فقط‌خواندنی است. برای تغییر، مقدار را در <span className="ltr mono">appsettings.json</span> یا متغیر محیطی سرور (مثلاً{" "}
              <span className="ltr mono">Billing__ActivateOnPay</span>) عوض کنید و API را ری‌استارت کنید. تغییر لحظه‌ای وجود ندارد.
            </span>
          </div>

          {items.length ? (
            <div className="row wrap-r gap-s sm">
              <Pill tone="navy" icon="toggle">
                {fa(items.length)} تنظیم
              </Pill>
              <Pill tone="ok">{fa(onCount)} روشن</Pill>
              <Pill tone="out">{fa(offCount)} خاموش</Pill>
              <span className="xs mut">
                منبع: <span className="ltr mono">{source}</span>
              </span>
            </div>
          ) : null}

          {groups.length === 0 ? (
            <Empty icon="toggle" title="تنظیمی گزارش نشده است" />
          ) : (
            groups.map((g) => (
              <section key={g.key} className="col gap-s" aria-labelledby={`grp-${g.key}`}>
                <div className="row gap-s">
                  <span className="ico sm navy">
                    <Icon name={g.icon} size="s" />
                  </span>
                  <b className="h3" id={`grp-${g.key}`}>
                    {g.title}
                  </b>
                  <span className="xs mut">{fa(g.items.length)} مورد</span>
                </div>
                <DataTable
                  rows={g.items}
                  rowKey={(i) => i.configKey}
                  caption={`تنظیمات ${g.title}`}
                  columns={[
                    {
                      header: "نام",
                      cell: (i) => {
                        const m = META[i.configKey];
                        return (
                          <span className="col" style={{ gap: 0, minWidth: 0 }}>
                            {m ? <b className="sm">{m.fa}</b> : <b className="sm lat ltr" style={{ textAlign: "start" }}>{i.name}</b>}
                            {m ? <span className="xs mut">{m.hint}</span> : null}
                          </span>
                        );
                      },
                    },
                    {
                      header: "کلید",
                      cell: (i) => (
                        <span className="col" style={{ gap: 0, minWidth: 0 }}>
                          <code className="mono xs ltr" style={{ wordBreak: "break-all", textAlign: "start" }}>
                            {i.configKey}
                          </code>
                          <span className="xs faint mono ltr" style={{ wordBreak: "break-all", textAlign: "start" }} title="نام متغیر محیطی">
                            <span className="sr">نام متغیر محیطی: </span>
                            {envName(i.configKey)}
                          </span>
                        </span>
                      ),
                    },
                    { header: "مقدار", cell: (i) => <ValuePill item={i} /> },
                    {
                      header: "منبع",
                      cell: () =>
                        source === "config" ? (
                          <span className="xs mut">
                            <span className="ltr">appsettings.json</span> یا <span className="ltr">env</span>
                          </span>
                        ) : (
                          <span className="xs mut ltr">{source}</span>
                        ),
                    },
                    {
                      header: "",
                      end: true,
                      cell: (i) => (
                        <button type="button" className="btn ghost xs ic" aria-label={`کپی کلید ${i.configKey}`} title="کپی کلید" onClick={() => void copy(i.configKey)}>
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
            متغیر محیطی بر <span className="ltr">appsettings.json</span> و <span className="ltr">{"appsettings.{Environment}.json"}</span> مقدم است. API منبع دقیق هر مقدار را جدا گزارش نمی‌دهد؛ اگر مقدار با فایل نمی‌خواند، متغیرهای محیطی سرور را بررسی کنید.
          </p>
        </>
      )}
    </DashShell>
  );
}
