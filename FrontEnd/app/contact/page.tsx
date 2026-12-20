import { publicMetadata } from "@lib/seo";
import type { Metadata } from "next";
import Link from "next/link";

import PublicShell from "@components/shell/PublicShell";
import { JsonLd } from "@components/site/blocks";
import { contactDetails } from "@components/site/contact";
import { Crumbs, Icon, type IconName } from "@components/ui/kit";
import { siteBaseUrl, siteName } from "@lib/api";
import { getI18n } from "@lib/i18n/server";
import { organizationLd } from "@lib/jsonld";

import ContactClient from "./ContactClient";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getI18n();
  return publicMetadata("/contact", {
    title: t("contactPage.title"),
    description: "سؤال، پیشنهاد یا درخواست مشاوره برای کلاس‌های زبان آنلاین؟ پیام بگذارید تا همکاران ما با شما تماس بگیرند.",
    alternates: { canonical: "/contact" },
  });
}

export default async function ContactPage() {
  const { t } = await getI18n();
  const contact = contactDetails(t);
  const rows: Array<[IconName, string, string, boolean]> = [
    ["pin", t("contactRows.address"), contact.address, false],
    ["phone", t("contactRows.phone"), contact.phone, true],
    ["mail", t("contactRows.email"), contact.email, true],
  ];

  return (
    <PublicShell active="contact">
      <JsonLd
        data={{
          "@context": "https://schema.org",
          "@type": "ContactPage",
          name: t("contactPage.title"),
          url: `${siteBaseUrl}/contact`,
          about: organizationLd(),
          ...(contact.email || contact.phone
            ? {
                mainEntity: {
                  "@type": "EducationalOrganization",
                  name: siteName,
                  url: siteBaseUrl,
                  ...(contact.email && contact.email.includes("@") ? { email: contact.email } : {}),
                  ...(contact.phone && /\d/.test(contact.phone) ? { telephone: contact.phone } : {}),
                },
              }
            : {}),
        }}
      />
      <section className="border-b border-(--line) bg-(--card) pt-7 pb-[22px] sm:pt-12 sm:pb-8">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-2">
          <Crumbs items={[[t("crumbs.home"), "/"], [t("contactPage.title")]]} />
          <h1 className="h1">{t("contactPage.title")}</h1>
          <p className="lead">{t("contactPage.lead")}</p>
        </div>
      </section>
      <section className="py-8 sm:py-12">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 grid grid-cols-1 items-start gap-5 sm:gap-6 desktop:gap-8 desktop:grid-cols-[minmax(0,1fr)_var(--aside,360px)] sm:grid-cols-[minmax(0,1fr)_var(--aside-t,300px)]" style={{ ["--aside" as string]: "340px", ["--aside-t" as string]: "280px" }}>
          <ContactClient />
          <aside className="flex flex-col gap-4">
            <div className="card flex flex-col gap-4">
              {rows.map(([icon, label, value, latin]) => (
                <div key={label} className="flex items-center gap-4">
                  <span className="ico">
                    <Icon name={icon} />
                  </span>
                  <div className="flex flex-col gap-3" style={{ gap: 0, minWidth: 0 }}>
                    <span className="xs mut">{label}</span>
                    <b className={latin ? "sm ltr" : "sm"} style={{ textAlign: "start", overflowWrap: "anywhere" }}>
                      {value}
                    </b>
                  </div>
                </div>
              ))}
            </div>
            <Link className="card flat flex items-center gap-4 hov" href="/faq">
              <span className="ico" style={{ background: "var(--card)" }}>
                <Icon name="faq" />
              </span>
              <span className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 0 }}>
                <b className="sm">{t("contactPage.faq")}</b>
                <span className="xs mut">{t("contactPage.faqSub")}</span>
              </span>
              <Icon name="chevL" size="s" />
            </Link>
          </aside>
        </div>
      </section>
    </PublicShell>
  );
}
