import Image from "next/image";
import Link from "next/link";
import type { ReactNode } from "react";

import { CANDO } from "@components/site/levels";
import { Icon, Money, cx, lvlTone, type IconName } from "@components/ui/kit";
import type { MessageKey } from "@lib/i18n/messages";
import { getI18n } from "@lib/i18n/server";
import type { PublicCourseCard } from "@models/index";
import type { GrammarListItem } from "@models/redesign";
import { articleHref, pickLocalized, type ArticleSummary } from "@models/articles";

/* Home page blocks from the 2b landing prototype (server components: they read the visitor's language). Colours come from the theme tokens, so the panel's palette
   (Theme Studio) repaints them; the "2b" preset in lib/theme.ts is the prototype's own palette. */

/** "B1" → key of "Intermediate"; Pre-A1 and unknown codes have no name. */
export function levelName(level?: string | null): MessageKey | null {
  return CANDO.find(([l]) => l === level)?.[1] ?? null;
}

/** Section title with an optional "see all" link on the far side. */
export async function SectionHead({ id, title, href, more, sub }: { id?: string; title: string; href?: string; more?: string; sub?: ReactNode }) {
  const { t } = await getI18n();
  return (
    <div className="shead">
      <div className="flex flex-col gap-3" style={{ gap: 6, minWidth: 0 }}>
        <h2 id={id}>{title}</h2>
        {typeof sub === "string" ? <p className="mut">{sub}</p> : sub}
      </div>
      {href ? (
        <Link className="shead-more" href={href}>
          {more ?? t("landing.seeAll")}
          <Icon name="arrowL" size="s" />
        </Link>
      ) : null}
    </div>
  );
}

/** Hero illustration: the prototype's desk scene (whiteboard with the four skills, laptop, mug, notebook). */
export function HeroScene() {
  return (
    <svg className="hscene" viewBox="0 0 640 500" aria-hidden="true" focusable="false">
      <defs>
        <linearGradient id="hs-desk" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0" stopColor="#8f6243" />
          <stop offset="1" stopColor="#4f3423" />
        </linearGradient>
        <linearGradient id="hs-screen" x1="0" y1="0" x2="1" y2="1">
          <stop offset="0" className="hs-s1" />
          <stop offset="1" className="hs-s2" />
        </linearGradient>
      </defs>
      {/* whiteboard */}
      <rect x="52" y="18" width="418" height="278" rx="16" fill="#c9d5e5" />
      <rect x="64" y="30" width="394" height="254" rx="9" fill="#fbfcfe" />
      <path d="M80 42h90l-54 230H80z" fill="#ffffff" opacity=".7" />
      <g className="hs-write">
        <text x="96" y="86" fontSize="42">
          Grammar
        </text>
        <text x="112" y="130" fontSize="27">
          • Vocabulary
        </text>
        <text x="112" y="170" fontSize="27">
          • Speaking
        </text>
        <text x="112" y="210" fontSize="27">
          • Listening
        </text>
        <text x="112" y="250" fontSize="27">
          • Writing
        </text>
      </g>
      <rect x="150" y="292" width="250" height="9" rx="4.5" fill="#b3c1d4" />
      <rect x="250" y="284" width="40" height="9" rx="4.5" className="hs-pri" />
      <rect x="298" y="284" width="32" height="9" rx="4.5" fill="#d14d41" />

      {/* desk */}
      <rect x="0" y="352" width="640" height="148" fill="url(#hs-desk)" />
      <rect x="0" y="352" width="640" height="5" fill="#a87650" />

      {/* laptop */}
      <rect x="318" y="190" width="248" height="164" rx="11" fill="#1b2332" />
      <rect x="328" y="200" width="228" height="144" rx="4" fill="url(#hs-screen)" />
      <circle cx="442" cy="195" r="2" fill="#3b4659" />
      <text x="442" y="285" textAnchor="middle" fontSize="40" className="hs-learn">
        Learn
      </text>
      <path d="M300 354h284l26 18c2 2 1 5-2 5H276c-3 0-4-3-2-5z" fill="#d3d9e2" />
      <path d="M318 358h248l13 8H305z" fill="#a9b3c2" />
      <rect x="404" y="369" width="76" height="4" rx="2" fill="#b9c2cf" />

      {/* mug */}
      <path d="M120 270h96v96a14 14 0 0 1-14 14h-68a14 14 0 0 1-14-14z" className="hs-pri" />
      <path d="M216 290h7a21 21 0 0 1 0 42h-7" fill="none" strokeWidth="11" className="hs-pri-s" />
      <path d="M120 278v88a14 14 0 0 0 14 14h12V278z" fill="#000" opacity=".16" />
      <ellipse cx="168" cy="270" rx="48" ry="8" className="hs-pri-d" />
      <g className="hs-mugt" textAnchor="middle">
        <text x="170" y="306">Better</text>
        <text x="170" y="325">English</text>
        <text x="170" y="344">Brighter</text>
        <text x="170" y="363">Future</text>
      </g>

      {/* headphones */}
      <path d="M28 414c0-32 19-52 46-52s46 20 46 52" fill="none" stroke="#1b2230" strokeWidth="8" strokeLinecap="round" />
      <rect x="16" y="400" width="24" height="36" rx="9" fill="#273043" />
      <rect x="108" y="400" width="24" height="36" rx="9" fill="#273043" />

      {/* notebook and pen */}
      <g transform="rotate(-5 318 454)">
        <rect x="190" y="408" width="254" height="112" rx="6" fill="#f3f6fa" />
        <path d="M208 444h218M208 466h218M208 488h218M208 510h218" stroke="#d3dbe6" strokeWidth="2" />
        {Array.from({ length: 13 }, (_, i) => (
          <circle key={i} cx={208 + i * 18} cy="416" r="3.2" fill="#8d98a9" />
        ))}
      </g>
      <g transform="rotate(-15 340 456)">
        <rect x="234" y="451" width="202" height="10" rx="5" className="hs-pri" />
        <path d="M436 451l19 5-19 5z" fill="#c9d1dc" />
        <rect x="254" y="448" width="6" height="16" rx="2" fill="#c9d1dc" />
      </g>
    </svg>
  );
}

