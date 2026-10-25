import Link from "next/link";

import PublicShell from "@components/shell/PublicShell";
import { CANDO, CourseCard, JsonLd, ReviewCard, TeacherCard } from "@components/site/blocks";
import FaqList from "@components/site/FaqList";
import { Bar, Icon, Lvl, Pill, Stars } from "@components/ui/kit";
import { siteBaseUrl, siteName } from "@lib/api";
import { fa, timeFa, weekdayFa } from "@lib/fa";
import { serverGet } from "@lib/serverApi";
import { getPublishedFaqs } from "@lib/siteSettings";
import type { InstituteReviews, PublicCourseCard, PublicTeacherCard } from "@models/index";
import type { GrammarListItem, PublicSchedule, PublicScheduleItem } from "@models/redesign";

export const revalidate = 300;

const STEPS: Array<[Parameters<typeof Icon>[0]["name"], string, string]> = [
  ["target", "تعیین سطح رایگان", "فرم کوتاه را پر کنید؛ همکاران ما برای آزمون ۲۰ دقیقه‌ای تماس می‌گیرند."],
  ["users", "انتخاب کلاس", "کلاس هم‌سطح با ساعت مناسب و جای خالی را با کمک پذیرش انتخاب کنید."],
  ["card", "پرداخت شهریه", "فاکتور در پنل شماست؛ با پرداخت، ثبت‌نام فعال می‌شود."],
  ["video", "ورود به کلاس زنده", "از پنل یا پیامک یادآوری، یک کلیک تا کلاس فاصله دارید."],
];

const FEATURES: Array<[Parameters<typeof Icon>[0]["name"], string, string]> = [
  ["video", "همه دیده می‌شوند", "ویدیو و صدای هم‌زمان تا ۱۰ نفر؛ استاد هر کسی را که کم صحبت کرده می‌بیند."],
  ["board", "وایت‌برد مشترک", "استاد می‌نویسد، شما همان لحظه تمرین می‌کنید."],
  ["audio", "شنیداری هم‌زمان", "فایل صوتی برای همه با هم پخش و متوقف می‌شود."],
  ["split", "گروه‌های کوچک", "تمرین دو یا سه‌نفره با زمان‌سنج و برگهٔ تمرین."],
  ["words", "واژه‌های جلسه", "واژه‌هایی که استاد سنجاق می‌کند در فلش‌کارت‌های شما می‌ماند."],
  ["poll", "نظرسنجی و بازخورد لحظه‌ای", "استاد با یک سؤال سریع می‌فهمد درس جا افتاده یا نه."],
];

