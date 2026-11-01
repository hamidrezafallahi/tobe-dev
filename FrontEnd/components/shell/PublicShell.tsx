import Link from "next/link";
import type { ReactNode } from "react";

import PublicHeader, { type PublicNavKey } from "@components/shell/PublicHeader";
import { contactAddress, contactEmail, contactPhone } from "@components/site/contact";
import SocialLinks from "@components/site/SocialLinks";
import { Icon, Logo } from "@components/ui/kit";

const CONTACT = { address: contactAddress, phone: contactPhone, email: contactEmail };

export function contactInfo() {
  return CONTACT;
}

const FOOT_NAV: Array<[string, string]> = [
  ["خانه", "/"],
  ["دوره‌ها", "/courses"],
  ["گرامر", "/grammar"],
  ["واژه‌ها", "/vocabulary"],
  ["اساتید", "/teachers"],
  ["درباره ما", "/about"],
  ["تماس", "/contact"],
];

const FOOT_MORE: Array<[string, string]> = [
  ["برنامهٔ کلاس‌ها", "/schedule"],
  ["درخواست تعیین سطح", "/placement-request"],
  ["کتابخانه", "/library"],
  ["پرسش‌های پرتکرار", "/faq"],
  ["استعلام گواهی", "/verify"],
];

export function PublicFooter() {
  const year = new Intl.DateTimeFormat("fa-IR-u-ca-persian", { year: "numeric" }).format(new Date());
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
            <nav aria-label="پیوندهای اصلی">
              {FOOT_NAV.map(([label, href]) => (
                <Link key={href} href={href}>
                  {label}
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
          <nav aria-label="پیوندهای بیشتر">
            {FOOT_MORE.map(([label, href]) => (
              <Link key={href} href={href}>
                {label}
              </Link>
            ))}
          </nav>
          <div className="fcontact">
            <span>
              <Icon name="pin" size="s" />
              {CONTACT.address}
            </span>
            <span className="num">
              <Icon name="phone" size="s" />
              {CONTACT.phone}
            </span>
            <span>
              <Icon name="mail" size="s" />
              {CONTACT.email}
            </span>
          </div>
        </div>
        <div className="fbot">
          <span>© {year} کالج زبان tobe</span>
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
  return (
    <div className="pub">
      <a className="skip-link" href="#main">
        پرش به محتوا
      </a>
      <PublicHeader active={active} tone={tone} />
      <main id="main">{children}</main>
      {noFooter ? null : <PublicFooter />}
      {mobileCta ? <div className="mcta m-only">{mobileCta}</div> : null}
    </div>
  );
}
