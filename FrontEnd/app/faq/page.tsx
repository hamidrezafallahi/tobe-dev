import type { Metadata } from "next";
import Link from "next/link";

import PublicShell from "@components/shell/PublicShell";
import { contactDetails } from "@components/site/contact";
import { JsonLd } from "@components/site/blocks";
import FaqList, { faqPageLd } from "@components/site/FaqList";
import { Crumbs, Empty, Icon } from "@components/ui/kit";
import { getI18n } from "@lib/i18n/server";
import { getPublishedFaqs } from "@lib/siteSettings";

export async function generateMetadata(): Promise<Metadata> {
  // Until the panel publishes a question the page is only an empty state, so keep it out of search results.
  const faqs = await getPublishedFaqs();
  const { t } = await getI18n();
  return {
    title: t("faqPage.title"),
    description: "پاسخ کوتاه پرسش‌های رایج پیش از ثبت‌نام: کلاس آنلاین، تعداد زبان‌آموزان هر کلاس، تعیین سطح، گواهی و پرداخت.",
    alternates: { canonical: "/faq" },
    robots: faqs.length ? undefined : { index: false, follow: true },
  };
}

export const revalidate = 60;

export default async function FaqPage() {
  const faqs = await getPublishedFaqs();
  const { t } = await getI18n();
  const contact = contactDetails(t);

  return (
    <PublicShell>
      {faqs.length ? <JsonLd data={faqPageLd(faqs)} /> : null}
      <section className="phead">
        <div className="wrap col gap-s">
          <Crumbs items={[[t("crumbs.home"), "/"], [t("faqPage.title")]]} />
          <h1 className="h1">{t("faqPage.title")}</h1>
          <p className="lead">{t("faqPage.lead")}</p>
        </div>
      </section>
      <section className="sect s">
        <div className="wrap split t-stack" style={{ ["--aside" as string]: "340px" }}>
          {faqs.length ? (
            <FaqList items={faqs} />
          ) : (
            <div className="card">
              <Empty icon="faq" title={t("faqPage.emptyT")} text={t("faqPage.emptyS")} />
            </div>
          )}
          <aside className="col gap-m">
            <div className="card flat col gap-m">
              <span className="ico" style={{ background: "var(--card)" }}>
                <Icon name="chat" />
              </span>
              <b className="h3">{t("faqPage.notFound")}</b>
              <p className="sm mut">{t("faqPage.notFoundS")}</p>
              <Link className="btn pri block" href="/contact">
                {t("faqPage.sendMessage")}
              </Link>
              <Link className="btn sec block" href="/placement-request">
                {t("faqPage.placement")}
              </Link>
            </div>
            <div className="note navy">
              <Icon name="phone" />
              <span className="sm">
                {t("faqPage.phone")} <b className="num ltr">{contact.phone}</b>
              </span>
            </div>
          </aside>
        </div>
      </section>
    </PublicShell>
  );
}
