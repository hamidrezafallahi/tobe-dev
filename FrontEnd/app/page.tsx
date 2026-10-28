import Link from "next/link";

import PublicShell from "@components/shell/PublicShell";
import { CANDO, JsonLd, ReviewCard, TeacherCard } from "@components/site/blocks";
import FaqList from "@components/site/FaqList";
import { ArticleCard, BannerScene, CourseTile, HeroScene, SectionHead } from "@components/site/landing";
import { Bar, Icon, Lvl, Pill, Stars, type IconName } from "@components/ui/kit";
import { siteBaseUrl, siteName } from "@lib/api";
import { fa, timeFa, weekdayFa } from "@lib/fa";
import { serverGet } from "@lib/serverApi";
import { getPublishedFaqs } from "@lib/siteSettings";
import type { InstituteReviews, PublicCourseCard, PublicTeacherCard } from "@models/index";
import type { GrammarListItem, PublicSchedule, PublicScheduleItem } from "@models/redesign";

export const revalidate = 300;

const HIGHLIGHTS: Array<[IconName, string, string, string]> = [
  ["monitorPlay", "کلاس‌های آنلاین", "کلاس زنده از هر جا، در گروه‌های حداکثر ۱۰ نفره", "/courses"],
  ["user", "اساتید مجرب", "تجربه و تخصص در آموزش زبان انگلیسی", "/teachers"],
  ["note", "گرامر کاربردی", "قواعد پرکاربرد با مثال و تمرین کوتاه", "/grammar"],
  ["star", "پشتیبانی همیشگی", "همراه شما از تعیین سطح تا پایان دوره", "/contact"],
];

const STEPS: Array<[IconName, string, string]> = [
  ["target", "تعیین سطح رایگان", "فرم کوتاه را پر کنید؛ همکاران ما برای آزمون ۲۰ دقیقه‌ای تماس می‌گیرند."],
  ["users", "انتخاب کلاس", "کلاس هم‌سطح با ساعت مناسب و جای خالی را با کمک پذیرش انتخاب کنید."],
  ["card", "پرداخت شهریه", "فاکتور در پنل شماست؛ با پرداخت، ثبت‌نام فعال می‌شود."],
  ["video", "ورود به کلاس زنده", "از پنل یا پیامک یادآوری، یک کلیک تا کلاس فاصله دارید."],
];

const FEATURES: Array<[IconName, string, string]> = [
  ["video", "همه دیده می‌شوند", "ویدیو و صدای هم‌زمان تا ۱۰ نفر؛ استاد هر کسی را که کم صحبت کرده می‌بیند."],
  ["board", "وایت‌برد مشترک", "استاد می‌نویسد، شما همان لحظه تمرین می‌کنید."],
  ["audio", "شنیداری هم‌زمان", "فایل صوتی برای همه با هم پخش و متوقف می‌شود."],
  ["split", "گروه‌های کوچک", "تمرین دو یا سه‌نفره با زمان‌سنج و برگهٔ تمرین."],
  ["words", "واژه‌های جلسه", "واژه‌هایی که استاد سنجاق می‌کند در فلش‌کارت‌های شما می‌ماند."],
  ["poll", "نظرسنجی و بازخورد لحظه‌ای", "استاد با یک سؤال سریع می‌فهمد درس جا افتاده یا نه."],
];

