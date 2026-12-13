import Link from "next/link";

import PublicShell from "@components/shell/PublicShell";
import { CANDO, JsonLd, ReviewCard, TeacherCard } from "@components/site/blocks";
import FaqList from "@components/site/FaqList";
import { ArticleCard, BannerScene, BlogCard, CourseTile, HeroScene, SectionHead } from "@components/site/landing";
import { classModeKeys } from "@components/site/levels";
import { Bar, Icon, Lvl, Pill, Stars, type IconName } from "@components/ui/kit";
import { catalogClassHref } from "@lib/programSeo";
import { legacyRedirectMap } from "@lib/legacyCourseRedirects";
import type { ProgramCard } from "@lib/programPublic";
import { siteBaseUrl, siteName } from "@lib/api";
import type { MessageKey } from "@lib/i18n/messages";
import { getI18n } from "@lib/i18n/server";
import { serverGet } from "@lib/serverApi";
import { getPublishedFaqs } from "@lib/siteSettings";
import type { ArticleSummary } from "@models/articles";
import type { InstituteReviews, PublicCourseCard, PublicTeacherCard } from "@models/index";
import type { GrammarListItem, PublicSchedule, PublicScheduleItem } from "@models/redesign";

export const revalidate = 300;

const HIGHLIGHTS: Array<[IconName, MessageKey, MessageKey, string]> = [
  ["monitorPlay", "homePage.hl.onlineT", "homePage.hl.onlineS", "/programs"],
  ["user", "homePage.hl.teachersT", "homePage.hl.teachersS", "/teachers"],
  ["note", "homePage.hl.grammarT", "homePage.hl.grammarS", "/grammar"],
  ["star", "homePage.hl.supportT", "homePage.hl.supportS", "/contact"],
];

const STEPS: Array<[IconName, MessageKey, MessageKey]> = [
  ["target", "homePage.step.placementT", "homePage.step.placementS"],
  ["users", "homePage.step.classT", "homePage.step.classS"],
  ["card", "homePage.step.payT", "homePage.step.payS"],
  ["video", "homePage.step.joinT", "homePage.step.joinS"],
];

const FEATURES: Array<[IconName, MessageKey, MessageKey]> = [
  ["video", "homePage.feat.seenT", "homePage.feat.seenS"],
  ["board", "homePage.feat.boardT", "homePage.feat.boardS"],
  ["audio", "homePage.feat.audioT", "homePage.feat.audioS"],
  ["split", "homePage.feat.groupsT", "homePage.feat.groupsS"],
  ["words", "homePage.feat.wordsT", "homePage.feat.wordsS"],
  ["poll", "homePage.feat.pollT", "homePage.feat.pollS"],
];

