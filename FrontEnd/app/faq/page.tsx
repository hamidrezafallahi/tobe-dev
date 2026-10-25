import type { Metadata } from "next";
import Link from "next/link";

import PublicShell, { contactInfo } from "@components/shell/PublicShell";
import { JsonLd } from "@components/site/blocks";
import FaqList, { faqPageLd } from "@components/site/FaqList";
import { Crumbs, Empty, Icon } from "@components/ui/kit";
import { getPublishedFaqs } from "@lib/siteSettings";

export async function generateMetadata(): Promise<Metadata> {
  // Until the panel publishes a question the page is only an empty state, so keep it out of search results.
  const faqs = await getPublishedFaqs();
  return {
    title: "پرسش‌های پرتکرار",
    description: "پاسخ کوتاه پرسش‌های رایج پیش از ثبت‌نام: کلاس آنلاین، تعداد زبان‌آموزان هر کلاس، تعیین سطح، گواهی و پرداخت.",
    alternates: { canonical: "/faq" },
    robots: faqs.length ? undefined : { index: false, follow: true },
  };
}

export const revalidate = 60;

export default async function FaqPage() {
  const faqs = await getPublishedFaqs();
  const contact = contactInfo();

  return (
    <PublicShell>
      {faqs.length ? <JsonLd data={faqPageLd(faqs)} /> : null}
      <section className="phead">
        <div className="wrap col gap-s">
          <Crumbs items={[["خانه", "/"], ["پرسش‌های پرتکرار"]]} />
          <h1 className="h1">پرسش‌های پرتکرار</h1>
          <p className="lead">پاسخ کوتاه پرسش‌هایی که پیش از ثبت‌نام زیاد می‌شنویم.</p>
        </div>
      </section>
      <section className="sect s">
        <div className="wrap split t-stack" style={{ ["--aside" as string]: "340px" }}>
          {faqs.length ? (
            <FaqList items={faqs} />
          ) : (
            <div className="card">
              <Empty icon="faq" title="هنوز پرسشی منتشر نشده است" text="به‌زودی پاسخ پرسش‌های پرتکرار اینجا قرار می‌گیرد. تا آن موقع پیام بگذارید تا با شما تماس بگیریم." />
            </div>
          )}
          <aside className="col gap-m">
            <div className="card flat col gap-m">
              <span className="ico" style={{ background: "var(--card)" }}>
                <Icon name="chat" />
              </span>
              <b className="h3">پاسخ‌تان را پیدا نکردید؟</b>
              <p className="sm mut">پیام بگذارید تا همکاران ما در ساعت کاری با شما تماس بگیرند.</p>
              <Link className="btn pri block" href="/contact">
                ارسال پیام
              </Link>
              <Link className="btn sec block" href="/placement-request">
                درخواست تعیین سطح رایگان
              </Link>
            </div>
            <div className="note navy">
              <Icon name="phone" />
              <span className="sm">
                تلفن پذیرش: <b className="num ltr">{contact.phone}</b>
              </span>
            </div>
          </aside>
        </div>
      </section>
    </PublicShell>
  );
}
