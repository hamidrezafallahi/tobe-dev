import ResponsiveList from "@components/ui/ResponsiveList";
import type { Metadata } from "next";
import Link from "next/link";
import { notFound, redirect, permanentRedirect } from "next/navigation";
import { legacyRedirectFor, finalLegacyMode, finalLegacyRedirectFor } from "@lib/legacyCourseRedirects";
import { parsePublicClassId } from "@lib/programPublic";

import PublicShell from "@components/shell/PublicShell";
import { JsonLd, MODE_KEY, ReviewCard, canDo } from "@components/site/blocks";
import { instituteAddress } from "@components/site/contact";
import { Av, Crumbs, Icon, Lvl, Money, Pill, Stars } from "@components/ui/kit";
import { siteBaseUrl, siteName } from "@lib/api";
import { fa } from "@lib/fa";
import { getI18n } from "@lib/i18n/server";
import { serverGetRecord } from "@lib/serverApi";
import type { PublicCourseDetail } from "@models/index";
import type { PublicCourseClassFull } from "@models/redesign";

import CourseSyllabus from "./CourseSyllabus";
import EnrollCard from "./EnrollCard";

export const revalidate = 300;

type CourseFull = Omit<PublicCourseDetail, "openClasses"> & {
  openClasses: PublicCourseClassFull[];
  rating?: { average: number; count: number } | null;
  reviews?: Array<{ id: number; authorName: string; rating: number; comment: string; createdAt: string }> | null;
};

async function load(id: string) {
  const courseId = parsePublicClassId(id);
  if (courseId === null) return null;
  if (finalLegacyMode()) {
    const target = await finalLegacyRedirectFor(courseId);
    if (target !== null) permanentRedirect(`/programs/${target}`);
    return null; // unknown/unreviewed legacy ID, never guess a destination
  }
  return serverGetRecord<CourseFull>(`PublicCourses/${id}`,0);
}

export async function generateMetadata({ params }: { params: Promise<{ id: string }> }): Promise<Metadata> {
  const { id } = await params;
  const c = await load(id);
  const { t } = await getI18n();
  if (!c) return { title: t("coursePage.notFound"), robots:{index:false,follow:true} };
  // The description stays Persian: it is for search engines, which always get the Persian page.
  const description =
    c.shortDescription ||
    `دورهٔ ${c.name} (سطح ${c.levelCode})، آنلاین و زنده در گروه‌های حداکثر ${fa(c.capacity)} نفره${c.sessionCount ? ` · ${fa(c.sessionCount)} جلسه` : ""}.`;
  return {
    title: t("coursePage.metaTitle", { name: c.name, level: c.levelCode }),
    description,
    alternates: { canonical: `/courses/${c.id}` },
    openGraph: { title: c.name, description, images: c.imageUrl ? [c.imageUrl] : undefined },
  };
}

function syllabusUnits(text?: string | null): Array<{ title: string; detail?: string }> {
  return (text ?? "")
    .split(/\r?\n/)
    .map((l) => l.replace(/^[-*•\d.\s]+/, "").trim())
    .filter(Boolean)
    .map((l) => {
      const [title, ...rest] = l.split(/[:：—–]/);
      return { title: title.trim(), detail: rest.join(":").trim() || undefined };
    });
}

