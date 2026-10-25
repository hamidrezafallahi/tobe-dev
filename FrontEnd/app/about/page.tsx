import type { Metadata } from "next";
import Link from "next/link";

import PublicShell, { contactInfo } from "@components/shell/PublicShell";
import { JsonLd, ReviewCard } from "@components/site/blocks";
import ReviewForm from "@components/site/ReviewForm";
import { Crumbs, Icon, Ph, Stars } from "@components/ui/kit";
import { siteBaseUrl, siteName } from "@lib/api";
import { fa } from "@lib/fa";
import { serverGet } from "@lib/serverApi";
import type { InstituteReviews } from "@models/index";

export const revalidate = 600;

export const metadata: Metadata = {
  title: "دربارهٔ ما",
  description: "آشنایی با مؤسسه، مأموریت و شیوهٔ کلاس‌های آنلاین زندهٔ زبان در گروه‌های کوچک.",
  alternates: { canonical: "/about" },
};

const WHY: Array<[Parameters<typeof Icon>[0]["name"], string, string]> = [
  ["users", "کلاس‌های کم‌جمعیت", "حداکثر ۱۰ نفر در هر کلاس"],
  ["target", "تعیین سطح رایگان", "پیش از ثبت‌نام، با آزمون کوتاه"],
  ["video", "کلاس آنلاین زنده", "ویدیو، گفت‌وگو و وایت‌برد"],
  ["shield", "گواهی قابل استعلام", "با کد سریال، برای هر کسی"],
];

const RHYTHM: Array<[string, string, string]> = [
  ["گرم‌کردن", "۱۰ دقیقه", "گفت‌وگوی کوتاه دربارهٔ هفته"],
  ["ورودی تازه", "۲۰ دقیقه", "واژگان یا ساختار روی وایت‌برد"],
  ["تمرین", "۲۵ دقیقه", "شنیداری هم‌زمان و تمرین کلاسی"],
  ["گروه‌های کوچک", "۲۰ دقیقه", "کار دو یا سه‌نفره با زمان‌سنج"],
  ["جمع‌بندی", "۱۵ دقیقه", "بازخورد، واژه‌ها و تکلیف"],
];