/** Banner illustration: a live class on a laptop, headphones and a greeting. */
export function BannerScene() {
  const side: Array<[number, string, string]> = [
    [52, "var(--av2)", "#3b2c22"],
    [94, "var(--av3)", "#7a4b2a"],
    [136, "var(--av4)", "#22262e"],
  ];
  return (
    <svg className="bscene" viewBox="0 0 560 300" aria-hidden="true" focusable="false">
      <defs>
        <linearGradient id="bs-tile" x1="0" y1="0" x2="1" y2="1">
          <stop offset="0" className="hs-s1" />
          <stop offset="1" className="hs-s2" />
        </linearGradient>
      </defs>
      <circle cx="250" cy="150" r="140" fill="#fff" opacity=".06" />
      <ellipse cx="262" cy="262" rx="190" ry="14" fill="#000" opacity=".18" />

      {/* laptop with a class in progress */}
      <rect x="112" y="40" width="300" height="196" rx="12" fill="#1b2332" />
      <rect x="122" y="50" width="280" height="176" rx="4" fill="#0e1a28" />
      <rect x="130" y="58" width="184" height="124" rx="7" fill="url(#bs-tile)" />
      <path d="M180 182c4-26 18-40 42-40s38 14 42 40z" fill="#e8eef6" />
      <circle cx="222" cy="112" r="23" style={{ fill: "var(--av3)" }} />
      <path d="M199 110c0-17 10-27 23-27s24 10 24 26c-5-8-14-12-24-12s-18 4-23 13z" fill="#3a2a21" />
      <rect x="138" y="166" width="58" height="10" rx="5" fill="#000" opacity=".35" />
      {side.map(([y, face, hair]) => (
        <g key={y}>
          <rect x="320" y={y + 6} width="74" height="38" rx="6" fill="#1d3047" />
          <circle cx="357" cy={y + 22} r="10" style={{ fill: face }} />
          <path d={`M347 ${y + 21}c0-7 4-11 10-11s10 4 10 11c-2-4-6-5-10-5s-8 1-10 5z`} fill={hair} />
          <path d={`M342 ${y + 44}c2-8 8-12 15-12s13 4 15 12z`} fill="#c9d6e6" />
        </g>
      ))}
      <circle cx="226" cy="204" r="9" fill="#2a3a50" />
      <circle cx="250" cy="204" r="9" fill="#2a3a50" />
      <rect x="266" y="195" width="30" height="18" rx="9" fill="#d92d20" />
      <path d="M86 236h352l26 16c2 2 1 5-2 5H62c-3 0-4-3-2-5z" fill="#d3d9e2" />
      <path d="M106 239h312l12 7H94z" fill="#a9b3c2" />

      {/* headphones */}
      <path d="M26 222c0-38 22-62 52-62s52 24 52 62" fill="none" stroke="#1b2230" strokeWidth="9" strokeLinecap="round" />
      <rect x="14" y="206" width="26" height="40" rx="10" fill="#273043" />
      <rect x="116" y="206" width="26" height="40" rx="10" fill="#273043" />

      {/* greetings */}
      <g>
        <rect x="392" y="8" width="128" height="44" rx="22" fill="#fff" />
        <path d="M414 50l-6 16 20-14z" fill="#fff" />
        <text x="456" y="38" textAnchor="middle" fontSize="21" className="bs-hello">
          Hello!
        </text>
      </g>
      <g>
        <rect x="30" y="58" width="86" height="40" rx="20" className="bs-bubble" />
        <path d="M96 96l8 14 2-17z" className="bs-bubble" />
        <text x="73" y="85" textAnchor="middle" fontSize="17" className="bs-salam">
          سلام!
        </text>
      </g>
    </svg>
  );
}

