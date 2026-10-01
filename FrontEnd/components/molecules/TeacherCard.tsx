"use client";

import Link from "next/link";

import Badge from "@components/atoms/Badge";
import ProfilePhoto from "@components/atoms/ProfilePhoto";
import RatingStars from "@components/atoms/RatingStars";
import { useI18n } from "@lib/i18n/useI18n";
import { formatNumber, teachingModeKey } from "@lib/publicSite";
import type { PublicTeacherCard } from "@models/index";

export default function TeacherCard({ teacher }: { teacher: PublicTeacherCard }) {
  const { t, locale } = useI18n();
  const ratingLabel = t("site.ratingOf", { avg: formatNumber(teacher.rating.average, locale) });

  return (
    <Link
      href={`/teachers/${teacher.id}`}
      className="group flex h-full min-w-0 flex-col gap-4 rounded-2xl border border-[var(--color-border)] bg-white p-5 shadow-sm transition hover:-translate-y-0.5 hover:border-[var(--color-teal)] hover:shadow-md"
    >
      <div className="flex min-w-0 items-center gap-3">
        <ProfilePhoto src={teacher.photoUrl} name={teacher.fullName} className="shrink-0" />
        <div className="min-w-0">
          <h2 className="break-words font-semibold text-[var(--color-ink)] group-hover:text-[var(--color-teal-dark)]">
            {teacher.fullName}
          </h2>
          {teacher.headline ? (
            <p className="line-clamp-2 text-xs text-[var(--color-ink-muted)]">{teacher.headline}</p>
          ) : null}
        </div>
      </div>

      <div className="flex flex-wrap items-center gap-2 text-xs text-[var(--color-ink-muted)]">
        {teacher.rating.count > 0 ? (
          <>
            <RatingStars value={teacher.rating.average} label={ratingLabel} size="sm" />
            <span>
              {formatNumber(teacher.rating.average, locale)} ·{" "}
              {t("site.ratingCount", { count: formatNumber(teacher.rating.count, locale) })}
            </span>
          </>
        ) : (
          <span>{t("site.noReviews")}</span>
        )}
        {teacher.yearsOfExperience ? (
          <span>· {t("site.years", { count: formatNumber(teacher.yearsOfExperience, locale) })}</span>
        ) : null}
      </div>

      {teacher.languages.length > 0 ? (
        <ul className="flex flex-col gap-1.5 text-sm">
          {teacher.languages.map((lang) => (
            <li key={lang.language} className="flex flex-wrap items-center gap-1.5">
              <span className="font-medium text-[var(--color-navy)]">{lang.language}</span>
              {lang.levels.map((level) => (
                <Badge key={level} tone="teal">
                  {level}
                </Badge>
              ))}
            </li>
          ))}
        </ul>
      ) : null}

      {teacher.teachingModes.length > 0 ? (
        <div className="mt-auto flex flex-wrap gap-1.5">
          {teacher.teachingModes.map((mode) => (
            <Badge key={mode} tone="muted">
              {t(teachingModeKey(mode))}
            </Badge>
          ))}
        </div>
      ) : null}
    </Link>
  );
}
