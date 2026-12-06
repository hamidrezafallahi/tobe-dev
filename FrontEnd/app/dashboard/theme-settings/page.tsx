"use client";

import { ListNavigation } from "@components/ui/ResponsiveList";
import Link from "next/link";
import { useMemo, useState } from "react";

import DashShell from "@components/shell/DashShell";
import ThemePreview from "@components/settings/ThemePreview";
import { Empty, ErrorNote, Icon, LoadingCards, PageHead, Pill } from "@components/ui/kit";
import { findFont, toCustomFontOptions, type CustomFontDto, type FontOption } from "@lib/fontCatalog";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
import { refreshSite, reloadThemeStylesheet } from "@lib/refreshSite";
import { SITE_TAGS } from "@lib/siteTags";
import { colorLabelKey, toPalette } from "@lib/theme";
import { usePagedApi } from "@lib/usePagedApi";
import { useAction, useApi } from "@lib/useApi";
import { hasDirectorAccess } from "@lib/utils";
import type { PagedList, ThemeColorKey, ThemeSetting } from "@models/siteContent";
import { useAppSelector } from "@store/index";

const BASE = "/dashboard/theme-settings";

/** The colours a visitor notices first, listed like specifications. */
const KEY_COLORS: Array<[ThemeColorKey, MessageKey]> = [
  ["primaryColor", colorLabelKey("primaryColor")],
  ["secondaryColor", "theme.darkColor"],
  ["textColor", colorLabelKey("textColor")],
  ["surfaceColor", colorLabelKey("surfaceColor")],
  ["neutralColor", colorLabelKey("neutralColor")],
  ["borderColor", colorLabelKey("borderColor")],
];

/** Display name of a font key in the visitor's language; unknown keys show the default font. */
function fontLabel(key: string | undefined, custom: FontOption[], locale: string) {
  const f = findFont(key ?? "vazirmatn", custom) ?? findFont("vazirmatn")!;
  return locale === "fa" ? f.fa : f.en;
}

function Dots({ theme }: { theme: ThemeSetting }) {
  return (
    <span className="flex items-center gap-3" style={{ gap: 4, flex: "none" }} aria-hidden="true">
      {(["primaryColor", "secondaryColor", "highlightColor", "neutralColor"] as const).map((k) => (
        <span key={k} className="swatch" style={{ background: theme[k], boxShadow: "0 0 0 1px rgba(11,35,64,.15) inset" }} />
      ))}
    </span>
  );
}