function HeroArt() {
  const tiles: Array<{ l: string; c: string; spk?: boolean; hand?: boolean; off?: boolean }> = [
    { l: "ا", c: "#335B78", spk: true },
    { l: "س", c: "#4A4466", hand: true },
    { l: "ن", c: "#3D5A4E" },
    { l: "م", c: "#29465F", off: true },
    { l: "آ", c: "#5A4A3E" },
  ];
  return (
    <div className="hero-art" aria-hidden="true">
      <div className="ha-top">
        <Pill tone="live" dot>
          زنده
        </Pill>
        <span className="lat ltr" style={{ color: "inherit" }}>
          General English · B1
        </span>
        <span className="ms-auto row gap-xs">
          <Icon name="users" size="s" />
          ۸ از ۱۰
        </span>
      </div>
      <div className="ha-grid">
        <div className="ha-board">
          <span className="xs" style={{ color: "#526372" }}>
            وایت‌برد کلاس
          </span>
          <b className="lat ltr" style={{ fontSize: 22, fontWeight: 600 }}>
            Present perfect continuous
          </b>
          <p className="lat ltr" style={{ fontSize: 18, lineHeight: 1.6 }}>
            I <span className="hl">have been learning</span> English <u>for</u> three years.
          </p>
          <p className="lat ltr" style={{ fontSize: 15, color: "#526372" }}>
            since 2023 · for 3 years · How long…?
          </p>
        </div>
        {tiles.map((t, i) => (
          <div
            key={i}
            className={`tile${t.off ? "" : " cam"}${t.spk ? " spk" : ""}`}
            style={{ background: t.off ? "var(--tile)" : `radial-gradient(120% 90% at 50% 10%, ${t.c}, #0F1C29)` }}
          >
            <span className="face" style={{ ["--av" as string]: "var(--av2)", width: "34%" }}>
              {t.l}
            </span>
            {t.hand ? (
              <span className="tbadge hand">
                <Icon name="hand" size="s" />
              </span>
            ) : null}
          </div>
        ))}
      </div>
      <div className="ha-bar">
        <span>
          <Icon name="mic" size="s" />
        </span>
        <span>
          <Icon name="video" size="s" />
        </span>
        <span>
          <Icon name="hand" size="s" />
        </span>
        <span>
          <Icon name="chat" size="s" />
        </span>
        <span className="r">
          <Icon name="phone" size="s" />
        </span>
      </div>
    </div>
  );
}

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
      mobileCta={
        <>
          <Link className="btn pri block" href="/placement-request">
            تعیین سطح رایگان
          </Link>
          <Link className="btn sec" href="/courses">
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

      <section className="hero">
        <div className="wrap hgrid">
          <div className="col gap-l">
            <span className="eyebrow">
              <Icon name="sparkle" size="s" />
              {schedule?.termName ? `ثبت‌نام ترم ${schedule.termName} باز است` : "ثبت‌نام ترم جدید باز است"}
            </span>
            <h1 className="h-xl">
              زبان را در کلاس زنده و <span className="hl">کم‌جمعیت</span> یاد بگیرید
            </h1>
            <p className="lead">
              کلاس‌های آنلاین حداکثر ۱۰ نفره با استاد، وایت‌برد مشترک و تمرین گروهی. با تعیین سطح رایگان شروع کنید و در پایان دوره گواهی قابل استعلام بگیرید.
            </p>
            <div className="row wrap-r gap-s m-col">
              <Link className="btn pri lg" href="/placement-request">
                تعیین سطح رایگان
                <Icon name="arrowL" />
              </Link>
              <Link className="btn sec lg" href="/courses">
                دیدن دوره‌ها
              </Link>
            </div>
            <div className="trust">
              <span>
                <Icon name="checkC" size="s" />
                حداکثر ۱۰ نفر در هر کلاس
              </span>
              <span>
                <Icon name="checkC" size="s" />
                تعیین سطح ۲۰ دقیقه‌ای
              </span>
              <span>
                <Icon name="checkC" size="s" />
                گواهی با کد استعلام
              </span>
            </div>
          </div>
          <div style={{ position: "relative" }}>
            <HeroArt />
            <div className="float-card dt-only" style={{ bottom: -22, insetInlineStart: -26 }}>
              <Icon name="words" size="l" />
              <span className="col" style={{ gap: 0 }}>
                <b>واژه‌های هر جلسه</b>
                <span className="xs mut">خودکار در «واژه‌های من» ذخیره می‌شود</span>
              </span>
            </div>
          </div>
        </div>
      </section>

      <section className="sect">
        <div className="wrap col gap-xl">
          <div className="row between wrap-r gap-l" style={{ alignItems: "flex-end" }}>
            <div className="col gap-s">
              <span className="eyebrow lat ltr" style={{ alignSelf: "flex-start" }}>
                Common European Framework · CEFR
              </span>
              <h2 className="h1">از کدام سطح شروع کنم؟</h2>
              <p className="lead">سطح‌ها را با کاری که می‌توانید انجام دهید بشناسید. روی هر سطح بزنید تا دوره‌هایش را ببینید.</p>
            </div>
            <Link className="btn sec" href="/placement-request">
              مطمئن نیستم؛ تعیین سطح می‌خواهم
            </Link>
          </div>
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

      {topCourses.length > 0 ? (
        <section className="sect" style={{ background: "var(--card)", borderBlock: "1px solid var(--line)" }}>
          <div className="wrap col gap-l">
            <div className="row between wrap-r">
              <h2 className="h1">دوره‌های این ترم</h2>
              <Link className="lnk" href="/courses">
                همهٔ {fa(courses?.length ?? 0)} دوره
                <Icon name="arrowL" size="s" />
              </Link>
            </div>
            <div className="g" style={{ ["--c" as string]: 4, ["--ct" as string]: 2, ["--cm" as string]: 1 }}>
              {topCourses.map((c) => (
                <CourseCard key={c.id} c={c} />
              ))}
            </div>
          </div>
        </section>
      ) : null}

      <section className="sect">
        <div className="wrap col gap-l">
          <h2 className="h1">از امروز تا اولین کلاس</h2>
          <ol className="g" style={{ ["--c" as string]: 4, ["--ct" as string]: 2, ["--cm" as string]: 1 }}>
            {STEPS.map(([icon, t, s], k) => (
              <li key={t} className="card col gap-s">
                <div className="row between">
                  <span className="ico">
                    <Icon name={icon} />
                  </span>
                  <span className="lat" style={{ fontSize: 34, fontWeight: 600, color: "var(--line)" }}>
                    {k + 1}
                  </span>
                </div>
                <h3 className="h3">{t}</h3>
                <p className="sm mut">{s}</p>
              </li>
            ))}
          </ol>
        </div>
      </section>

      <section className="sect" style={{ background: "var(--ink)", color: "#C9D7E4" }}>
        <div className="wrap col gap-l">
          <span className="eyebrow" style={{ color: "var(--teal-l)" }}>
            کلاس آنلاین tobe
          </span>
          <h2 className="h1" style={{ color: "#fff", maxWidth: "26ch" }}>
            کلاسی که برای حرف‌زدن ساخته شده، نه برای جلسهٔ اداری
          </h2>
          <div className="g" style={{ ["--c" as string]: 3, ["--ct" as string]: 2, ["--cm" as string]: 1, gap: 18 }}>
            {FEATURES.map(([icon, t, s]) => (
              <div key={t} className="row top gap-m">
                <span className="ico" style={{ background: "rgba(255,255,255,.08)", color: "var(--teal-l)" }}>
                  <Icon name={icon} />
                </span>
                <div className="col gap-xs">
                  <b style={{ color: "#fff" }}>{t}</b>
                  <span className="sm">{s}</span>
                </div>
              </div>
            ))}
          </div>
          <div>
            <Link className="btn white" href="/about">
              بیشتر دربارهٔ شیوهٔ کلاس‌ها
            </Link>
          </div>
        </div>
      </section>

      {teachers && teachers.length > 0 ? (
        <section className="sect">
          <div className="wrap col gap-l">
            <div className="row between wrap-r">
              <h2 className="h1">اساتید ما</h2>
              <Link className="lnk" href="/teachers">
                همهٔ اساتید
                <Icon name="arrowL" size="s" />
              </Link>
            </div>
            <div className="g" style={{ ["--c" as string]: 4, ["--ct" as string]: 2, ["--cm" as string]: 1 }}>
              {teachers.slice(0, 4).map((t) => (
                <TeacherCard key={t.id} t={t} />
              ))}
            </div>
          </div>
        </section>
      ) : null}

      {reviews && reviews.reviews.length > 0 ? (
        <section className="sect" style={{ background: "var(--card)", borderBlock: "1px solid var(--line)" }}>
          <div className="wrap col gap-l">
            <div className="row between wrap-r gap-l">
              <div className="col gap-s">
                <h2 className="h1">زبان‌آموزان چه می‌گویند</h2>
                <div className="row gap-s">
                  <Stars value={reviews.rating.average} />
                  <b className="num">{fa(reviews.rating.average)} از ۵</b>
                  <span className="mut sm">· {fa(reviews.rating.count)} نظر تأییدشده</span>
                </div>
              </div>
              <Link className="lnk" href="/about#reviews">
                نظرهای بیشتر
                <Icon name="arrowL" size="s" />
              </Link>
            </div>
            <div className="g" style={{ ["--c" as string]: 3, ["--ct" as string]: 2, ["--cm" as string]: 1 }}>
              {reviews.reviews.map((r) => (
                <ReviewCard key={r.id} r={r} />
              ))}
            </div>
          </div>
        </section>
      ) : null}

      {weekClasses.length > 0 ? (
        <section className="sect">
          <div className="wrap col gap-l">
            <div className="row between wrap-r">
              <h2 className="h1">کلاس‌های این هفته</h2>
              <Link className="lnk" href="/schedule">
                برنامهٔ کامل
                <Icon name="arrowL" size="s" />
              </Link>
            </div>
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

      {grammar && grammar.length > 0 ? (
        <section className="sect s">
          <div className="wrap col gap-l">
            <div className="row between wrap-r">
              <h2 className="h2">از درس‌های گرامر</h2>
              <Link className="lnk" href="/grammar">
                همهٔ درس‌ها
                <Icon name="arrowL" size="s" />
              </Link>
            </div>
            <div className="g" style={{ ["--c" as string]: 3, ["--ct" as string]: 3, ["--cm" as string]: 1 }}>
              {grammar.slice(0, 3).map((g) => (
                <Link key={g.id} className="card s hov col gap-xs" href={`/grammar/${g.slug}`}>
                  <div className="row between">
                    <Lvl level={g.level} />
                    <span className="xs mut">{fa(g.readMinutes)} دقیقه مطالعه</span>
                  </div>
                  <b className="lat" style={{ fontSize: 17 }}>
                    {g.title}
                  </b>
                  <span className="sm mut">{g.summary}</span>
                </Link>
              ))}
            </div>
          </div>
        </section>
      ) : null}

      {faqs.length > 0 ? (
        <section className="sect s" style={{ background: "var(--card)", borderBlock: "1px solid var(--line)" }}>
          <div className="wrap split rev t-stack" style={{ ["--aside" as string]: "340px" }}>
            <div className="col gap-m">
              <span className="eyebrow">پیش از ثبت‌نام</span>
              <h2 className="h1">پرسش‌های پرتکرار</h2>
              <p className="mut">اگر پاسخ‌تان اینجا نیست، پیام بگذارید تا با شما تماس بگیریم.</p>
              <div className="row wrap-r gap-s">
                <Link className="btn sec" href="/faq">
                  همهٔ پرسش‌ها
                </Link>
                <Link className="btn ghost" href="/contact">
                  تماس با ما
                  <Icon name="arrowL" size="s" />
                </Link>
              </div>
            </div>
            <FaqList items={faqs} />
          </div>
        </section>
      ) : null}

      <section className="sect s">
        <div className="wrap">
          <div className="card navy row between wrap-r gap-l" style={{ padding: "36px 40px" }}>
            <div className="col gap-s">
              <h2 className="h1">هنوز سطح‌تان را نمی‌دانید؟</h2>
              <p style={{ maxWidth: "52ch" }}>فرم ۲ دقیقه‌ای را پر کنید؛ برای آزمون شفاهی و کتبی ۲۰ دقیقه‌ای با شما تماس می‌گیریم. رایگان است.</p>
            </div>
            <div className="row wrap-r gap-s">
              <Link className="btn pri lg" href="/placement-request">
                درخواست تعیین سطح
              </Link>
              <Link className="btn onnavy lg" href="/schedule">
                برنامهٔ کلاس‌ها
              </Link>
            </div>
          </div>
        </div>
      </section>
    </PublicShell>
  );
}

