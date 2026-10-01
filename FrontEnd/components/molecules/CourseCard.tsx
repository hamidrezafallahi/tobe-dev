"use client";

import Link from "next/link";

import Badge from "@components/atoms/Badge";
import { useI18n } from "@lib/i18n/useI18n";
import { formatFee, formatNumber, teachingModeKey } from "@lib/publicSite";
import type { PublicCourseCard } from "@models/index";

export default function CourseCard({ course }: { course: PublicCourseCard }) {
  const { t, locale } = useI18n();
  const fee = formatFee(course.feeAmount, course.feeCurrency, locale);

  return (
    <Link
      href={`/courses/${course.id}`}
      className="group flex h-full min-w-0 flex-col overflow-hidden rounded-2xl border border-[var(--color-border)] bg-white shadow-sm transition hover:-translate-y-0.5 hover:border-[var(--color-teal)] hover:shadow-md"
    >
      {course.imageUrl ? (
        // eslint-disable-next-line @next/next/no-img-element -- admin-entered external URLs
        <img
          src={course.imageUrl}
          alt=""
          loading="lazy"
          className="aspect-[16/9] w-full object-cover"
        />
      ) : (
        <div
          aria-hidden
          className="flex aspect-[16/9] w-full items-center justify-center bg-gradient-to-br from-[var(--color-navy)] to-[var(--color-teal)] text-3xl font-bold text-white/90"
        >
          {course.levelCode}
        </div>
      )}
      <div className="flex min-w-0 flex-1 flex-col gap-3 p-4">
        <div className="flex flex-wrap items-center gap-2">
          <Badge tone="navy">{course.language}</Badge>
          <Badge>{course.levelCode}</Badge>
        </div>
        <div className="min-w-0">
          <h2 className="break-words font-semibold text-[var(--color-ink)] group-hover:text-[var(--color-teal-dark)]">
            {course.name}
          </h2>
          <p className="text-xs text-[var(--color-ink-muted)]">{course.programName}</p>
        </div>
        {course.shortDescription ? (
          <p className="line-clamp-3 text-sm text-[var(--color-ink-muted)]">
            {course.shortDescription}
          </p>
        ) : null}
        {course.teachingModes.length > 0 ? (
          <div className="flex flex-wrap gap-1.5">
            {course.teachingModes.map((mode) => (
              <Badge key={mode} tone="muted">
                {t(teachingModeKey(mode))}
              </Badge>
            ))}
          </div>
        ) : null}
        <ul className="mt-auto flex flex-wrap gap-x-3 gap-y-1 text-xs text-[var(--color-ink-muted)]">
          {course.sessionCount ? (
            <li>{t("site.sessions", { count: formatNumber(course.sessionCount, locale) })}</li>
          ) : null}
          <li>{t("site.minutes", { count: formatNumber(course.durationMinutes, locale) })}</li>
          <li>{t("site.capacity", { count: formatNumber(course.capacity, locale) })}</li>
        </ul>
        <div className="flex items-center justify-between gap-2 border-t border-[var(--color-border)] pt-3 text-sm">
          <span className="font-medium text-[var(--color-navy)]">
            {fee ?? t("site.feeContact")}
          </span>
          <span
            className={
              course.openClassCount > 0
                ? "text-xs text-[var(--color-teal-dark)]"
                : "text-xs text-[var(--color-ink-muted)]"
            }
          >
            {course.openClassCount > 0
              ? t("site.openClasses", { count: formatNumber(course.openClassCount, locale) })
              : t("site.noOpenClass")}
          </span>
        </div>
      </div>
    </Link>
  );
}
