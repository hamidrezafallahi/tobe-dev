"use client";

import Link from "next/link";
import { useMemo, useState } from "react";

import DashShell from "@components/shell/DashShell";
import ThemePreview from "@components/settings/ThemePreview";
import { Empty, ErrorNote, Icon, LoadingCards, PageHead, Pill } from "@components/ui/kit";
import { fa } from "@lib/fa";
import { refreshSite, reloadThemeStylesheet } from "@lib/refreshSite";
import { SITE_TAGS } from "@lib/siteTags";
import { toPalette } from "@lib/theme";
import { useAction, useApi } from "@lib/useApi";
import { hasDirectorAccess } from "@lib/utils";
import type { PagedList, ThemeColorKey, ThemeSetting } from "@models/siteContent";
import { useAppSelector } from "@store/index";

const BASE = "/dashboard/theme-settings";

/** The colours a visitor notices first, listed like specifications. */
const KEY_COLORS: Array<[ThemeColorKey, string]> = [
  ["primaryColor", "رنگ اصلی"],
  ["secondaryColor", "رنگ تیره"],
  ["textColor", "رنگ متن"],
  ["surfaceColor", "زمینهٔ کارت‌ها"],
  ["neutralColor", "زمینهٔ صفحه"],
  ["borderColor", "خط و حاشیه"],
];

function Dots({ theme }: { theme: ThemeSetting }) {
  return (
    <span className="row" style={{ gap: 4, flex: "none" }} aria-hidden="true">
      {(["primaryColor", "secondaryColor", "highlightColor", "neutralColor"] as const).map((k) => (
        <span key={k} className="swatch" style={{ background: theme[k], boxShadow: "0 0 0 1px rgba(11,35,64,.15) inset" }} />
      ))}
    </span>
  );
}

