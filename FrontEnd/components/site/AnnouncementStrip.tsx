"use client";

import Link from "next/link";
import type { CSSProperties } from "react";

import { useSiteAnnouncement } from "@components/site/SiteChrome";
import { Icon } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";
import { useHydrated } from "@lib/useNow";
import type { AnnouncementBar } from "@models/siteContent";

const HEX = /^#[0-9a-fA-F]{6}$/;

/**
 * Turns the link typed in the panel into a safe href: site paths stay relative, only http(s), mailto and tel are
 * allowed as absolute addresses (the API refuses everything else too).
 */
export function resolveAnnouncementHref(raw: string | null | undefined): { href: string; external: boolean } | null {
  const value = raw?.trim();
  if (!value) return null;
  if (/^https?:\/\//i.test(value)) return { href: value, external: true };
  if (/^(mailto|tel):/i.test(value)) return { href: value, external: true };
  if (value.startsWith("//") || /^[a-z][a-z0-9+.-]*:/i.test(value)) return null;
  return { href: `/${value.replace(/^\/+/, "")}`, external: false };
}

/** The strip itself; also used by the panel to preview a bar exactly as the site draws it. */
export function AnnouncementView({ bar, english = false, interactive = true }: { bar: Pick<AnnouncementBar, "messageFa" | "messageEn" | "linkUrl" | "backgroundColor" | "textColor" | "heightPx" | "backgroundImageUrl">; english?: boolean; interactive?: boolean }) {
  const message = (english ? bar.messageEn || bar.messageFa : bar.messageFa || bar.messageEn)?.trim();
  if (!message) return null;
  const link = resolveAnnouncementHref(bar.linkUrl);
  const style = {
    ["--abar-h" as string]: `${Math.min(160, Math.max(24, Math.round(bar.heightPx || 36)))}px`,
    backgroundColor: HEX.test(bar.backgroundColor) ? bar.backgroundColor : undefined,
    color: HEX.test(bar.textColor) ? bar.textColor : undefined,
    backgroundImage: bar.backgroundImageUrl ? `url("${encodeURI(bar.backgroundImageUrl)}")` : undefined,
  } as CSSProperties;
  const inner = (
    <>
      <span>{message}</span>
      {link ? (
        <span className="go">
          {english ? "Learn more" : "اطلاعات بیشتر"}
          <Icon name={english ? "arrowR" : "arrowL"} size="s" />
        </span>
      ) : null}
    </>
  );
  if (!link || !interactive)
    return (
      <div className="abar" style={style} role="note">
        {inner}
      </div>
    );
  return link.external ? (
    <a className="abar" href={link.href} style={style} target="_blank" rel="noopener noreferrer">
      {inner}
    </a>
  ) : (
    <Link className="abar" href={link.href} style={style}>
      {inner}
    </Link>
  );
}

/** Announcement bar above the public header (scheduled from /dashboard/announcement-bars); scrolls away with the page. */
export default function AnnouncementStrip() {
  const bar = useSiteAnnouncement();
  const { locale } = useI18n();
  // The server renders Persian; switch to English only after hydration so the first render matches.
  const hydrated = useHydrated();
  if (!bar) return null;
  return <AnnouncementView bar={bar} english={hydrated && locale === "en"} />;
}
