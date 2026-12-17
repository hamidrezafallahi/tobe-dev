"use client";

import Link from "next/link";
import type { ReactNode } from "react";

import PublicHeader, { type PublicNavKey } from "@components/shell/PublicHeader";
import { contactDetails } from "@components/site/contact";
import SocialLinks from "@components/site/SocialLinks";
import { Icon, Logo } from "@components/ui/kit";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";

const FOOT_NAV: Array<[MessageKey, string]> = [
  ["pub.nav.home", "/"],
  ["programPublic.title", "/programs"],
  ["pub.nav.grammar", "/grammar"],
  ["pub.nav.vocabulary", "/vocabulary"],
  ["pub.nav.articles", "/articles"],
  ["pub.nav.teachers", "/teachers"],
  ["pub.nav.about", "/about"],
  ["pub.nav.contact", "/contact"],
];

const FOOT_MORE: Array<[MessageKey, string]> = [
  ["pub.nav.schedule", "/schedule"],
  ["pub.nav.placementRequest", "/placement-request"],
  ["pub.nav.vocabPractice", "/vocabulary/practice"],
  ["pub.nav.library", "/library"],
  ["pub.nav.faq", "/faq"],
  ["pub.nav.verify", "/verify"],
  ["pub.nav.feedback", "/feedback"],
];

export function PublicFooter() {
  const { t, locale } = useI18n();
  const contact = contactDetails(t);
  const year =
    locale === "fa" ? new Intl.DateTimeFormat("fa-IR-u-ca-persian", { year: "numeric" }).format(new Date()) : String(new Date().getFullYear());
  return (
    <footer className="bg-(--foot) pt-9 pb-6 text-[14px] text-(--foot-fg) sm:pt-11 [&_a:hover]:text-white! [&_:focus-visible]:outline-white! print:hidden">
      <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10">
        <div className="grid items-center justify-items-center gap-[22px] text-center sm:grid-cols-[minmax(0,1fr)_auto] sm:justify-items-stretch sm:gap-6 sm:text-start desktop:grid-cols-[minmax(0,1.1fr)_minmax(0,1.3fr)_minmax(0,.7fr)] desktop:gap-7">
          <div className="flex min-w-0 flex-col items-center gap-2.5 sm:flex-row sm:gap-3.5 [&_.mk]:size-16!">
            <Logo wordmark={false} size={64} />
            <div className="flex flex-col gap-0.5 max-sm:items-center">
              <b className="ltr max-w-[25ch] text-[15px]/[1.55] font-bold text-white max-sm:text-center!">Tobe &amp; 2b International Education Group, LTD.</b>
              <span className="ltr text-[13px] max-sm:text-center!">www.2blanguage.com</span>
            </div>
          </div>
          <div className="flex flex-col items-center gap-4 sm:col-span-full sm:row-start-2 sm:items-start desktop:col-auto desktop:row-auto desktop:items-center">
            <nav className="flex flex-wrap justify-center gap-x-[22px] gap-y-1.5 sm:justify-start desktop:justify-center" aria-label={t("pub.footMain")}>
              {FOOT_NAV.map(([label, href]) => (
                <Link key={href} href={href}>
                  {t(label)}
                </Link>
              ))}
            </nav>
            <SocialLinks />
          </div>
          <p className="lat ltr justify-self-center text-[15px]/[1.6] text-white italic opacity-[.92] max-sm:text-center! sm:justify-self-end sm:text-[17px]/[1.6]">
            Better English
            <br />
            Brighter Future
          </p>
        </div>
        <div className="mt-[30px] flex flex-col flex-wrap items-center justify-between gap-x-7 gap-y-3 border-t border-white/12 pt-[22px] text-center sm:flex-row sm:text-start">
          <nav className="flex flex-wrap justify-center gap-x-5 gap-y-1.5 sm:justify-start" aria-label={t("pub.footMore")}>
            <Link href="/developers/mcp">{locale === "fa" ? "مستندات MCP" : "MCP documentation"}</Link>
            {FOOT_MORE.map(([label, href]) => (
              <Link key={href} href={href} className="font-medium text-white! hover:underline! hover:underline-offset-[5px]">
                {t(label)}
              </Link>
            ))}
          </nav>
          <div className="flex flex-wrap justify-center gap-x-5 gap-y-1.5 sm:justify-start [&>span]:inline-flex [&>span]:items-center [&>span]:gap-1.5 [&_svg]:text-(--teal-l-on-ink)">
            <span>
              <Icon name="pin" size="s" />
              {contact.address}
            </span>
            <span className="tabular-nums">
              <Icon name="phone" size="s" />
              {contact.phone}
            </span>
            <span>
              <Icon name="mail" size="s" />
              {contact.email}
            </span>
          </div>
        </div>
        <div className="mt-5 flex flex-wrap justify-center gap-4 border-t border-white/12 pt-[18px] text-center text-[13px] sm:justify-between sm:text-start">
          <span>{t("pub.copyright", { year })}</span>
          <span>فارسی · English</span>
        </div>
      </div>
    </footer>
  );
}

/** Public website frame: sticky header, page, footer and an optional sticky phone CTA. `tone="hero"` lets the
 *  page's first section run under a transparent header (home page). */
export default function PublicShell({
  active = "",
  children,
  mobileCta,
  noFooter,
  tone,
}: {
  active?: PublicNavKey;
  children: ReactNode;
  mobileCta?: ReactNode;
  noFooter?: boolean;
  tone?: "hero";
}) {
  const { t } = useI18n();
  return (
    <div className="flex min-h-dvh flex-col bg-(--paper) [&>main]:flex-1">
      <a className="skip-link" href="#main">
        {t("shell.skip")}
      </a>
      <PublicHeader active={active} tone={tone} />
      <main id="main">{children}</main>
      {noFooter ? null : <PublicFooter />}
      {mobileCta ? <div data-mobile-cta className="m-only sticky bottom-0 z-30 flex items-center gap-3 border-t border-(--line) bg-(--card) px-4 pt-3 pb-[calc(12px+env(safe-area-inset-bottom))] shadow-[0_-6px_20px_rgba(11,35,64,.06)] print:hidden">{mobileCta}</div> : null}
    </div>
  );
}