/** Which palette the site wears; switch to another one or start a new one. */
export default function ThemeSettingsPage() {
  const role = useAppSelector((s) => s.auth.role);
  const director = hasDirectorAccess(role);
  const list = useApi<PagedList<ThemeSetting>>(director ? "ThemeSettings?pageSize=200" : null, { id: "theme-settings" });
  const { run, busy } = useAction();
  const [confirmId, setConfirmId] = useState<number | null>(null);

  const themes = useMemo(() => list.data?.records ?? [], [list.data]);
  const live = themes.find((t) => t.isActive) ?? null;

  async function activate(t: ThemeSetting) {
    const r = await run("ThemeSettings/active", "PUT", { id: t.id, isActive: true }, `تم «${t.name}» روی سایت فعال شد`);
    if (!r.ok) return;
    await refreshSite(SITE_TAGS.theme);
    await Promise.all([reloadThemeStylesheet(), list.refetch()]);
  }

  async function remove(t: ThemeSetting) {
    const r = await run(`ThemeSettings/${t.id}`, "DELETE", undefined, `تم «${t.name}» حذف شد`);
    if (!r.ok) return;
    setConfirmId(null);
    await list.refetch();
  }

  return (
    <DashShell title="تم سایت">
      <PageHead
        title="تم سایت"
        sub="رنگ‌های سایت و پنل را تعریف کنید، روی پیش‌نمایش ببینید و یکی را روی سایت فعال کنید."
        actions={
          director ? (
            <>
              <Link className="btn sec" href="/" target="_blank">
                <Icon name="ext" size="s" />
                مشاهدهٔ سایت
              </Link>
              <Link className="btn pri" href={`${BASE}/new`}>
                <Icon name="plus" size="s" />
                تم تازه
              </Link>
            </>
          ) : null
        }
      />
      {!director ? (
        <Empty icon="lock" title="این بخش برای مدیر است" text="تغییر رنگ‌های سایت فقط برای مدیر مؤسسه فعال است." />
      ) : list.isLoading ? (
        <LoadingCards n={2} h={220} />
      ) : list.error ? (
        <ErrorNote text="دریافت تم‌ها ممکن نشد." onRetry={() => void list.refetch()} />
      ) : (
        <>
          {live ? (
            <section className="card split t-stack" style={{ ["--aside" as string]: "400px", padding: 0, overflow: "hidden", gap: 0 }}>
              <div style={{ padding: 22, background: "var(--paper)" }}>
                <ThemePreview palette={toPalette(live)} />
              </div>
              <div className="col gap-m" style={{ padding: 22 }}>
                <div className="row wrap-r gap-s">
                  <Pill tone="ok" dot>
                    روی سایت
                  </Pill>
                  <span className="xs mut">تمی که بازدیدکنندگان اکنون می‌بینند</span>
                </div>
                <h2 className="h2">{live.name}</h2>
                <p className="sm mut">این رنگ‌ها در سایت عمومی و همین پنل استفاده می‌شوند. تغییرها پس از ذخیره روی سایت می‌نشینند.</p>
                <dl className="g" style={{ ["--c" as string]: 2, ["--ct" as string]: 2, ["--cm" as string]: 2, gap: "0 18px" }}>
                  {KEY_COLORS.map(([k, label]) => (
                    <div key={k} style={{ padding: "10px 0", borderTop: "1px solid var(--line-2)", minWidth: 0 }}>
                      <dt className="xs mut">{label}</dt>
                      <dd className="row gap-s">
                        <span className="swatch" style={{ background: live[k], boxShadow: "0 0 0 1px rgba(11,35,64,.15) inset" }} />
                        <span className="mono xs ltr" style={{ textTransform: "uppercase" }}>
                          {live[k]}
                        </span>
                      </dd>
                    </div>
                  ))}
                </dl>
                <div className="row wrap-r gap-s">
                  <Link className="btn pri" href={`${BASE}/${live.id}`}>
                    <Icon name="edit" size="s" />
                    ویرایش
                  </Link>
                  <Link className="btn sec" href={`${BASE}/new?from=${live.id}`}>
                    <Icon name="copy" size="s" />
                    تکثیر
                  </Link>
                </div>
              </div>
            </section>
          ) : (
            <div className="note warn">
              <Icon name="alert" />
              <span className="sm">هیچ تمی فعال نیست؛ سایت با رنگ‌های پیش‌فرض tobe نمایش داده می‌شود. یکی از تم‌های زیر را فعال کنید.</span>
            </div>
          )}

          <div className="row between">
            <h2 className="h2">همهٔ تم‌ها</h2>
            <span className="sm mut">{fa(themes.length)} تم</span>
          </div>
          <div className="g" style={{ ["--c" as string]: 3, ["--ct" as string]: 2, ["--cm" as string]: 1 }}>
            {themes.map((t) => (
              <div key={t.id} className="col gap-s">
                <Link className={t.isActive ? "thumb-box on" : "thumb-box"} href={`${BASE}/${t.id}`} aria-label={`ویرایش تم ${t.name}`}>
                  <ThemePreview palette={toPalette(t)} thumb />
                </Link>
                <div className="row between gap-s">
                  <div className="col" style={{ gap: 0, minWidth: 0 }}>
                    <span className="xs mut">تم شمارهٔ {fa(t.id)}</span>
                    <b className="h4" style={{ overflowWrap: "anywhere" }}>
                      {t.name}
                    </b>
                  </div>
                  <Dots theme={t} />
                </div>
                {confirmId === t.id ? (
                  <div className="row wrap-r gap-s" style={{ borderTop: "1px solid var(--line-2)", paddingTop: 8 }}>
                    <span className="sm grow" style={{ color: "var(--bad)" }}>
                      این تم حذف شود؟
                    </span>
                    <button type="button" className="btn ghost xs" onClick={() => setConfirmId(null)} disabled={busy}>
                      انصراف
                    </button>
                    <button type="button" className="btn bad xs" onClick={() => void remove(t)} disabled={busy}>
                      حذف
                    </button>
                  </div>
                ) : (
                  <div className="row wrap-r gap-xs" style={{ borderTop: "1px solid var(--line-2)", paddingTop: 8 }}>
                    {t.isActive ? (
                      <span className="row gap-xs sm m6" style={{ color: "var(--ok)" }}>
                        <Icon name="checkC" size="s" />
                        روی سایت است
                      </span>
                    ) : (
                      <button type="button" className="btn soft xs" disabled={busy} onClick={() => void activate(t)}>
                        فعال‌سازی روی سایت
                      </button>
                    )}
                    <span className="ms-auto row gap-xs">
                      <Link className="btn ghost xs" href={`${BASE}/${t.id}`}>
                        ویرایش
                      </Link>
                      <Link className="btn ghost xs" href={`${BASE}/new?from=${t.id}`}>
                        تکثیر
                      </Link>
                      <button
                        type="button"
                        className="btn ghost xs"
                        style={{ color: "var(--bad)" }}
                        disabled={t.isActive || busy}
                        title={t.isActive ? "تم فعال را نمی‌توان حذف کرد؛ ابتدا تم دیگری را فعال کنید." : undefined}
                        onClick={() => setConfirmId(t.id)}
                      >
                        حذف
                      </button>
                    </span>
                  </div>
                )}
              </div>
            ))}
            <Link className="thumb-box" href={`${BASE}/new`} style={{ display: "flex", flexDirection: "column", gap: 8, borderStyle: "dashed", alignItems: "center", justifyContent: "center", textAlign: "center", background: "var(--card)" }}>
              <span className="ico l">
                <Icon name="plus" size="l" />
              </span>
              <b className="h4">تم تازه</b>
              <span className="xs mut" style={{ maxWidth: "26ch" }}>
                از پالت پیش‌فرض یا یکی از پیشنهادها شروع کنید و رنگ‌ها را روی پیش‌نمایش تنظیم کنید.
              </span>
            </Link>
          </div>
        </>
      )}
    </DashShell>
  );
}