export default async function AboutPage() {
  const reviews = await serverGet<InstituteReviews>("Reviews/institute?take=6");
  const contact = contactInfo();

  return (
    <PublicShell active="about">
      <JsonLd
        data={{
          "@context": "https://schema.org",
          "@type": "AboutPage",
          url: `${siteBaseUrl}/about`,
          about: { "@type": "EducationalOrganization", name: siteName, url: siteBaseUrl },
        }}
      />
      <section className="phead">
        <div className="wrap col gap-s">
          <Crumbs items={[["خانه", "/"], ["دربارهٔ ما"]]} />
          <h1 className="h1">دربارهٔ ما</h1>
          <p className="lead">آشنایی با مؤسسه، مأموریت و شیوهٔ کار ما</p>
        </div>
      </section>

      <section className="sect s">
        <div className="wrap split t-stack" style={{ ["--aside" as string]: "520px" }}>
          <div className="col gap-m">
            <span className="eyebrow">مأموریت ما</span>
            <h2 className="h1">آموزش زبان در کلاس‌های کوچک، با استادان باتجربه</h2>
            <div className="prose">
              <p>
                ما کلاس‌ها را کوچک نگه می‌داریم تا هر زبان‌آموز در هر جلسه فرصت صحبت کردن داشته باشد. کلاس‌ها آنلاین و زنده‌اند و ترکیبی از کار با کل کلاس و تمرین در گروه‌های کوچک دارند.
              </p>
              <p>استاد برای هر جلسه برنامهٔ روشنی دارد، واژه‌های تازه را سنجاق می‌کند تا در پنل زبان‌آموز بمانند و با نظرسنجی‌های کوتاه مطمئن می‌شود درس جا افتاده است.</p>
            </div>
          </div>
          <Ph label="عکس کلاس یا تیم آموزشی" style={{ aspectRatio: "4/3", borderRadius: 22 }} />
        </div>
      </section>

      <section className="sect s" style={{ background: "var(--card)", borderBlock: "1px solid var(--line)" }}>
        <div className="wrap col gap-l">
          <h2 className="h1">چرا tobe؟</h2>
          <div className="g" style={{ ["--c" as string]: 4, ["--ct" as string]: 2, ["--cm" as string]: 1 }}>
            {WHY.map(([icon, t, s]) => (
              <div key={t} className="card col gap-s">
                <span className="ico">
                  <Icon name={icon} />
                </span>
                <b className="h3">{t}</b>
                <span className="sm mut">{s}</span>
              </div>
            ))}
          </div>
        </div>
      </section>

      <section className="sect s">
        <div className="wrap col gap-l">
          <h2 className="h1">هر جلسه چطور پیش می‌رود</h2>
          <ol className="g" style={{ ["--c" as string]: 5, ["--ct" as string]: 3, ["--cm" as string]: 1, gap: 12 }}>
            {RHYTHM.map(([t, m, s], i) => (
              <li key={t} className="card s col gap-xs">
                <span className="lat" style={{ fontSize: 26, fontWeight: 600, color: "var(--teal-7)" }}>
                  {i + 1}
                </span>
                <b>{t}</b>
                <span className="xs tl m6">{m}</span>
                <span className="sm mut">{s}</span>
              </li>
            ))}
          </ol>
        </div>
      </section>

      <section className="sect s" id="reviews" style={{ background: "var(--card)", borderBlock: "1px solid var(--line)" }}>
        <div className="wrap col gap-l">
          <div className="row between wrap-r gap-m">
            <h2 className="h1">نظر زبان‌آموزان دربارهٔ مؤسسه</h2>
            {reviews && reviews.rating.count > 0 ? (
              <div className="row gap-s">
                <Stars value={reviews.rating.average} />
                <b className="num">{fa(reviews.rating.average)}</b>
                <span className="sm mut">({fa(reviews.rating.count)})</span>
              </div>
            ) : null}
          </div>
          {reviews && reviews.reviews.length > 0 ? (
            <div className="g" style={{ ["--c" as string]: 3, ["--ct" as string]: 2, ["--cm" as string]: 1 }}>
              {reviews.reviews.map((r) => (
                <ReviewCard key={r.id} r={r} />
              ))}
            </div>
          ) : (
            <p className="sm mut">هنوز نظری منتشر نشده است.</p>
          )}
          <div style={{ maxWidth: 640 }}>
            <ReviewForm />
          </div>
        </div>
      </section>

      <section className="sect s">
        <div className="wrap split t-stack" style={{ ["--aside" as string]: "480px" }}>
          <div className="col gap-m">
            <h2 className="h1">تماس با ما</h2>
            <div className="col gap-m">
              {(
                [
                  ["pin", "نشانی", contact.address],
                  ["phone", "تلفن پذیرش", contact.phone],
                  ["mail", "ایمیل", contact.email],
                ] as const
              ).map(([icon, t, v]) => (
                <div key={t} className="row gap-m">
                  <span className="ico">
                    <Icon name={icon} />
                  </span>
                  <div className="col" style={{ gap: 0 }}>
                    <span className="xs mut">{t}</span>
                    <b className={icon === "pin" ? undefined : "ltr"} style={{ textAlign: "start" }}>
                      {v}
                    </b>
                  </div>
                </div>
              ))}
            </div>
            <div className="row wrap-r gap-s">
              <Link className="btn pri" href="/placement-request">
                درخواست تعیین سطح
              </Link>
              <Link className="btn sec" href="/contact">
                <Icon name="mail" size="s" />
                ارسال پیام
              </Link>
              <Link className="btn sec" href="/verify">
                استعلام گواهی
              </Link>
            </div>
          </div>
          <Ph label="نقشهٔ دسترسی (لینک به نقشه)" icon="pin" style={{ aspectRatio: "4/3", borderRadius: 22 }} />
        </div>
      </section>
    </PublicShell>
  );
}
