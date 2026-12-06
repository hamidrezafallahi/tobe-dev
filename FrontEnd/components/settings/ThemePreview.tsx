"use client";

import { Icon } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";
import { previewVars } from "@lib/theme";
import type { ThemeColorKey, ThemePalette } from "@models/siteContent";

function Card({ level, title, when, seats, tone }: { level: string; title: string; when: string; seats: string; tone: "ok" | "wa" }) {
  const { t } = useI18n();
  return (
    <div className="tp-card" data-c="surfaceColor borderColor">
      <span className="flex items-center gap-3 justify-between">
        <span className="tp-lv" data-c="infoColor">
          {level}
        </span>
        <span className={`tp-pill ${tone}`} data-c={tone === "ok" ? "successColor" : "warningColor"}>
          {seats}
        </span>
      </span>
      <b data-c="secondaryColor">{title}</b>
      <span className="tp-mut" data-c="textMutedColor">
        {when}
      </span>
      <span className="tp-bar" data-c="surfaceMutedColor">
        <i data-c="primaryColor" />
      </span>
      <span className="tp-link" data-c="primaryColor">
        {t("theme.pv.details")}
        <Icon name="arrowL" size="s" />
      </span>
    </div>
  );
}

/**
 * A miniature of the public site painted with `palette` (scoped CSS variables, so the panel around it never
 * changes). Elements carry data-c with the colours they use; `focus` outlines the uses of one colour.
 */
export default function ThemePreview({
  palette,
  mobile = false,
  thumb = false,
  focus,
}: {
  palette: ThemePalette;
  mobile?: boolean;
  thumb?: boolean;
  focus?: ThemeColorKey | null;
}) {
  const { t } = useI18n();
  return (
    <div className={`tpv${mobile ? " m" : ""}${thumb ? " thumb" : ""}`} style={previewVars(palette)} data-focus={focus ?? undefined} aria-hidden="true">
      <div className="tp-top" data-c="surfaceColor borderColor">
        <span className="tp-logo">
          <i data-c="secondaryColor highlightColor">t</i>
          <b data-c="secondaryColor">tobe</b>
        </span>
        <span className="tp-nav" data-c="textColor">
          <span>{t("theme.pv.courses")}</span>
          <span>{t("theme.pv.teachers")}</span>
          <span>{t("theme.pv.schedule")}</span>
        </span>
        <span className="tp-btn" data-c="primaryColor">
          {t("theme.pv.freePlacement")}
        </span>
        {mobile ? (
          <span className="tp-menu" data-c="textColor">
            <Icon name="menu" size="s" />
          </span>
        ) : null}
      </div>
      <div className="tp-hero" data-c="surfaceColor">
        <span className="tp-eye" data-c="primaryColor">
          {t("theme.pv.eyebrow")}
        </span>
        <b className="tp-h" data-c="secondaryColor">
          {t("theme.pv.heading")}
        </b>
        <span className="tp-lead" data-c="textMutedColor">
          {t("theme.pv.lead")}
        </span>
        <span className="flex items-center gap-1">
          <span className="tp-btn" data-c="primaryColor">
            {t("theme.pv.request")}
          </span>
          <span className="tp-btn o" data-c="secondaryColor borderColor">
            {t("theme.pv.courses")}
          </span>
        </span>
      </div>
      <div className="tp-body" data-c="neutralColor">
        <Card level="B1" title={t("theme.pv.course3")} when={t("theme.pv.when1")} seats={t("theme.pv.seats", { count: 2 })} tone="ok" />
        {mobile ? null : <Card level="A2" title={t("theme.pv.course2")} when={t("theme.pv.when2")} seats={t("theme.pv.seats", { count: 1 })} tone="wa" />}
        <div className="tp-note" data-c="infoColor">
          <Icon name="info" size="s" />
          {t("theme.pv.note")}
        </div>
        <div className="tp-alerts">
          <span className="tp-pill ok" data-c="successColor">
            {t("theme.pv.paid")}
          </span>
          <span className="tp-pill er" data-c="errorColor">
            {t("theme.pv.overdue")}
          </span>
          <span className="tp-pill wa" data-c="warningColor">
            {t("theme.pv.pending")}
          </span>
          <span className="tp-pill in" data-c="infoColor">
            {t("theme.pv.info")}
          </span>
        </div>
      </div>
      <div className="tp-foot" data-c="secondaryColor">
        <span className="tp-dot" data-c="highlightColor" />
        {t("theme.pv.footer")}
        <span className="ms-auto">{t("theme.pv.year")}</span>
      </div>
    </div>
  );
}
