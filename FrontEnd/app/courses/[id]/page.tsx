import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";
import PublicShell from "@components/shell/PublicShell";
import { JsonLd, ReviewCard } from "@components/site/blocks";
import { Crumbs, Lvl, Money } from "@components/ui/kit";
import { siteBaseUrl } from "@lib/api";
import { getI18n } from "@lib/i18n/server";
import { breadcrumbLd, offerLd, organizationLd, orgId } from "@lib/jsonld";
import { serverGetRecord } from "@lib/serverApi";
import type { PublicCourseDetail } from "@models/index";

export const revalidate = 300;

async function load(id: string) {
  if (!/^[1-9]\d*$/.test(id)) return null;
  return serverGetRecord<PublicCourseDetail>(`PublicCourses/${id}`, 0);
}

export async function generateMetadata({ params }: { params: Promise<{ id: string }> }): Promise<Metadata> {
  const { id } = await params;
  const course = await load(id);
  return { title: course?.name, description: course?.description ?? undefined, alternates: { canonical: `/courses/${id}` } };
}

export default async function CoursePage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  const course = await load(id);
  if (!course) notFound();
  const { t } = await getI18n();
  const url = `${siteBaseUrl}/courses/${course.id}`;
  const instances = course.openClasses.map((c) => ({
    "@type": "CourseInstance",
    "@id": `${url}#class-${c.id}`,
    name: c.title,
    courseMode: c.deliveryMode?.toLowerCase() === "online" ? "Online" : c.deliveryMode,
    startDate: c.termStartDate,
    endDate: c.termEndDate,
    ...(c.durationMinutes ? { courseWorkload: `PT${c.durationMinutes}M` } : {}),
    ...(c.teacherName ? { instructor: { "@type": "Person", name: c.teacherName } } : {}),
    ...(offerLd(c.feeAmount, c.feeCurrency, url, c.seatsLeft > 0 ? "https://schema.org/InStock" : "https://schema.org/SoldOut")
      ? { offers: offerLd(c.feeAmount, c.feeCurrency, url, c.seatsLeft > 0 ? "https://schema.org/InStock" : "https://schema.org/SoldOut") }
      : {}),
  }));

  return (
    <PublicShell active="courses">
      <JsonLd
        data={{
          "@context": "https://schema.org",
          "@graph": [
            organizationLd(),
            {
              "@type": "Course",
              "@id": `${url}#course`,
              name: course.name,
              description: course.description ?? undefined,
              url,
              courseCode: course.code,
              provider: { "@id": orgId },
              ...(course.feeAmount != null ? { offers: offerLd(course.feeAmount, course.feeCurrency, url) } : {}),
              ...(instances.length ? { hasCourseInstance: instances } : {}),
            },
            breadcrumbLd([
              { name: t("crumbs.home"), path: "/" },
              { name: t("coursesPage.title"), path: "/courses" },
              { name: course.name, path: `/courses/${course.id}` },
            ]),
          ],
        }}
      />
      <section className="mx-auto w-full max-w-[1240px] px-4 py-8 flex flex-col gap-6">
        <Crumbs items={[[t("crumbs.home"), "/"], [t("coursesPage.title"), "/courses"], [course.name]]} />
        <h1 className="h1">{course.name}</h1>
        <p className="lead">{course.description}</p>
        <div className="flex flex-wrap gap-3">
          {course.teachers.map((teacher) => (
            <Link className="card" key={teacher.teacherProfileId} href={`/teachers/${teacher.teacherProfileId}`}>
              <b>{teacher.fullName}</b>
              {teacher.headline ? <p>{teacher.headline}</p> : null}
            </Link>
          ))}
        </div>
        {!course.openClasses.length ? <p className="card">{t("programPublic.noClasses")}</p> : null}
        <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
          {course.openClasses.map((c) => (
            <article key={c.id} id={`class-${c.id}`} className="card flex flex-col gap-3">
              <h2 className="h3">{c.title}</h2>
              <Lvl level={c.level} />
              <p>
                {c.termName} · {c.teacherName}
              </p>
              <p>
                {t("cards.sessions", { count: c.sessionCount ?? 0 })} · {t("cards.minutes", { count: c.durationMinutes ?? 0 })}
              </p>
              {c.syllabusSummary ? <p className="whitespace-pre-wrap">{c.syllabusSummary}</p> : null}
              <p>{t("enrollCard.seatsLeft", { count: c.seatsLeft })}</p>
              {c.feeAmount != null ? <Money amount={c.feeAmount} currency={c.feeCurrency} /> : null}
              {c.seatsLeft > 0 ? (
                <Link className="btn pri" href={`/placement-request?courseId=${course.id}&classId=${c.id}&level=${encodeURIComponent(c.level)}`}>
                  {t("coursesPage.placement")}
                </Link>
              ) : (
                <p>{t("enrollCard.full")}</p>
              )}
            </article>
          ))}
        </div>
        <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">{course.reviews?.map((review) => <ReviewCard key={review.id} r={review} />)}</div>
      </section>
    </PublicShell>
  );
}