const MOTIFS: Array<[RegExp, IconName]> = [
  [/مکالمه|conversation|speaking/i, "chat"],
  [/گرامر|grammar/i, "note"],
  [/آیلتس|تافل|آزمون|ielts|toefl|exam|pte/i, "award"],
  [/کودک|نوجوان|kids|teen/i, "smile"],
  [/تجاری|business/i, "chart"],
];

/** Course picture until the panel gives the course one: brand gradient, a motif and the program name. */
function CourseCover({ c }: { c: PublicCourseCard }) {
  const text = `${c.name} ${c.programName}`;
  const motif = MOTIFS.find(([re]) => re.test(text))?.[1] ?? "globe";
  return (
    <div className={cx("ccover", lvlTone(c.levelCode))} aria-hidden="true">
      <Icon name={motif} className="cc-ic" />
      <b className="lat ltr">{c.programName || c.levelCode}</b>
    </div>
  );
}

/** Course card of the prototype: picture with a level badge, title, short text and a "view course" link. */
export async function CourseTile({ c }: { c: PublicCourseCard }) {
  const { t } = await getI18n();
  const name = levelName(c.levelCode);
  const blurb =
    c.shortDescription?.trim() ||
    t("landing.blurb", { program: c.programName, sessions: c.sessionCount ? t("landing.blurbSessions", { count: c.sessionCount }) : "", capacity: c.capacity });
  return (
    <Link className="ctile" href={`/courses/${c.id}`}>
      <div className="ctile-m">
        {c.imageUrl ? (
          <Image src={c.imageUrl} alt={t("landing.courseImage", { name: c.name })} fill sizes="(max-width: 639px) 100vw, (max-width: 1199px) 50vw, 300px" unoptimized />
        ) : (
          <CourseCover c={c} />
        )}
        <span className="ctile-b">
          <span className="ltr">{c.levelCode}</span>
          {name ? ` · ${t(name)}` : null}
        </span>
      </div>
      <div className="ctile-t">
        <h3>{c.name}</h3>
        <p className="clamp2">{blurb}</p>
        <div className="ctile-f">
          <span className="more">
            {t("landing.viewCourse")}
            <Icon name="arrowL" size="s" />
          </span>
          {c.feeAmount != null ? (
            <span className="price">
              <Money amount={c.feeAmount} currency={c.feeCurrency} />
            </span>
          ) : null}
        </div>
      </div>
    </Link>
  );
}

/** "Present Simple" from "زمان حال ساده (Present Simple)", else from the slug. */
function latinTerm(g: GrammarListItem) {
  const inTitle = g.title.match(/[A-Za-z][A-Za-z' -]*[A-Za-z]/)?.[0];
  if (inTitle) return inTitle;
  const fromSlug = g.slug.split(/[-_]/).filter((w) => /^[a-z]+$/i.test(w));
  return fromSlug.length ? fromSlug.map((w) => w[0].toUpperCase() + w.slice(1)).join(" ") : "Grammar";
}

/** Article card of the prototype, filled from a grammar lesson. */
export async function ArticleCard({ g }: { g: GrammarListItem }) {
  const { t } = await getI18n();
  return (
    <Link className="acard" href={`/grammar/${g.slug}`}>
      <div className="acard-m" aria-hidden="true">
        <span className="acard-term lat ltr">{latinTerm(g)}</span>
        <span className="acard-aa lat">Aa</span>
      </div>
      <div className="acard-t">
        <h3>{g.title}</h3>
        <p className="clamp2">{g.summary}</p>
        <div className="acard-f">
          <span>
            {t("landing.grammar")} · <span className="ltr">{g.level}</span>
          </span>
          <span>{t("landing.readMinutes", { count: g.readMinutes })}</span>
        </div>
      </div>
    </Link>
  );
}

/** A blog article in the home page's «articles» row (same card as a grammar lesson). */
export async function BlogCard({ a }: { a: ArticleSummary }) {
  const { t, locale } = await getI18n();
  const tag = a.blogTags[0]?.name;
  return (
    <Link className="acard" href={articleHref(a.slug)}>
      <div className="acard-m" aria-hidden="true">
        {tag ? <span className="acard-term">{tag}</span> : null}
        <span className="acard-aa lat">Aa</span>
      </div>
      <div className="acard-t">
        <h3>{pickLocalized(locale, a.titleFa, a.titleEn)}</h3>
        <p className="clamp2">{pickLocalized(locale, a.excerptFa, a.excerptEn)}</p>
        <div className="acard-f">
          <span>{t("pub.nav.articles")}</span>
          <span>{t("landing.readMinutes", { count: a.readMinutes })}</span>
        </div>
      </div>
    </Link>
  );
}
