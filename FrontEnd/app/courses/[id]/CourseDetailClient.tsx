"use client";

import Link from "next/link";

import Badge from "@components/atoms/Badge";
import ProfilePhoto from "@components/atoms/ProfilePhoto";
import PublicLayout from "@components/templates/PublicLayout";
import { useI18n } from "@lib/i18n/useI18n";
import { formatFee, formatNumber, teachingModeKey } from "@lib/publicSite";
import type { PublicCourseDetail } from "@models/index";
import { useGetData } from "@services/apiService";

export default function CourseDetailClient({ id }: { id: string }) {
  const { t, locale } = useI18n();
  const validId = /^\d+$/.test(id);
  const { data, isLoading, isError } = useGetData<PublicCourseDetail>({
    url: `PublicCourses/${id}`,
    id: `public-course-${id}`,
    skip: !validId,
  });
  const course = data?.isSuccess ? data.data : undefined;

  if (isLoading) {
    return (
      <PublicLayout>
        <p role="status" className="mx-auto max-w-5xl px-4 py-10 text-sm text-[var(--color-ink-muted)]">
          {t("site.loading")}
        </p>
      </PublicLayout>
    );
  }

  if (!course || isError) {
    return (
      <PublicLayout>
        <div className="mx-auto max-w-5xl px-4 py-10">
          <p className="mb-4 text-sm text-[var(--color-ink-muted)]">{t("site.notFound")}</p>
          <Link href="/courses" className="text-sm font-medium text-[var(--color-teal-dark)] underline">
            {t("site.back")}
          </Link>
        </div>
      </PublicLayout>
    );
  }

  const fee = formatFee(course.feeAmount, course.feeCurrency, locale);
  const facts: Array<[string, string]> = [
    [t("site.language"), course.language],
    [t("site.level"), course.levelCode],
    ...(course.sessionCount
      ? ([[t("site.factSessions"), formatNumber(course.sessionCount, locale)]] as Array<[string, string]>)
      : []),
    [t("site.factDuration"), t("site.minutes", { count: formatNumber(course.durationMinutes, locale) })],
    [t("site.factCapacity"), formatNumber(course.capacity, locale)],
    [t("site.fee"), fee ?? t("site.feeContact")],
  ];

  return (
    <PublicLayout>
      <article className="mx-auto max-w-5xl px-4 py-10">
        <nav className="mb-4 text-sm">
          <Link href="/courses" className="text-[var(--color-teal-dark)] hover:underline">
            {t("site.coursesTitle")}
          </Link>
          <span className="mx-2 text-[var(--color-ink-muted)]" aria-hidden>
            /
          </span>
          <span className="text-[var(--color-ink-muted)]">{course.name}</span>
        </nav>

        <header className="mb-8 grid gap-6 md:grid-cols-[minmax(0,1fr)_minmax(0,22rem)] md:items-start">
          <div className="min-w-0">
            <div className="mb-3 flex flex-wrap gap-2">
              <Badge tone="navy">{course.language}</Badge>
              <Badge>{course.levelCode}</Badge>
              {course.teachingModes.map((mode) => (
                <Badge key={mode} tone="muted">
                  {t(teachingModeKey(mode))}
                </Badge>
              ))}
            </div>
            <h1 className="mb-2 break-words font-[family-name:var(--font-display)] text-3xl font-bold text-[var(--color-navy)]">
              {course.name}
            </h1>
            <p className="mb-3 text-sm text-[var(--color-ink-muted)]">{course.programName}</p>
            {course.shortDescription ? (
              <p className="text-base text-[var(--color-ink)]">{course.shortDescription}</p>
            ) : null}
          </div>
          {course.imageUrl ? (
            // eslint-disable-next-line @next/next/no-img-element -- admin-entered external URLs
            <img
              src={course.imageUrl}
              alt={course.name}
              className="aspect-[16/10] w-full rounded-2xl object-cover"
            />
          ) : null}
        </header>

        <div className="grid gap-8 lg:grid-cols-[minmax(0,1fr)_18rem]">
          <div className="flex min-w-0 flex-col gap-8">
            {course.description || course.programDescription ? (
              <section>
                <h2 className="mb-2 text-xl font-semibold text-[var(--color-navy)]">{t("site.courseAbout")}</h2>
                <p className="whitespace-pre-line text-[var(--color-ink)]">
                  {course.description || course.programDescription}
                </p>
              </section>
            ) : null}

            {course.highlights.length > 0 ? (
              <section>
                <h2 className="mb-2 text-xl font-semibold text-[var(--color-navy)]">{t("site.highlights")}</h2>
                <ul className="grid gap-2 sm:grid-cols-2">
                  {course.highlights.map((h) => (
                    <li key={h} className="flex items-start gap-2 rounded-lg bg-white p-3 text-sm">
                      <span aria-hidden className="text-[var(--color-teal)]">✓</span>
                      <span className="min-w-0 break-words">{h}</span>
                    </li>
                  ))}
                </ul>
              </section>
            ) : null}

            {course.audience ? (
              <section>
                <h2 className="mb-2 text-xl font-semibold text-[var(--color-navy)]">{t("site.audience")}</h2>
                <p className="whitespace-pre-line text-[var(--color-ink)]">{course.audience}</p>
              </section>
            ) : null}

            {course.syllabusSummary ? (
              <section>
                <h2 className="mb-2 text-xl font-semibold text-[var(--color-navy)]">{t("site.syllabus")}</h2>
                <p className="whitespace-pre-line text-[var(--color-ink)]">{course.syllabusSummary}</p>
              </section>
            ) : null}

            <section>
              <h2 className="mb-3 text-xl font-semibold text-[var(--color-navy)]">{t("site.courseClasses")}</h2>
              {course.openClasses.length === 0 ? (
                <p className="text-sm text-[var(--color-ink-muted)]">{t("site.noOpenClass")}</p>
              ) : (
                <ul className="grid gap-3 sm:grid-cols-2">
                  {course.openClasses.map((cls) => (
                    <li key={cls.id} className="min-w-0 rounded-xl border border-[var(--color-border)] bg-white p-4 text-sm">
                      <p className="mb-1 break-words font-medium text-[var(--color-ink)]">{cls.title}</p>
                      <p className="text-[var(--color-ink-muted)]">
                        {t("site.term")}: {cls.termName}
                      </p>
                      {cls.teacherName ? (
                        <p className="text-[var(--color-ink-muted)]">
                          {t("site.teacher")}: {cls.teacherName}
                        </p>
                      ) : null}
                      <p className="mt-2">
                        {cls.seatsLeft > 0 ? (
                          <Badge>{t("site.seatsLeft", { count: formatNumber(cls.seatsLeft, locale) })}</Badge>
                        ) : (
                          <Badge tone="danger">{t("site.full")}</Badge>
                        )}
                      </p>
                    </li>
                  ))}
                </ul>
              )}
            </section>

            {course.teachers.length > 0 ? (
              <section>
                <h2 className="mb-3 text-xl font-semibold text-[var(--color-navy)]">{t("site.courseTeachers")}</h2>
                <ul className="grid gap-3 sm:grid-cols-2">
                  {course.teachers.map((teacher) => (
                    <li key={teacher.teacherProfileId} className="min-w-0">
                      <Link
                        href={`/teachers/${teacher.teacherProfileId}`}
                        className="flex items-center gap-3 rounded-xl border border-[var(--color-border)] bg-white p-3 transition hover:border-[var(--color-teal)]"
                      >
                        <ProfilePhoto src={teacher.photoUrl} name={teacher.fullName} className="shrink-0" />
                        <span className="min-w-0">
                          <span className="block break-words font-medium text-[var(--color-ink)]">{teacher.fullName}</span>
                          {teacher.headline ? (
                            <span className="block truncate text-xs text-[var(--color-ink-muted)]">{teacher.headline}</span>
                          ) : null}
                        </span>
                      </Link>
                    </li>
                  ))}
                </ul>
              </section>
            ) : null}
          </div>

          <aside className="flex flex-col gap-4 lg:sticky lg:top-20 lg:self-start">
            <section className="rounded-2xl border border-[var(--color-border)] bg-white p-5">
              <h2 className="mb-3 font-semibold text-[var(--color-navy)]">{t("site.courseFacts")}</h2>
              <dl className="flex flex-col gap-2 text-sm">
                {facts.map(([label, value]) => (
                  <div key={label} className="flex items-center justify-between gap-3">
                    <dt className="text-[var(--color-ink-muted)]">{label}</dt>
                    <dd className="text-end font-medium text-[var(--color-ink)]">{value}</dd>
                  </div>
                ))}
              </dl>
            </section>
            <section className="rounded-2xl bg-[var(--color-navy)] p-5 text-white">
              <p className="mb-3 text-sm text-white/85">{t("site.ctaPlacementSub")}</p>
              <Link
                href="/placement-request"
                className="inline-flex w-full items-center justify-center rounded-lg bg-white px-4 py-2 text-sm font-medium text-[var(--color-navy)] transition hover:bg-[var(--color-teal-soft)]"
              >
                {t("site.ctaPlacement")}
              </Link>
            </section>
          </aside>
        </div>
      </article>
    </PublicLayout>
  );
}
