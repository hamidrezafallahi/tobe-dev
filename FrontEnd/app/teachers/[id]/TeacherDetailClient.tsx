"use client";

import Link from "next/link";

import Badge from "@components/atoms/Badge";
import ProfilePhoto from "@components/atoms/ProfilePhoto";
import RatingStars from "@components/atoms/RatingStars";
import ReviewSection from "@components/organisms/ReviewSection";
import PublicLayout from "@components/templates/PublicLayout";
import { useI18n } from "@lib/i18n/useI18n";
import { formatNumber, teachingModeKey } from "@lib/publicSite";
import type { PublicTeacherDetail } from "@models/index";
import { useGetData } from "@services/apiService";

export default function TeacherDetailClient({ id }: { id: string }) {
  const { t, locale } = useI18n();
  const validId = /^\d+$/.test(id);
  const { data, isLoading, isError } = useGetData<PublicTeacherDetail>({
    url: `Teachers/${id}`,
    id: `public-teacher-${id}`,
    skip: !validId,
  });
  const teacher = data?.isSuccess ? data.data : undefined;

  if (isLoading) {
    return (
      <PublicLayout>
        <p role="status" className="mx-auto max-w-5xl px-4 py-10 text-sm text-[var(--color-ink-muted)]">
          {t("site.loading")}
        </p>
      </PublicLayout>
    );
  }

  if (!teacher || isError) {
    return (
      <PublicLayout>
        <div className="mx-auto max-w-5xl px-4 py-10">
          <p className="mb-4 text-sm text-[var(--color-ink-muted)]">{t("site.notFound")}</p>
          <Link href="/teachers" className="text-sm font-medium text-[var(--color-teal-dark)] underline">
            {t("site.back")}
          </Link>
        </div>
      </PublicLayout>
    );
  }

  return (
    <PublicLayout>
      <article className="mx-auto flex max-w-5xl flex-col gap-10 px-4 py-10">
        <nav className="text-sm">
          <Link href="/teachers" className="text-[var(--color-teal-dark)] hover:underline">
            {t("site.teachersTitle")}
          </Link>
          <span className="mx-2 text-[var(--color-ink-muted)]" aria-hidden>
            /
          </span>
          <span className="text-[var(--color-ink-muted)]">{teacher.fullName}</span>
        </nav>

        <header className="flex flex-col gap-5 rounded-2xl border border-[var(--color-border)] bg-white p-6 sm:flex-row sm:items-center">
          <ProfilePhoto
            src={teacher.photoUrl}
            name={teacher.fullName}
            size="xl"
            className="shrink-0"
          />
          <div className="min-w-0 flex-1">
            <h1 className="break-words font-[family-name:var(--font-display)] text-3xl font-bold text-[var(--color-navy)]">
              {teacher.fullName}
            </h1>
            {teacher.headline ? (
              <p className="mt-1 text-[var(--color-ink-muted)]">{teacher.headline}</p>
            ) : null}
            <div className="mt-3 flex flex-wrap items-center gap-3 text-sm text-[var(--color-ink-muted)]">
              {teacher.rating.count > 0 ? (
                <span className="flex items-center gap-2">
                  <RatingStars
                    value={teacher.rating.average}
                    label={t("site.ratingOf", { avg: formatNumber(teacher.rating.average, locale) })}
                  />
                  <span>
                    {formatNumber(teacher.rating.average, locale)} ·{" "}
                    {t("site.ratingCount", { count: formatNumber(teacher.rating.count, locale) })}
                  </span>
                </span>
              ) : null}
              {teacher.yearsOfExperience ? (
                <span>{t("site.years", { count: formatNumber(teacher.yearsOfExperience, locale) })}</span>
              ) : null}
            </div>
          </div>
        </header>

        <div className="grid gap-6 md:grid-cols-2">
          <section className="rounded-2xl border border-[var(--color-border)] bg-white p-5">
            <h2 className="mb-3 text-lg font-semibold text-[var(--color-navy)]">{t("site.languagesLevels")}</h2>
            {teacher.languages.length === 0 ? (
              <p className="text-sm text-[var(--color-ink-muted)]">—</p>
            ) : (
              <ul className="flex flex-col gap-3">
                {teacher.languages.map((lang) => (
                  <li key={lang.language}>
                    <p className="mb-1.5 font-medium text-[var(--color-ink)]">{lang.language}</p>
                    <div className="flex flex-wrap gap-1.5">
                      {lang.levels.length === 0 ? (
                        <span className="text-xs text-[var(--color-ink-muted)]">—</span>
                      ) : (
                        lang.levels.map((level) => <Badge key={level}>{level}</Badge>)
                      )}
                    </div>
                  </li>
                ))}
              </ul>
            )}
          </section>

          <section className="rounded-2xl border border-[var(--color-border)] bg-white p-5">
            <h2 className="mb-3 text-lg font-semibold text-[var(--color-navy)]">{t("site.teachingModes")}</h2>
            {teacher.teachingModes.length === 0 ? (
              <p className="text-sm text-[var(--color-ink-muted)]">—</p>
            ) : (
              <ul className="flex flex-wrap gap-2">
                {teacher.teachingModes.map((mode) => (
                  <li key={mode}>
                    <Badge tone="navy" className="px-3 py-1 text-sm">
                      {t(teachingModeKey(mode))}
                    </Badge>
                  </li>
                ))}
              </ul>
            )}
          </section>
        </div>

        {teacher.bio ? (
          <section>
            <h2 className="mb-2 text-xl font-semibold text-[var(--color-navy)]">{t("site.bio")}</h2>
            <p className="whitespace-pre-line text-[var(--color-ink)]">{teacher.bio}</p>
          </section>
        ) : null}

        {teacher.teachingStyle ? (
          <section>
            <h2 className="mb-2 text-xl font-semibold text-[var(--color-navy)]">{t("site.teachingStyle")}</h2>
            <p className="whitespace-pre-line text-[var(--color-ink)]">{teacher.teachingStyle}</p>
          </section>
        ) : null}

        {teacher.courses.length > 0 ? (
          <section>
            <h2 className="mb-3 text-xl font-semibold text-[var(--color-navy)]">{t("site.teacherCourses")}</h2>
            <ul className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
              {teacher.courses.map((course) => {
                const body = (
                  <>
                    <span className="min-w-0 break-words font-medium text-[var(--color-ink)]">{course.name}</span>
                    <Badge>{course.level}</Badge>
                  </>
                );
                const cls =
                  "flex items-center justify-between gap-2 rounded-xl border border-[var(--color-border)] bg-white p-3 text-sm";
                return (
                  <li key={`${course.courseId ?? "c"}-${course.name}`} className="min-w-0">
                    {course.isPublicCourse && course.courseId ? (
                      <Link href={`/courses/${course.courseId}`} className={`${cls} transition hover:border-[var(--color-teal)]`}>
                        {body}
                      </Link>
                    ) : (
                      <div className={cls}>{body}</div>
                    )}
                  </li>
                );
              })}
            </ul>
          </section>
        ) : null}

        <ReviewSection
          title={t("site.reviewsTitle")}
          summary={teacher.rating}
          reviews={teacher.reviews}
          teacherProfileId={teacher.id}
        />
      </article>
    </PublicLayout>
  );
}