export default async function HomePage() {
  const [courses, teachers, reviews, schedule, grammar, faqs] = await Promise.all([
    serverGet<PublicCourseCard[]>("PublicCourses"),
    serverGet<PublicTeacherCard[]>("Teachers"),
    serverGet<InstituteReviews>("Reviews/institute?take=3"),
    serverGet<PublicSchedule>("PublicSchedule"),
    serverGet<GrammarListItem[]>("Grammar"),
    getPublishedFaqs(5),
  ]);

  const topCourses = [...(courses ?? [])].sort((a, b) => b.openClassCount - a.openClassCount).slice(0, 4);
  const weekClasses = Object.values(
    (schedule?.items ?? [])
      .filter((i) => i.seatsLeft > 0 && new Date(i.endsAtUtc).getTime() > Date.now())
      .reduce<Record<number, PublicScheduleItem & { days: string[] }>>((acc, i) => {
        const day = weekdayFa(i.startsAtUtc);
        acc[i.classId] = acc[i.classId] ? { ...acc[i.classId], days: [...new Set([...acc[i.classId].days, day])] } : { ...i, days: [day] };
        return acc;
      }, {})
  ).slice(0, 4);
  const rating = reviews?.rating;

  return (
    <PublicShell
      active="home"
      tone="hero"
      mobileCta={
        <>
          <Link className="btn pri rnd block" href="/placement-request">
            تعیین سطح رایگان
          </Link>
          <Link className="btn sec rnd" href="/courses">
            دوره‌ها
          </Link>
        </>
      }
    >
      <JsonLd
        data={{
          "@context": "https://schema.org",
          "@graph": [
            {
              "@type": "EducationalOrganization",
              "@id": `${siteBaseUrl}/#org`,
              name: siteName,
              url: siteBaseUrl,
              description: "کلاس‌های آنلاین و زندهٔ زبان در گروه‌های حداکثر ۱۰ نفره",
              ...(rating && rating.count > 0
                ? { aggregateRating: { "@type": "AggregateRating", ratingValue: rating.average, reviewCount: rating.count, bestRating: 5 } }
                : {}),
            },
            { "@type": "WebSite", "@id": `${siteBaseUrl}/#site`, url: siteBaseUrl, name: siteName, inLanguage: "fa-IR", publisher: { "@id": `${siteBaseUrl}/#org` } },
          ],
        }}
      />

      <section className="lhero on-dark">
        <div className="wrap lhero-g">
          <div className="lhero-t">
            <span className="lhero-eye lat ltr">Learn English, Build Your Future</span>
            <h1>
              آموزش زبان انگلیسی <span className="l2">به روش مدرن و کاربردی</span>
            </h1>
            <p>با کلاس‌های آنلاین و زندهٔ ترمی در گروه‌های حداکثر ۱۰ نفره، گرامر، مکالمه و مهارت‌های زبانی را اصولی و قدم‌به‌قدم یاد بگیرید.</p>
            <div className="lhero-cta">
              <Link className="btn rnd bright lg" href="/placement-request">
                شروع یادگیری
                <Icon name="arrowL" />
              </Link>
              <Link className="btn rnd onnavy lg" href="/courses">
                دیدن دوره‌ها
              </Link>
            </div>
            <span className="lhero-term">
              <i aria-hidden="true" />
              {schedule?.termName ? `ثبت‌نام ترم ${schedule.termName} باز است` : "ثبت‌نام ترم جدید باز است"}
            </span>
          </div>
          <div className="lhero-a">
            <HeroScene />
          </div>
        </div>
      </section>

      <section className="lfeat" aria-labelledby="feat-h">
        <h2 id="feat-h" className="sr">
          ویژگی‌های کلاس‌ها
        </h2>
        <div className="wrap">
          <ul>
            {HIGHLIGHTS.map(([icon, t, s, href]) => (
              <li key={t}>
                <Link href={href}>
                  <Icon name={icon} size="l" />
                  <b>{t}</b>
                  <span>{s}</span>
                </Link>
              </li>
            ))}
          </ul>
        </div>
      </section>

      {topCourses.length > 0 ? (
        <section className="sect lsect" aria-labelledby="pop-h">
          <div className="wrap col gap-l">
            <SectionHead id="pop-h" title="دوره‌های پرطرفدار" href="/courses" />
            <div className="g" style={{ ["--c" as string]: 4, ["--ct" as string]: 2, ["--cm" as string]: 1 }}>
              {topCourses.map((c) => (
                <CourseTile key={c.id} c={c} />
              ))}
            </div>
          </div>
        </section>
      ) : null}

      <section className="sect lsect alt" aria-labelledby="lvl-h">
        <div className="wrap col gap-l">
          <SectionHead
            id="lvl-h"
            title="از کدام سطح شروع کنم؟"
            sub="سطح‌ها را با کاری که می‌توانید انجام دهید بشناسید؛ روی هر سطح بزنید تا دوره‌هایش را ببینید."
            href="/placement-request"
            more="تعیین سطح رایگان"
          />
          <div className="ladder">
            {CANDO.map(([l, n, p], i) => (
              <Link key={l} className="rung" href={`/courses?level=${l}`} style={{ minHeight: 170 + i * 26 }}>
                <span className="rl" style={{ color: i < 2 ? "var(--teal-7)" : i < 4 ? "var(--navy)" : "var(--ink)" }}>
                  {l}
                </span>
                <span className="rn">{n}</span>
                <p>{p}</p>
                <span className="rbar" style={{ background: i < 2 ? "var(--teal-l)" : i < 4 ? "var(--navy-2)" : "var(--ink)", opacity: 0.55 + i * 0.09 }} />
              </Link>
            ))}
          </div>
        </div>
      </section>

      {weekClasses.length > 0 ? (
        <section className="sect lsect" aria-labelledby="week-h">
          <div className="wrap col gap-l">
            <SectionHead id="week-h" title="کلاس‌های این هفته" href="/schedule" more="برنامهٔ کامل" />
            <div className="g" style={{ ["--c" as string]: 4, ["--ct" as string]: 2, ["--cm" as string]: 1 }}>
              {weekClasses.map((c) => (
                <Link key={c.classId} className="card s hov col gap-s" href={c.courseId ? `/courses/${c.courseId}` : "/schedule"}>
                  <div className="row between">
                    <Lvl level={c.level} />
                    <Pill tone={c.seatsLeft < 2 ? "warn" : "teal"}>{fa(c.seatsLeft)} جای خالی</Pill>
                  </div>
                  <b>{c.courseName ?? c.classTitle}</b>
                  <span className="sm mut row gap-xs">
                    <Icon name="clock" size="s" />
                    <span className="num">
                      {c.days.join(" و ")} · {timeFa(c.startsAtUtc)}
                    </span>
                  </span>
                  {c.teacherName ? (
                    <span className="sm mut row gap-xs">
                      <Icon name="user" size="s" />
                      {c.teacherName}
                    </span>
                  ) : null}
                  <Bar value={((c.capacity - c.seatsLeft) / Math.max(1, c.capacity)) * 100} tone={c.seatsLeft < 2 ? "warn" : ""} />
                </Link>
              ))}
            </div>
          </div>
        </section>
      ) : null}

      <section className="sect s lsect" aria-labelledby="cta-h">
        <div className="wrap">
          <div className="lbanner on-dark">
            <div className="lbanner-t">
              <h2 id="cta-h">یادگیری زبان، سرمایه‌گذاری برای آینده</h2>
              <p>انگلیسی درِ فرصت‌های تحصیلی، شغلی و سفر را باز می‌کند. با تعیین سطح رایگان شروع کنید و در کلاس هم‌سطح خودتان قدم‌به‌قدم پیش بروید.</p>
              <div>
                <Link className="btn rnd bright lg" href="/placement-request">
                  همین حالا ثبت‌نام کنید
                </Link>
              </div>
            </div>
            <div className="lbanner-a">
              <BannerScene />
            </div>
          </div>
        </div>
      </section>

      {grammar && grammar.length > 0 ? (
        <section className="sect lsect" aria-labelledby="art-h">
          <div className="wrap col gap-l">
            <SectionHead id="art-h" title="مقالات و نکات آموزشی" href="/grammar" />
            <div className="g" style={{ ["--c" as string]: 3, ["--ct" as string]: 3, ["--cm" as string]: 1 }}>
              {grammar.slice(0, 3).map((g) => (
                <ArticleCard key={g.id} g={g} />
              ))}
            </div>
          </div>
        </section>
      ) : null}

      {teachers && teachers.length > 0 ? (
        <section className="sect lsect alt" aria-labelledby="tch-h">
          <div className="wrap col gap-l">
            <SectionHead id="tch-h" title="اساتید ما" href="/teachers" more="همهٔ اساتید" />
            <div className="g mrow" style={{ ["--c" as string]: 4, ["--ct" as string]: 2, ["--cm" as string]: 1 }}>
              {teachers.slice(0, 4).map((t) => (
                <TeacherCard key={t.id} t={t} />
              ))}
            </div>
          </div>
        </section>
      ) : null}

      {reviews && reviews.reviews.length > 0 ? (
        <section className="sect lsect" aria-labelledby="rev-h">
          <div className="wrap col gap-l">
            <SectionHead
              id="rev-h"
              title="زبان‌آموزان چه می‌گویند"
              sub={
                <div className="row wrap-r gap-s">
                  <Stars value={reviews.rating.average} />
                  <b className="num">{fa(reviews.rating.average)} از ۵</b>
                  <span className="mut sm">· {fa(reviews.rating.count)} نظر تأییدشده</span>
                </div>
              }
              href="/about#reviews"
              more="نظرهای بیشتر"
            />
            <div className="g" style={{ ["--c" as string]: 3, ["--ct" as string]: 2, ["--cm" as string]: 1 }}>
              {reviews.reviews.map((r) => (
                <ReviewCard key={r.id} r={r} />
              ))}
            </div>
          </div>
        </section>
      ) : null}

      <section className="sect lsect alt" aria-labelledby="cls-h">
        <div className="wrap col gap-l">
          <SectionHead id="cls-h" title="کلاسی که برای حرف‌زدن ساخته شده" sub="نه برای جلسهٔ اداری؛ ابزارهای کلاس آنلاین ما برای تمرین و گفت‌وگو طراحی شده‌اند." href="/about" more="شیوهٔ کلاس‌ها" />
          <div className="g" style={{ ["--c" as string]: 3, ["--ct" as string]: 2, ["--cm" as string]: 1 }}>
            {FEATURES.map(([icon, t, s]) => (
              <div key={t} className="lfcard">
                <span className="ico">
                  <Icon name={icon} />
                </span>
                <div className="col gap-xs">
                  <h3 className="h4">{t}</h3>
                  <span className="sm mut">{s}</span>
                </div>
              </div>
            ))}
          </div>
        </div>
      </section>

      <section className="sect lsect" aria-labelledby="steps-h">
        <div className="wrap col gap-l">
          <SectionHead id="steps-h" title="از امروز تا اولین کلاس" />
          <ol className="g" style={{ ["--c" as string]: 4, ["--ct" as string]: 2, ["--cm" as string]: 1 }}>
            {STEPS.map(([icon, t, s], k) => (
              <li key={t} className="lfcard col">
                <div className="row between">
                  <span className="ico">
                    <Icon name={icon} />
                  </span>
                  <span className="lstep lat">{fa(k + 1)}</span>
                </div>
                <h3 className="h3">{t}</h3>
                <p className="sm mut">{s}</p>
              </li>
            ))}
          </ol>
        </div>
      </section>

      {faqs.length > 0 ? (
        <section className="sect s lsect alt" aria-labelledby="faq-h">
          <div className="wrap split rev t-stack" style={{ ["--aside" as string]: "340px" }}>
            <div className="col gap-m">
              <span className="eyebrow">پیش از ثبت‌نام</span>
              <h2 id="faq-h" className="h1">
                پرسش‌های پرتکرار
              </h2>
              <p className="mut">اگر پاسخ‌تان اینجا نیست، پیام بگذارید تا با شما تماس بگیریم.</p>
              <div className="row wrap-r gap-s">
                <Link className="btn sec rnd" href="/faq">
                  همهٔ پرسش‌ها
                </Link>
                <Link className="btn ghost rnd" href="/contact">
                  تماس با ما
                  <Icon name="arrowL" size="s" />
                </Link>
              </div>
            </div>
            <FaqList items={faqs} />
          </div>
        </section>
      ) : null}
    </PublicShell>
  );
}
