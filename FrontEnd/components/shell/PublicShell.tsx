import Link from "next/link";
import type { ReactNode } from "react";

import PublicHeader, { type PublicNavKey } from "@components/shell/PublicHeader";
import { contactAddress, contactEmail, contactPhone } from "@components/site/contact";
import { Logo } from "@components/ui/kit";

const CONTACT = { address: contactAddress, phone: contactPhone, email: contactEmail };

export function contactInfo() {
  return CONTACT;
}

function FootCol({ title, items }: { title: string; items: Array<[string, string?]> }) {
  return (
    <div className="col gap-s">
      <div className="h4" style={{ marginBottom: 6 }}>
        {title}
      </div>
      {items.map(([label, href]) =>
        href ? (
          <Link key={label} href={href}>
            {label}
          </Link>
        ) : (
          <span key={label}>{label}</span>
        )
      )}
    </div>
  );
}

export function PublicFooter() {
  const year = new Intl.DateTimeFormat("fa-IR-u-ca-persian", { year: "numeric" }).format(new Date());
  return (
    <footer className="foot">
      <div className="wrap">
        <div className="fcols">
          <div className="col gap-m">
            <Logo />
            <p style={{ maxWidth: "34ch" }}>کلاس‌های زندهٔ زبان در گروه‌های حداکثر ۱۰ نفره، با تعیین سطح رایگان و گواهی قابل استعلام.</p>
          </div>
          <FootCol title="یادگیری" items={[["دوره‌ها", "/courses"], ["برنامهٔ کلاس‌ها", "/schedule"], ["گرامر", "/grammar"], ["کتابخانه", "/library"]]} />
          <FootCol title="مؤسسه" items={[["دربارهٔ ما", "/about"], ["اساتید", "/teachers"], ["پرسش‌های پرتکرار", "/faq"], ["تماس با ما", "/contact"], ["استعلام گواهی", "/verify"], ["درخواست تعیین سطح", "/placement-request"]]} />
          <FootCol title="تماس" items={[[CONTACT.address], [CONTACT.phone], [CONTACT.email]]} />
        </div>
        <div className="fbot">
          <span>© {year} کالج زبان tobe</span>
          <span>فارسی · English</span>
        </div>
      </div>
    </footer>
  );
}

/** Public website frame: sticky header, page, footer and an optional sticky phone CTA. */
export default function PublicShell({
  active = "",
  children,
  mobileCta,
  noFooter,
}: {
  active?: PublicNavKey;
  children: ReactNode;
  mobileCta?: ReactNode;
  noFooter?: boolean;
}) {
  return (
    <div className="pub">
      <a className="skip-link" href="#main">
        پرش به محتوا
      </a>
      <PublicHeader active={active} />
      <main id="main">{children}</main>
      {noFooter ? null : <PublicFooter />}
      {mobileCta ? <div className="mcta m-only">{mobileCta}</div> : null}
    </div>
  );
}