export default async function CourseDetailPage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  const c = await load(id);
  if (!c) notFound();
  const target=await legacyRedirectFor(c.id);
  if(target!==null)redirect(`/programs/${target}`);

  const units = syllabusUnits(c.syllabusSummary);
  const open = c.openClasses.filter((k) => k.seatsLeft > 0);
  const inPerson = (k: PublicCourseClassFull | null) => k?.deliveryMode === "InPerson";
  const rating = c.rating;
  const learnerCanKey = canDo(c.levelCode);
  const { t, num } = await getI18n();
  const learnerCan = learnerCanKey ? t(learnerCanKey) : null;

  return (
    <PublicShell
      active="courses"
      mobileCta={
        <>
          <span className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 0 }}>
            <span className="xs mut">{t("coursePage.feeTotal")}</span>
            <span className="price">{c.feeAmount != null ? <Money amount={c.feeAmount} currency={c.feeCurrency} /> : t("coursePage.contactUs")}</span>
          </span>
          <Link className="btn pri" href={`/placement-request?courseId=${c.id}${open[0] ? `&classId=${open[0].id}` : ""}&level=${encodeURIComponent(c.levelCode)}`}>
            {t("coursePage.requestEnroll")}
          </Link>
        </>
      }
    >
      <JsonLd
        data={{
          "@context": "https://schema.org",
          "@type": "Course",
          name: c.name,
          description: c.shortDescription || c.description || `دورهٔ ${c.name}`,
          url: `${siteBaseUrl}/courses/${c.id}`,
          inLanguage: "fa-IR",
          educationalLevel: c.levelCode,
          provider: { "@type": "EducationalOrganization", name: siteName, sameAs: siteBaseUrl },
          ...(c.feeAmount != null
            ? { offers: { "@type": "Offer", category: "Paid", price: c.feeAmount, priceCurrency: c.feeCurrency || "IRR" } }
            : {}),
          ...(rating && rating.count > 0
            ? { aggregateRating: { "@type": "AggregateRating", ratingValue: rating.average, reviewCount: rating.count, bestRating: 5 } }
            : {}),
          hasCourseInstance: (c.openClasses.length ? c.openClasses : [null]).map((k) => ({
            "@type": "CourseInstance",
            courseMode: inPerson(k) ? "Onsite" : "Online",
            ...(inPerson(k) ? { location: { "@type": "Place", name: siteName, ...(instituteAddress ? { address: instituteAddress } : {}) } } : {}),
            ...(k ? { name: k.title, instructor: k.teacherName ? { "@type": "Person", name: k.teacherName } : undefined } : {}),
            courseWorkload: c.sessionCount ? `${c.sessionCount} sessions × ${c.durationMinutes} minutes` : undefined,
          })),
        }}
      />
      <section className="border-b border-(--line) bg-(--card) pt-7 pb-[22px] sm:pt-12 sm:pb-8">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-4">
          <Crumbs items={[[t("crumbs.home"), "/"], [t("coursesPage.crumb"), "/courses"], [c.name]]} />
          <div className="flex flex-col gap-4">
            <div className="flex items-center gap-2 flex-wrap">
              <Lvl level={c.levelCode} large />
              {c.openClasses.length === 0 || !c.openClasses.every(inPerson) ? <Pill tone="teal">{t("coursePage.liveOnline")}</Pill> : null}
              {c.openClasses.some(inPerson) ? <Pill tone="teal">{t("modes.InPerson")}</Pill> : null}
              {c.openClasses.length > 0 ? (
                <Pill tone="ok" dot>
                  {t("coursePage.openClasses", { count: c.openClasses.length })}
                </Pill>
              ) : (
                <Pill tone="out">{t("coursePage.noOpen")}</Pill>
              )}
            </div>
            <h1 className="h-xl" style={{ fontSize: "clamp(28px,3.4vw,42px)" }}>
              {c.name}
            </h1>
            <p className="mut" style={{ fontSize: 16 }}>
              {c.programName} · {c.language}
            </p>
            {c.shortDescription ? <p className="lead">{c.shortDescription}</p> : null}
            <div className="flex items-center flex-wrap gap-6 sm">
              {c.sessionCount ? (
                <span className="flex items-center gap-1">
                  <Icon name="cal" size="s" />
                  {t("coursePage.sessions", { count: c.sessionCount })}
                </span>
              ) : null}
              <span className="flex items-center gap-1">
                <Icon name="clock" size="s" />
                {t("coursePage.minutes", { count: c.durationMinutes })}
              </span>
              <span className="flex items-center gap-1">
                <Icon name="users" size="s" />
                {t("coursePage.maxCapacity", { count: c.capacity })}
              </span>
              {c.teachingModes.length ? (
                <span className="flex items-center gap-1">
                  <Icon name="video" size="s" />
                  {c.teachingModes.map((m) => (MODE_KEY[m] ? t(MODE_KEY[m]) : m)).join(" · ")}
                </span>
              ) : null}
              {rating && rating.count > 0 ? (
                <span className="flex items-center gap-1">
                  <Stars value={rating.average} />
                  <b className="tabular-nums">{num(rating.average)}</b>
                  <span className="mut">({num(rating.count)})</span>
                </span>
              ) : null}
            </div>
          </div>
        </div>
      </section>

      <section className="py-8 sm:py-12">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 grid grid-cols-1 items-start gap-5 sm:gap-6 desktop:gap-8 desktop:grid-cols-[minmax(0,1fr)_var(--aside,360px)] sm:grid-cols-[minmax(0,1fr)_var(--aside-t,300px)]" style={{ ["--aside" as string]: "380px", ["--aside-t" as string]: "320px" }}>
          <div className="flex flex-col gap-10">
            {c.description || c.audience ? (
              <div className="flex flex-col gap-4">
                <h2 className="h2">{t("coursePage.about")}</h2>
                <div className="prose">
                  {(c.description ?? "").split(/\n{2,}/).filter(Boolean).map((p, i) => (
                    <p key={i}>{p}</p>
                  ))}
                  {c.audience ? (
                    <p>
                      <b>{t("coursePage.audience")}</b>
                      {c.audience}
                    </p>
                  ) : null}
                </div>
              </div>
            ) : null}

            {c.highlights.length > 0 || learnerCan ? (
              <div className="flex flex-col gap-4">
                <h2 className="h2">{t("coursePage.canDoH")}</h2>
                <div className="grid grid-cols-1 gap-3 desktop:grid-cols-2">
                  {(c.highlights.length ? c.highlights : [learnerCan!]).map((h) => (
                    <div key={h} className="flex items-start gap-2">
                      <span className="ico" style={{ width: 28, height: 28, borderRadius: 8 }}>
                        <Icon name="check" size="s" />
                      </span>
                      <span>{h}</span>
                    </div>
                  ))}
                </div>
              </div>
            ) : null}

            {units.length > 0 ? <CourseSyllabus units={units} sessionCount={c.sessionCount ?? null} /> : null}

            {c.teachers.length > 0 ? (
              <div className="flex flex-col gap-4">
                <h2 className="h2">{t("coursePage.teachers")}</h2>
                <div className="grid grid-cols-1 gap-3 sm:gap-5 desktop:grid-cols-2">
                  <ResponsiveList>{c.teachers.map((tc) => (
                    <Link key={tc.teacherProfileId} className="card s hov flex items-center gap-4" href={`/teachers/${tc.teacherProfileId}`}>
                      <Av name={tc.fullName} size="l" src={tc.photoUrl} />
                      <span className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 0 }}>
                        <b>{tc.fullName}</b>
                        {tc.headline ? <span className="sm mut">{tc.headline}</span> : null}
                      </span>
                      <Icon name="chevL" size="s" />
                    </Link>
                  ))}</ResponsiveList>
                </div>
              </div>
            ) : null}

            {c.reviews && c.reviews.length > 0 ? (
              <div className="flex flex-col gap-4">
                <h2 className="h2">{t("coursePage.reviews")}</h2>
                <div className="grid grid-cols-1 gap-3 sm:gap-5 desktop:grid-cols-2">
                  {c.reviews.slice(0, 4).map((r) => (
                    <ReviewCard key={r.id} r={r} />
                  ))}
                </div>
              </div>
            ) : null}
          </div>
          <aside data-sticky-aside className="sm:sticky sm:top-24">
            <EnrollCard course={{ id: c.id, levelCode: c.levelCode, feeAmount: c.feeAmount ?? null, feeCurrency: c.feeCurrency ?? null, sessionCount: c.sessionCount ?? null }} classes={c.openClasses} />
          </aside>
        </div>
      </section>
    </PublicShell>
  );
}