/** Which palette the site wears; switch to another one or start a new one. */
export default function ThemeSettingsPage() {
  const { t, num, locale } = useI18n();
  const role = useAppSelector((s) => s.auth.role);
  const director = hasDirectorAccess(role);
  const list = usePagedApi<ThemeSetting, PagedList<ThemeSetting>>(director ? "ThemeSettings?pageSize=20" : null, { id: "theme-settings", fresh: true, keyOf: row => row.id });
  const fonts = useApi<CustomFontDto[]>(director ? "CustomFonts/public" : null, { id: "custom-fonts" });
  const customFonts = useMemo(() => toCustomFontOptions(fonts.data), [fonts.data]);
  const fontsLine = (th: ThemeSetting) =>
    t("theme.fontsLine", { body: fontLabel(th.fontFamily, customFonts, locale), heading: fontLabel(th.headingFontFamily, customFonts, locale) });
  const { run, busy } = useAction();
  const [confirmId, setConfirmId] = useState<number | null>(null);

  const themes = list.rows;
  const active = useApi<ThemeSetting>(director ? "ThemeSettings/active" : null, { id: "theme-active" });
  const live = active.data ?? null;

  async function activate(theme: ThemeSetting) {
    const r = await run("ThemeSettings/active", "PUT", { id: theme.id, isActive: true }, t("theme.activated", { name: theme.name }));
    if (!r.ok) return;
    await refreshSite(SITE_TAGS.theme);
    list.refresh();
    await Promise.all([reloadThemeStylesheet(), active.refetch()]);
  }

  async function remove(theme: ThemeSetting) {
    const r = await run(`ThemeSettings/${theme.id}`, "DELETE", undefined, t("theme.deleted", { name: theme.name }));
    if (!r.ok) return;
    setConfirmId(null);
    list.refresh();
  }

  return (
    <DashShell title={t("theme.siteTheme")}>
      <PageHead
        title={t("theme.siteTheme")}
        sub={t("theme.listSub")}
        actions={
          director ? (
            <>
              <Link className="btn sec" href="/" target="_blank">
                <Icon name="ext" size="s" />
                {t("theme.viewSite")}
              </Link>
              <Link className="btn pri" href={`${BASE}/new`}>
                <Icon name="plus" size="s" />
                {t("theme.new")}
              </Link>
            </>
          ) : null
        }
      />
      {!director ? (
        <Empty icon="lock" title={t("theme.directorOnlyT")} text={t("theme.directorOnlyS")} />
      ) : list.pending ? (
        <LoadingCards n={2} h={220} />
      ) : list.error ? (
        <ErrorNote text={list.error} onRetry={() => void list.refetch()} />
      ) : (
        <>
          {live ? (
            <section className="card grid grid-cols-1 items-start gap-5 sm:gap-6 desktop:gap-8 desktop:grid-cols-[minmax(0,1fr)_var(--aside,360px)] max-desktop:[&>[data-sticky-aside]]:static" style={{ ["--aside" as string]: "400px", padding: 0, overflow: "hidden", gap: 0 }}>
              <div style={{ padding: 22, background: "var(--paper)" }}>
                <ThemePreview palette={toPalette(live)} />
              </div>
              <div className="flex flex-col gap-4" style={{ padding: 22 }}>
                <div className="flex items-center flex-wrap gap-2">
                  <Pill tone="ok" dot>
                    {t("theme.onSite")}
                  </Pill>
                  <span className="xs mut">{t("theme.liveHint")}</span>
                </div>
                <h2 className="h2">{live.name}</h2>
                <p className="sm mut">{t("theme.liveNote")}</p>
                <dl className="grid grid-cols-2 gap-3 sm:gap-5" style={{ gap: "0 18px" }}>
                  {KEY_COLORS.map(([k, label]) => (
                    <div key={k} style={{ padding: "10px 0", borderTop: "1px solid var(--line-2)", minWidth: 0 }}>
                      <dt className="xs mut">{t(label)}</dt>
                      <dd className="flex items-center gap-2">
                        <span className="swatch" style={{ background: live[k], boxShadow: "0 0 0 1px rgba(11,35,64,.15) inset" }} />
                        <span className="font-(family-name:--fm) xs ltr" style={{ textTransform: "uppercase" }}>
                          {live[k]}
                        </span>
                      </dd>
                    </div>
                  ))}
                </dl>
                <p className="sm mut">{fontsLine(live)}</p>
                <div className="flex items-center flex-wrap gap-2">
                  <Link className="btn pri" href={`${BASE}/${live.id}`}>
                    <Icon name="edit" size="s" />
                    {t("theme.edit")}
                  </Link>
                  <Link className="btn sec" href={`${BASE}/new?from=${live.id}`}>
                    <Icon name="copy" size="s" />
                    {t("theme.duplicate")}
                  </Link>
                </div>
              </div>
            </section>
          ) : (
            <div className="note warn">
              <Icon name="alert" />
              <span className="sm">{t("theme.noneActive")}</span>
            </div>
          )}

          <div className="flex items-center gap-3 justify-between">
            <h2 className="h2">{t("theme.all")}</h2>
            <span className="sm mut">{t("theme.count", { count: (list.data ?? list.lastData)?.totalCount ?? themes.length })}</span>
          </div>
          <div className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-2 desktop:grid-cols-3">
            {themes.map((theme) => (
              <div key={theme.id} className="flex flex-col gap-2">
                <Link className={theme.isActive ? "thumb-box on" : "thumb-box"} href={`${BASE}/${theme.id}`} aria-label={t("theme.editNamed", { name: theme.name })}>
                  <ThemePreview palette={toPalette(theme)} thumb />
                </Link>
                <div className="flex items-center justify-between gap-2">
                  <div className="flex flex-col gap-3" style={{ gap: 0, minWidth: 0 }}>
                    <span className="xs mut">{t("theme.numbered", { id: theme.id })}</span>
                    <b className="h4" style={{ overflowWrap: "anywhere" }}>
                      {theme.name}
                    </b>
                    <span className="xs mut">{fontsLine(theme)}</span>
                  </div>
                  <Dots theme={theme} />
                </div>
                {confirmId === theme.id ? (
                  <div className="flex items-center flex-wrap gap-2" style={{ borderTop: "1px solid var(--line-2)", paddingTop: 8 }}>
                    <span className="sm min-w-0 flex-1" style={{ color: "var(--bad)" }}>
                      {t("theme.confirmDelete")}
                    </span>
                    <button type="button" className="btn ghost xs" onClick={() => setConfirmId(null)} disabled={busy}>
                      {t("theme.cancel")}
                    </button>
                    <button type="button" className="btn bad xs" onClick={() => void remove(theme)} disabled={busy}>
                      {t("theme.delete")}
                    </button>
                  </div>
                ) : (
                  <div className="flex items-center flex-wrap gap-1" style={{ borderTop: "1px solid var(--line-2)", paddingTop: 8 }}>
                    {theme.isActive ? (
                      <span className="flex items-center gap-1 sm m6" style={{ color: "var(--ok)" }}>
                        <Icon name="checkC" size="s" />
                        {t("theme.isLive")}
                      </span>
                    ) : (
                      <button type="button" className="btn soft xs" disabled={busy} onClick={() => void activate(theme)}>
                        {t("theme.activate")}
                      </button>
                    )}
                    <span className="ms-auto flex items-center gap-1">
                      <Link className="btn ghost xs" href={`${BASE}/${theme.id}`}>
                        {t("theme.edit")}
                      </Link>
                      <Link className="btn ghost xs" href={`${BASE}/new?from=${theme.id}`}>
                        {t("theme.duplicate")}
                      </Link>
                      <button
                        type="button"
                        className="btn ghost xs"
                        style={{ color: "var(--bad)" }}
                        disabled={theme.isActive || busy}
                        title={theme.isActive ? t("theme.cantDelete") : undefined}
                        onClick={() => setConfirmId(theme.id)}
                      >
                        {t("theme.delete")}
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
              <b className="h4">{t("theme.new")}</b>
              <span className="xs mut" style={{ maxWidth: "26ch" }}>
                {t("theme.newHint")}
              </span>
            </Link>
            <div className="list-navigation"><ListNavigation page={list.page} pages={list.pages} onPage={list.goTo} busy={list.isFetching} /></div>
          </div>
        </>
      )}
    </DashShell>
  );
}
