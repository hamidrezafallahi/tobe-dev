import type { Metadata } from "next";
import Link from "next/link";

import PublicShell, { contactInfo } from "@components/shell/PublicShell";
import { Crumbs, Icon, type IconName } from "@components/ui/kit";

import ContactClient from "./ContactClient";

export const metadata: Metadata = {
  title: "تماس با ما",
  description: "سؤال، پیشنهاد یا درخواست مشاوره برای کلاس‌های زبان آنلاین؟ پیام بگذارید تا همکاران ما با شما تماس بگیرند.",
  alternates: { canonical: "/contact" },
};

export default function ContactPage() {
  const contact = contactInfo();
  const rows: Array<[IconName, string, string, boolean]> = [
    ["pin", "نشانی", contact.address, false],
    ["phone", "تلفن پذیرش", contact.phone, true],
    ["mail", "ایمیل", contact.email, true],
  ];

  return (
    <PublicShell active="contact">
      <section className="phead">
        <div className="wrap col gap-s">
          <Crumbs items={[["خانه", "/"], ["تماس با ما"]]} />
          <h1 className="h1">تماس با ما</h1>
          <p className="lead">سؤال، پیشنهاد یا درخواست مشاوره دارید؟ پیام بگذارید تا با شما تماس بگیریم.</p>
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
                <b className="sm">پرسش‌های پرتکرار</b>
                <span className="xs mut">شاید پاسخ‌تان همین‌جا باشد</span>
              </span>
              <Icon name="chevL" size="s" />
            </Link>
          </aside>
        </div>
      </section>
    </PublicShell>
  );
}
