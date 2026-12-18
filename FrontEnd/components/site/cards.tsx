"use client";

import Link from "next/link";

import { MODE_KEY } from "@components/site/levels";
import { Av, Avs, Icon, Lvl, Money, Ph, Pill, Stars } from "@components/ui/kit";
import { shortName } from "@lib/fa";
import { useI18n } from "@lib/i18n/useI18n";
import type { PublicCourseCard, PublicReview, PublicTeacherCard } from "@models/index";

/* Public cards: client components so their labels and numbers follow the visitor's language. */

export function CourseCard({ c }: { c: PublicCourseCard & { teacherNames?: string[] | null } }) {
  const { t } = useI18n();
  const teachers = c.teacherNames ?? [];
  return (
    <Link className="ccard" href={`/courses/${c.id}`}>
      <div className="flex items-center gap-3 justify-between">
        <span className="flex gap-1">{c.levels.map(level => <Lvl key={level} level={level} />)}</span>
        {c.openClassCount > 0 ? (
          <Pill tone="ok" dot>
            {t("cards.openClasses", { count: c.openClassCount })}
          </Pill>
        ) : (
          <Pill tone="out">{t("cards.full")}</Pill>
        )}
      </div>
      <div className="flex flex-col gap-3" style={{ gap: 2 }}>
        <h3 className="h3">{c.name}</h3>
        <div className="sm mut">{c.code}</div>
      </div>
      <div className="meta">
        {c.sessionCount ? (
          <span>
            <Icon name="cal" />
            {t("cards.sessions", { count: c.sessionCount })}
          </span>
        ) : null}
        <span>
          <Icon name="clock" />
          {t("cards.minutes", { count: c.durationMinutes })}
        </span>
        <span>
          <Icon name="users" />
          {t("cards.upTo", { count: c.capacity })}
        </span>
      </div>
      <div className="m-0 h-px border-0 bg-(--line-2)" />
      <div className="flex items-center gap-3 justify-between">
        <span className="flex items-center gap-2" style={{ minWidth: 0 }}>
          {teachers.length ? (
            <>
              <Avs names={teachers} />
              <span className="xs mut" style={{ whiteSpace: "nowrap", overflow: "hidden", textOverflow: "ellipsis" }}>
                {teachers[0]}
                {teachers.length > 1 ? t("cards.andMore") : ""}
              </span>
            </>
          ) : (
            <span className="xs mut">{c.teachingModes.map((m) => (MODE_KEY[m] ? t(MODE_KEY[m]) : m)).join(" · ")}</span>
          )}
        </span>
        <span className="price">{c.feeAmount != null ? <Money amount={c.feeAmount} currency={c.feeCurrency} /> : <span className="xs mut">{t("cards.feeContact")}</span>}</span>
      </div>
    </Link>
  );
}

export function TeacherCard({ t: teacher }: { t: PublicTeacherCard }) {
  const { t, num } = useI18n();
  const levels = teacher.languages.flatMap((l) => l.levels);
  const range = levels.length ? `${levels[0]} – ${levels[levels.length - 1]}` : null;
  return (
    <Link className="tcard" href={`/teachers/${teacher.id}`}>
      <Ph label={t("cards.teacherPhoto")} icon="user" src={teacher.photoUrl} alt={teacher.fullName} />
      <div className="tb">
        <div className="flex items-center gap-3 justify-between">
          <h3 className="h3">{teacher.fullName}</h3>
          {teacher.rating.count > 0 ? (
            <span className="flex items-center gap-1 sm m6">
              <Icon name="star" size="s" className="fill" style={{ color: "#E2A429" }} />
              <span className="tabular-nums">{num(teacher.rating.average)}</span>
              <span className="xs mut">({num(teacher.rating.count)})</span>
            </span>
          ) : null}
        </div>
        {teacher.headline ? <p className="sm mut">{teacher.headline}</p> : null}
        <div className="flex items-center flex-wrap gap-2">
          {teacher.languages.map((l) => (
            <Pill key={l.language} tone="navy">
              {l.language}
            </Pill>
          ))}
          {range ? (
            <Pill tone="out" className="ltr">
              {range}
            </Pill>
          ) : null}
          {teacher.yearsOfExperience ? <Pill tone="out">{t("cards.years", { count: teacher.yearsOfExperience })}</Pill> : null}
        </div>
        {teacher.teachingModes.length ? <div className="xs mut">{teacher.teachingModes.map((m) => (MODE_KEY[m] ? t(MODE_KEY[m]) : m)).join(" · ")}</div> : null}
      </div>
    </Link>
  );
}

export function ReviewCard({ r, meta }: { r: PublicReview; meta?: string }) {
  const { fmtDate, ago } = useI18n();
  return (
    <figure className="review">
      <div className="flex items-center gap-3 justify-between">
        <Stars value={r.rating} />
        <span className="xs faint">{meta ?? fmtDate(r.createdAt, false)}</span>
      </div>
      <blockquote>«{r.comment}»</blockquote>
      <figcaption className="flex items-center gap-2">
        <Av name={r.authorName} size="s" />
        <span className="sm m6">{shortName(r.authorName) || r.authorName}</span>
        <span className="xs faint">· {ago(r.createdAt)}</span>
      </figcaption>
    </figure>
  );
}