export default async function HomePage() {
  const { t, num, fmtTime, fmtWeekday, list } = await getI18n();
  const [courses, teachers, reviews, schedule, grammar, faqs, articles, programs] = await Promise.all([
    serverGet<PublicCourseCard[]>("PublicCourses",0),
    serverGet<PublicTeacherCard[]>("Teachers"),
    serverGet<InstituteReviews>("Reviews/institute?take=3"),
    serverGet<PublicSchedule>("PublicSchedule",0),
    serverGet<GrammarListItem[]>("Grammar"),
    getPublishedFaqs(5),
    serverGet<ArticleSummary[]>("Articles"),
    serverGet<ProgramCard[]>("PublicPrograms",0),
  ]);
  // Newest blog articles first, topped up with grammar lessons so the row always has three cards.
  const latestArticles = (articles ?? []).slice(0, 3);
  const fillGrammar = (grammar ?? []).slice(0, 3 - latestArticles.length);

  const redirected=await legacyRedirectMap(courses,programs);
  const topPrograms=[...(programs??[])].sort((a,b)=>b.openClassCount-a.openClassCount||a.sortOrder-b.sortOrder||a.id-b.id).slice(0,4);
  const topCourses = [...(courses ?? [])].filter(c=>!redirected.has(c.id)).sort((a, b) => b.openClassCount - a.openClassCount).slice(0, 4);
  const weekClasses = Object.values(
    (schedule?.items ?? [])
      .filter((i) => i.seatsLeft > 0 && new Date(i.endsAtUtc).getTime() > Date.now())
      .reduce<Record<number, PublicScheduleItem & { days: string[] }>>((acc, i) => {
        const day = fmtWeekday(i.startsAtUtc);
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
            {t("homePage.ctaPlacement")}
          </Link>
          <Link className="btn sec rnd" href="/programs">
            {t("homePage.ctaCourses")}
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
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 lhero-g">
          <div className="lhero-t">
            <span className="lhero-eye lat ltr">Learn English, Build Your Future</span>
            <h1>
              {t("homePage.heroTitle")} <span className="l2">{t("homePage.heroTitle2")}</span>
            </h1>
            <p>{t("homePage.heroText")}</p>
            <div className="lhero-cta">
              <Link className="btn rnd bright lg" href="/placement-request">
                {t("homePage.start")}
                <Icon name="arrowL" />
              </Link>
              <Link className="btn rnd onnavy lg" href="/programs">
                {t("homePage.seeCourses")}
              </Link>
            </div>
            <span className="lhero-term">
              <i aria-hidden="true" />
              {schedule?.termName ? t("homePage.termOpen", { term: schedule.termName }) : t("homePage.newTermOpen")}
            </span>
          </div>
          <div className="lhero-a">
            <HeroScene />
          </div>
        </div>
      </section>

      <section className="lfeat" aria-labelledby="feat-h">
        <h2 id="feat-h" className="sr-only">
          {t("homePage.featuresH")}
        </h2>
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10">
          <ul>
            {HIGHLIGHTS.map(([icon, title, sub, href]) => (
              <li key={title}>
                <Link href={href}>
                  <Icon name={icon} size="l" />
                  <b>{t(title)}</b>
                  <span>{t(sub)}</span>
                </Link>
              </li>
            ))}
          </ul>
        </div>
      </section>

      {topPrograms.length > 0 ? (
        <section className="py-11 sm:py-15 desktop:py-14 lsect"><div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-6"><SectionHead title={t("programPublic.title")} id="program-h" href="/programs"/><div className="grid grid-cols-1 sm:grid-cols-2 desktop:grid-cols-4 gap-4">{topPrograms.map(p=><Link className="card hov flex flex-col gap-2 min-w-0" key={p.id} href={`/programs/${p.id}`}><span className="xs mut">{p.language}</span><b className="h3 break-words">{p.name}</b>{p.shortDescription?<p className="sm break-words">{p.shortDescription}</p>:null}<div className="flex flex-wrap gap-1">{p.levels.map(l=><Lvl key={l} level={l}/>)}</div><span className="sm mut">{t("programPublic.openCount",{count:p.openClassCount})}</span></Link>)}</div></div></section>
      ) : null}
      {topCourses.length > 0 ? (
        <section className="py-11 sm:py-15 desktop:py-14 lsect" aria-labelledby="pop-h">
          <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-6">
            <SectionHead id="pop-h" title={t("programPublic.legacy")} href="/courses" />
            <div className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-2 desktop:grid-cols-4">
              {topCourses.map((c) => (
                <CourseTile key={c.id} c={c} />
              ))}
            </div>
          </div>
        </section>
      ) : null}

      <section className="py-11 sm:py-15 desktop:py-14 lsect alt" aria-labelledby="lvl-h">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-6">
          <SectionHead
            id="lvl-h"
            title={t("homePage.levelH")}
            sub={t("homePage.levelSub")}
            href="/placement-request"
            more={t("homePage.ctaPlacement")}
          />
          <div className="ladder">
            {CANDO.map(([l, n, p], i) => (
              <Link key={l} className="rung" href={`/programs?level=${l}`} style={{ minHeight: 170 + i * 26 }}>
                <span className="rl" style={{ color: i < 2 ? "var(--teal-7)" : i < 4 ? "var(--navy)" : "var(--ink)" }}>
                  {l}
                </span>
                <span className="rn">{t(n)}</span>
                <p>{t(p)}</p>
                <span className="rbar" style={{ background: i < 2 ? "var(--teal-l)" : i < 4 ? "var(--navy-2)" : "var(--ink)", opacity: 0.55 + i * 0.09 }} />
              </Link>
            ))}
          </div>
        </div>
      </section>

      {weekClasses.length > 0 ? (
        <section className="py-11 sm:py-15 desktop:py-14 lsect" aria-labelledby="week-h">
          <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-6">
            <SectionHead id="week-h" title={t("homePage.weekH")} href="/schedule" more={t("homePage.fullSchedule")} />
            <div className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-2 desktop:grid-cols-4">
              {weekClasses.map((c) => (
                <Link key={c.classId} className="card s hov flex flex-col gap-2" href={catalogClassHref(c) ?? "/schedule"}>
                  <div className="flex items-center gap-3 justify-between">
                    <Lvl level={c.level} />
                    <Pill tone={c.seatsLeft < 2 ? "warn" : "teal"}>{t("homePage.seatsLeft", { count: c.seatsLeft })}</Pill>
                  </div>
                  <b>{c.programName ?? c.courseName ?? c.classTitle}</b>
                  <span className="sm mut flex items-center gap-1">
                    <Icon name="clock" size="s" />
                    <span className="tabular-nums">
                      {list(c.days)} · {fmtTime(c.startsAtUtc)}
                    </span>
                  </span>
                  {c.teacherName ? (
                    <span className="sm mut flex items-center gap-1">
                      <Icon name="user" size="s" />
                      {c.teacherName}
                    </span>
                  ) : null}
                  {classModeKeys(c).length ? (
                    <span className="sm mut flex items-center gap-1">
                      <Icon name={c.deliveryMode === "InPerson" ? "pin" : "users"} size="s" />
                      {classModeKeys(c).map((k) => t(k)).join(" · ")}
                    </span>
                  ) : null}
                  <Bar value={((c.capacity - c.seatsLeft) / Math.max(1, c.capacity)) * 100} tone={c.seatsLeft < 2 ? "warn" : ""} />
                </Link>
              ))}
            </div>
          </div>
        </section>
      ) : null}

      <section className="py-8 sm:py-12 lsect" aria-labelledby="cta-h">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10">
          <div className="lbanner on-dark">
            <div className="lbanner-t">
              <h2 id="cta-h">{t("homePage.bannerH")}</h2>
              <p>{t("homePage.bannerText")}</p>
              <div>
                <Link className="btn rnd bright lg" href="/placement-request">
                  {t("homePage.signupNow")}
                </Link>
              </div>
            </div>
            <div className="lbanner-a">
              <BannerScene />
            </div>
          </div>
        </div>
      </section>

      {latestArticles.length + fillGrammar.length > 0 ? (
        <section className="py-11 sm:py-15 desktop:py-14 lsect" aria-labelledby="art-h">
          <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-6">
            <SectionHead id="art-h" title={t("homePage.articles")} href={latestArticles.length ? "/articles" : "/grammar"} />
            <div className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-3">
              {latestArticles.map((a) => (
                <BlogCard key={`a${a.id}`} a={a} />
              ))}
              {fillGrammar.map((g) => (
                <ArticleCard key={g.id} g={g} />
              ))}
            </div>
          </div>
        </section>
      ) : null}

      {teachers && teachers.length > 0 ? (
        <section className="py-11 sm:py-15 desktop:py-14 lsect alt" aria-labelledby="tch-h">
          <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-6">
            <SectionHead id="tch-h" title={t("homePage.ourTeachers")} href="/teachers" more={t("homePage.allTeachers")} />
            <div className="grid gap-3 sm:gap-5 sm:grid-cols-2 desktop:grid-cols-4 max-sm:-mx-4 max-sm:snap-x max-sm:snap-mandatory max-sm:auto-cols-[82%] max-sm:grid-flow-col max-sm:grid-cols-none max-sm:overflow-x-auto max-sm:px-4 max-sm:pb-1 max-sm:scroll-px-4 max-sm:[scrollbar-width:none] max-sm:[&>*]:snap-start max-sm:[&::-webkit-scrollbar]:hidden">
              {teachers.slice(0, 4).map((tc) => (
                <TeacherCard key={tc.id} t={tc} />
              ))}
            </div>
          </div>
        </section>
      ) : null}

      {reviews && reviews.reviews.length > 0 ? (
        <section className="py-11 sm:py-15 desktop:py-14 lsect" aria-labelledby="rev-h">
          <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-6">
            <SectionHead
              id="rev-h"
              title={t("homePage.reviewsH")}
              sub={
                <div className="flex items-center flex-wrap gap-2">
                  <Stars value={reviews.rating.average} />
                  <b className="tabular-nums">{t("homePage.ratingOf", { value: num(reviews.rating.average) })}</b>
                  <span className="mut sm">{t("homePage.approvedReviews", { count: reviews.rating.count })}</span>
                </div>
              }
              href="/about#reviews"
              more={t("homePage.moreReviews")}
            />
            <div className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-2 desktop:grid-cols-3">
              {reviews.reviews.map((r) => (
                <ReviewCard key={r.id} r={r} />
              ))}
            </div>
          </div>
        </section>
      ) : null}

      <section className="py-11 sm:py-15 desktop:py-14 lsect alt" aria-labelledby="cls-h">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-6">
          <SectionHead id="cls-h" title={t("homePage.classH")} sub={t("homePage.classSub")} href="/about" more={t("homePage.howClasses")} />
          <div className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-2 desktop:grid-cols-3">
            {FEATURES.map(([icon, title, sub]) => (
              <div key={title} className="lfcard">
                <span className="ico">
                  <Icon name={icon} />
                </span>
                <div className="flex flex-col gap-1">
                  <h3 className="h4">{t(title)}</h3>
                  <span className="sm mut">{t(sub)}</span>
                </div>
              </div>
            ))}
          </div>
        </div>
      </section>

      <section className="py-11 sm:py-15 desktop:py-14 lsect" aria-labelledby="steps-h">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-6">
          <SectionHead id="steps-h" title={t("homePage.stepsH")} />
          <ol className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-2 desktop:grid-cols-4">
            {STEPS.map(([icon, title, sub], k) => (
              <li key={title} className="lfcard flex-col">
                <div className="flex items-center gap-3 justify-between">
                  <span className="ico">
                    <Icon name={icon} />
                  </span>
                  <span className="lstep lat">{num(k + 1)}</span>
                </div>
                <h3 className="h3">{t(title)}</h3>
                <p className="sm mut">{t(sub)}</p>
              </li>
            ))}
          </ol>
        </div>
      </section>

      {faqs.length > 0 ? (
        <section className="py-8 sm:py-12 lsect alt" aria-labelledby="faq-h">
          <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 grid grid-cols-1 items-start gap-5 sm:gap-6 desktop:gap-8 desktop:grid-cols-[var(--aside,360px)_minmax(0,1fr)] max-desktop:[&>[data-sticky-aside]]:static" style={{ ["--aside" as string]: "340px" }}>
            <div className="flex flex-col gap-4">
              <span className="eyebrow">{t("homePage.faqEyebrow")}</span>
              <h2 id="faq-h" className="h1">
                {t("homePage.faqH")}
              </h2>
              <p className="mut">{t("homePage.faqText")}</p>
              <div className="flex items-center flex-wrap gap-2">
                <Link className="btn sec rnd" href="/faq">
                  {t("homePage.allQuestions")}
                </Link>
                <Link className="btn ghost rnd" href="/contact">
                  {t("homePage.contactUs")}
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
