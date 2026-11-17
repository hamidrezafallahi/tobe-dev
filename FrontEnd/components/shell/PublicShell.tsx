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
  ["pub.nav.courses", "/courses"],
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
    <footer className="foot">
      <div className="wrap">
        <div className="ftop">
          <div className="fbrand">
            <Logo wordmark={false} size={64} />
            <div className="col" style={{ gap: 2 }}>
              <b className="ltr">Tobe &amp; 2b International Education Group, LTD.</b>
              <span className="ltr">www.2blanguage.com</span>
            </div>
          </div>
          <div className="fmid">
            <nav aria-label={t("pub.footMain")}>
              {FOOT_NAV.map(([label, href]) => (
                <Link key={href} href={href}>
                  {t(label)}
                </Link>
              ))}
            </nav>
            <SocialLinks />
          </div>
          <p className="ftag lat ltr">
            Better English
            <br />
            Brighter Future
          </p>
        </div>
        <div className="fsub">
          <nav aria-label={t("pub.footMore")}>
            {FOOT_MORE.map(([label, href]) => (
              <Link key={href} href={href}>
                {t(label)}
              </Link>
            ))}
          </nav>
          <div className="fcontact">
            <span>
              <Icon name="pin" size="s" />
              {contact.address}
            </span>
            <span className="num">
              <Icon name="phone" size="s" />
              {contact.phone}
            </span>
            <span>
              <Icon name="mail" size="s" />
              {contact.email}
            </span>
          </div>
        </div>
        <div className="fbot">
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
    <div className="pub">
      <a className="skip-link" href="#main">
        {t("shell.skip")}
      </a>
      <PublicHeader active={active} tone={tone} />
      <main id="main">{children}</main>
      {noFooter ? null : <PublicFooter />}
      {mobileCta ? <div className="mcta m-only">{mobileCta}</div> : null}
    </div>
  );
}
