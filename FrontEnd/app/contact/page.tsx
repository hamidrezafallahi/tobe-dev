import type { Metadata } from "next";
import Link from "next/link";

import PublicShell from "@components/shell/PublicShell";
import { contactDetails } from "@components/site/contact";
import { Crumbs, Icon, type IconName } from "@components/ui/kit";
import { getI18n } from "@lib/i18n/server";

import ContactClient from "./ContactClient";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getI18n();
  return {
    title: t("contactPage.title"),
    description: "سؤال، پیشنهاد یا درخواست مشاوره برای کلاس‌های زبان آنلاین؟ پیام بگذارید تا همکاران ما با شما تماس بگیرند.",
    alternates: { canonical: "/contact" },
  };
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
      <section className="phead">
        <div className="wrap col gap-s">
          <Crumbs items={[[t("crumbs.home"), "/"], [t("contactPage.title")]]} />
          <h1 className="h1">{t("contactPage.title")}</h1>
          <p className="lead">{t("contactPage.lead")}</p>
        </div>
      </section>
      <section className="sect s">
        <div className="wrap split" style={{ ["--aside" as string]: "340px", ["--aside-t" as string]: "280px" }}>
          <ContactClient />
          <aside className="col gap-m">
            <div className="card col gap-m">
              {rows.map(([icon, label, value, latin]) => (
                <div key={label} className="row gap-m">
                  <span className="ico">
                    <Icon name={icon} />
                  </span>
                  <div className="col" style={{ gap: 0, minWidth: 0 }}>
                    <span className="xs mut">{label}</span>
                    <b className={latin ? "sm ltr" : "sm"} style={{ textAlign: "start", overflowWrap: "anywhere" }}>
                      {value}
                    </b>
                  </div>
                </div>
              ))}
            </div>
            <Link className="card flat row gap-m hov" href="/faq">
              <span className="ico" style={{ background: "var(--card)" }}>
                <Icon name="faq" />
              </span>
              <span className="col grow" style={{ gap: 0 }}>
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
