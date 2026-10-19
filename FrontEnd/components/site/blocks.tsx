import Link from "next/link";

import { Av, Avs, Icon, Lvl, Money, Ph, Pill, Stars } from "@components/ui/kit";
import { agoFa, dateFa, fa, shortName } from "@lib/fa";
import type { PublicCourseCard, PublicReview, PublicTeacherCard } from "@models/index";

export const MODE_FA: Record<string, string> = {
  Online: "آنلاین",
  Group: "گروهی",
  Private: "خصوصی",
  SemiPrivate: "نیمه‌خصوصی",
  Any: "فرقی ندارد",
};

export const CANDO: Array<[level: string, name: string, can: string]> = [
  ["A1", "مبتدی", "خودتان را معرفی کنید و جمله‌های سادهٔ روزمره را بفهمید."],
  ["A2", "مقدماتی", "دربارهٔ کار، خرید و برنامهٔ روزانه گفت‌وگوی کوتاه داشته باشید."],
  ["B1", "متوسط", "در سفر از پس کارها برآیید و تجربه‌ها و برنامه‌هایتان را تعریف کنید."],
  ["B2", "فوق‌متوسط", "با اهل زبان روان گفت‌وگو کنید و متن‌های کاری‌تان را بفهمید."],
  ["C1", "پیشرفته", "در محیط دانشگاهی و کاری دقیق و منعطف بنویسید و صحبت کنید."],
  ["C2", "تسلط", "تقریباً هر چیزی را که می‌شنوید یا می‌خوانید بی‌زحمت بفهمید."],
];

export function canDo(level?: string | null): string | null {
  if (!level) return null;
  const base = level.replace("+", "").replace("Pre-", "");
  return CANDO.find(([l]) => l === base)?.[2] ?? null;
}

export function CourseCard({ c }: { c: PublicCourseCard & { teacherNames?: string[] | null } }) {
  const teachers = c.teacherNames ?? [];
  return (
    <Link className="ccard" href={`/courses/${c.id}`}>
      <div className="row between">
        <Lvl level={c.levelCode} />
        {c.openClassCount > 0 ? (
          <Pill tone="ok" dot>
            {fa(c.openClassCount)} کلاس در حال ثبت‌نام
          </Pill>
        ) : (
          <Pill tone="out">ظرفیت این ترم تکمیل</Pill>
        )}
      </div>
      <div className="col" style={{ gap: 2 }}>
        <h3 className="h3">{c.name}</h3>
        <div className="sm mut">{c.programName}</div>
      </div>
      <div className="meta">
        {c.sessionCount ? (
          <span>
            <Icon name="cal" />
            {fa(c.sessionCount)} جلسه
          </span>
        ) : null}
        <span>
          <Icon name="clock" />
          {fa(c.durationMinutes)} دقیقه
        </span>
        <span>
          <Icon name="users" />
          تا {fa(c.capacity)} نفر
        </span>
      </div>
      <div className="hr" />
      <div className="row between">
        <span className="row gap-s" style={{ minWidth: 0 }}>
          {teachers.length ? (
            <>
              <Avs names={teachers} />
              <span className="xs mut" style={{ whiteSpace: "nowrap", overflow: "hidden", textOverflow: "ellipsis" }}>
                {teachers[0]}
                {teachers.length > 1 ? " و …" : ""}
              </span>
            </>
          ) : (
            <span className="xs mut">{c.teachingModes.map((m) => MODE_FA[m] ?? m).join(" · ")}</span>
          )}
        </span>
        <span className="price">{c.feeAmount != null ? <Money amount={c.feeAmount} currency={c.feeCurrency} /> : <span className="xs mut">شهریه: تماس بگیرید</span>}</span>
      </div>
    </Link>
  );
}

export function TeacherCard({ t }: { t: PublicTeacherCard }) {
  const levels = t.languages.flatMap((l) => l.levels);
  const range = levels.length ? `${levels[0]} – ${levels[levels.length - 1]}` : null;
  return (
    <Link className="tcard" href={`/teachers/${t.id}`}>
      <Ph label="عکس استاد" icon="user" src={t.photoUrl} alt={t.fullName} />
      <div className="tb">
        <div className="row between">
          <h3 className="h3">{t.fullName}</h3>
          {t.rating.count > 0 ? (
            <span className="row gap-xs sm m6">
              <Icon name="star" size="s" className="fill" style={{ color: "#E2A429" }} />
              <span className="num">{fa(t.rating.average)}</span>
              <span className="xs mut">({fa(t.rating.count)})</span>
            </span>
          ) : null}
        </div>
        {t.headline ? <p className="sm mut">{t.headline}</p> : null}
        <div className="row wrap-r gap-s">
          {t.languages.map((l) => (
            <Pill key={l.language} tone="navy">
              {l.language}
            </Pill>
          ))}
          {range ? (
            <Pill tone="out" className="ltr">
              {range}
            </Pill>
          ) : null}
          {t.yearsOfExperience ? <Pill tone="out">{fa(t.yearsOfExperience)} سال سابقه</Pill> : null}
        </div>
        {t.teachingModes.length ? <div className="xs mut">{t.teachingModes.map((m) => MODE_FA[m] ?? m).join(" · ")}</div> : null}
      </div>
    </Link>
  );
}

export function ReviewCard({ r, meta }: { r: PublicReview; meta?: string }) {
  return (
    <figure className="review">
      <div className="row between">
        <Stars value={r.rating} />
        <span className="xs faint">{meta ?? dateFa(r.createdAt, false)}</span>
      </div>
      <blockquote>«{r.comment}»</blockquote>
      <figcaption className="row gap-s">
        <Av name={r.authorName} size="s" />
        <span className="sm m6">{shortName(r.authorName) || r.authorName}</span>
        <span className="xs faint">· {agoFa(r.createdAt)}</span>
      </figcaption>
    </figure>
  );
}

/** Inline JSON-LD for SEO (rendered in server components). */
export function JsonLd({ data }: { data: unknown }) {
  return (
    <script
      type="application/ld+json"
      // JSON-LD must be raw JSON; "<" is escaped so content cannot close the script tag.
      dangerouslySetInnerHTML={{ __html: JSON.stringify(data).replace(/</g, "\\u003c") }}
    />
  );
}
