import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";

import PublicShell from "@components/shell/PublicShell";
import { JsonLd, MODE_FA, ReviewCard, canDo } from "@components/site/blocks";
import { Av, Crumbs, Icon, Lvl, Money, Pill, Stars } from "@components/ui/kit";
import { siteBaseUrl, siteName } from "@lib/api";
import { fa } from "@lib/fa";
import { serverGet } from "@lib/serverApi";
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
  if (!/^\d+$/.test(id)) return null;
  return serverGet<CourseFull>(`PublicCourses/${id}`);
}

export async function generateMetadata({ params }: { params: Promise<{ id: string }> }): Promise<Metadata> {
  const { id } = await params;
  const c = await load(id);
  if (!c) return { title: "دوره پیدا نشد" };
  const description =
    c.shortDescription ||
    `دورهٔ ${c.name} (سطح ${c.levelCode})، آنلاین و زنده در گروه‌های حداکثر ${fa(c.capacity)} نفره${c.sessionCount ? ` · ${fa(c.sessionCount)} جلسه` : ""}.`;
  return {
    title: `${c.name} · سطح ${c.levelCode}`,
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

  const units = syllabusUnits(c.syllabusSummary);
  const open = c.openClasses.filter((k) => k.seatsLeft > 0);
  const rating = c.rating;
  const learnerCan = canDo(c.levelCode);

  return (
    <PublicShell
      active="courses"
      mobileCta={
        <>
          <span className="col grow" style={{ gap: 0 }}>
            <span className="xs mut">شهریهٔ کل دوره</span>
            <span className="price">{c.feeAmount != null ? <Money amount={c.feeAmount} currency={c.feeCurrency} /> : "تماس بگیرید"}</span>
          </span>
          <Link className="btn pri" href={`/placement-request?courseId=${c.id}${open[0] ? `&classId=${open[0].id}` : ""}&level=${encodeURIComponent(c.levelCode)}`}>
            درخواست ثبت‌نام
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
            courseMode: "Online",
            ...(k ? { name: k.title, instructor: k.teacherName ? { "@type": "Person", name: k.teacherName } : undefined } : {}),
            courseWorkload: c.sessionCount ? `${c.sessionCount} sessions × ${c.durationMinutes} minutes` : undefined,
          })),
        }}
      />
      <section className="phead">
        <div className="wrap col gap-m">
          <Crumbs items={[["خانه", "/"], ["دوره‌ها", "/courses"], [c.name]]} />
          <div className="col gap-m">
            <div className="row gap-s wrap-r">
              <Lvl level={c.levelCode} large />
              <Pill tone="teal">آنلاین زنده</Pill>
              {c.openClasses.length > 0 ? (
                <Pill tone="ok" dot>
                  {fa(c.openClasses.length)} کلاس در حال ثبت‌نام
                </Pill>
              ) : (
                <Pill tone="out">فعلاً کلاس بازی نیست</Pill>
              )}
            </div>
            <h1 className="h-xl" style={{ fontSize: "clamp(28px,3.4vw,42px)" }}>
              {c.name}
            </h1>
            <p className="mut" style={{ fontSize: 16 }}>
              {c.programName} · {c.language}
            </p>
            {c.shortDescription ? <p className="lead">{c.shortDescription}</p> : null}
            <div className="row wrap-r gap-l sm">
              {c.sessionCount ? (
                <span className="row gap-xs">
                  <Icon name="cal" size="s" />
                  {fa(c.sessionCount)} جلسه
                </span>
              ) : null}
              <span className="row gap-xs">
                <Icon name="clock" size="s" />
                {fa(c.durationMinutes)} دقیقه
              </span>
              <span className="row gap-xs">
                <Icon name="users" size="s" />
                حداکثر {fa(c.capacity)} نفر
              </span>
              {c.teachingModes.length ? (
                <span className="row gap-xs">
                  <Icon name="video" size="s" />
                  {c.teachingModes.map((m) => MODE_FA[m] ?? m).join(" · ")}
                </span>
              ) : null}
              {rating && rating.count > 0 ? (
                <span className="row gap-xs">
                  <Stars value={rating.average} />
                  <b className="num">{fa(rating.average)}</b>
                  <span className="mut">({fa(rating.count)})</span>
                </span>
              ) : null}
            </div>
          </div>
        </div>
      </section>

      <section className="sect s">
        <div className="wrap split" style={{ ["--aside" as string]: "380px", ["--aside-t" as string]: "320px" }}>
          <div className="col gap-xl">
            {c.description || c.audience ? (
              <div className="col gap-m">
                <h2 className="h2">دربارهٔ دوره</h2>
                <div className="prose">
                  {(c.description ?? "").split(/\n{2,}/).filter(Boolean).map((p, i) => (
                    <p key={i}>{p}</p>
                  ))}
                  {c.audience ? (
                    <p>
                      <b>مناسب برای: </b>
                      {c.audience}
                    </p>
                  ) : null}
                </div>
              </div>
            ) : null}

            {c.highlights.length > 0 || learnerCan ? (
              <div className="col gap-m">
                <h2 className="h2">در پایان دوره می‌توانید</h2>
                <div className="g" style={{ ["--c" as string]: 2, ["--ct" as string]: 1, ["--cm" as string]: 1, gap: 12 }}>
                  {(c.highlights.length ? c.highlights : [learnerCan!]).map((t) => (
                    <div key={t} className="row top gap-s">
                      <span className="ico" style={{ width: 28, height: 28, borderRadius: 8 }}>
                        <Icon name="check" size="s" />
                      </span>
                      <span>{t}</span>
                    </div>
                  ))}
                </div>
              </div>
            ) : null}

            {units.length > 0 ? <CourseSyllabus units={units} sessionCount={c.sessionCount ?? null} /> : null}

            {c.teachers.length > 0 ? (
              <div className="col gap-m">
                <h2 className="h2">اساتید این دوره</h2>
                <div className="g" style={{ ["--c" as string]: 2, ["--ct" as string]: 1, ["--cm" as string]: 1 }}>
                  {c.teachers.map((t) => (
                    <Link key={t.teacherProfileId} className="card s hov row gap-m" href={`/teachers/${t.teacherProfileId}`}>
                      <Av name={t.fullName} size="l" src={t.photoUrl} />
                      <span className="col grow" style={{ gap: 0 }}>
                        <b>{t.fullName}</b>
                        {t.headline ? <span className="sm mut">{t.headline}</span> : null}
                      </span>
                      <Icon name="chevL" size="s" />
                    </Link>
                  ))}
                </div>
              </div>
            ) : null}

            {c.reviews && c.reviews.length > 0 ? (
              <div className="col gap-m">
                <h2 className="h2">نظر زبان‌آموزان اساتید این دوره</h2>
                <div className="g" style={{ ["--c" as string]: 2, ["--ct" as string]: 1, ["--cm" as string]: 1 }}>
                  {c.reviews.slice(0, 4).map((r) => (
                    <ReviewCard key={r.id} r={r} />
                  ))}
                </div>
              </div>
            ) : null}
          </div>
          <aside className="sticky">
            <EnrollCard course={{ id: c.id, levelCode: c.levelCode, feeAmount: c.feeAmount ?? null, feeCurrency: c.feeCurrency ?? null, sessionCount: c.sessionCount ?? null }} classes={c.openClasses} />
          </aside>
        </div>
      </section>
    </PublicShell>
  );
}
