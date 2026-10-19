import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";

import PublicShell from "@components/shell/PublicShell";
import { JsonLd } from "@components/site/blocks";
import { Crumbs, Icon, Lvl } from "@components/ui/kit";
import { siteBaseUrl, siteName } from "@lib/api";
import { fa } from "@lib/fa";
import { renderLesson } from "@lib/grammarMd";
import { serverGet } from "@lib/serverApi";
import type { GrammarLessonFull } from "@models/redesign";

import CopyLink from "./CopyLink";
import PracticeQuiz from "./PracticeQuiz";

export const revalidate = 300;

async function load(slug: string) {
  if (!/^[a-z0-9-]{1,220}$/.test(slug)) return null;
  return serverGet<GrammarLessonFull>(`Grammar/${slug}`);
}

export async function generateMetadata({ params }: { params: Promise<{ slug: string }> }): Promise<Metadata> {
  const { slug } = await params;
  const l = await load(slug);
  if (!l) return { title: "درس پیدا نشد" };
  return {
    title: `${l.title} — آموزش گرامر سطح ${l.level}`,
    description: l.summary,
    alternates: { canonical: `/grammar/${l.slug}` },
    openGraph: { type: "article", title: l.title, description: l.summary },
  };
}

export default async function GrammarLessonPage({ params }: { params: Promise<{ slug: string }> }) {
  const { slug } = await params;
  const lesson = await load(slug);
  if (!lesson) notFound();

  const fromMd = lesson.contentMd ? renderLesson(lesson.contentMd) : null;
  const html = fromMd?.html ?? lesson.contentHtml ?? `<p>${lesson.summary}</p>`;
  const toc = fromMd?.toc.filter((t) => t.level === 2) ?? [];
  const practice = lesson.practice ?? [];
  const url = `${siteBaseUrl}/grammar/${lesson.slug}`;

  return (
    <PublicShell active="grammar">
      <JsonLd
        data={{
          "@context": "https://schema.org",
          "@graph": [
            {
              "@type": ["Article", "LearningResource"],
              headline: lesson.title,
              description: lesson.summary,
              url,
              inLanguage: "fa-IR",
              educationalLevel: lesson.level,
              learningResourceType: "Lesson",
              timeRequired: `PT${lesson.readMinutes}M`,
              about: { "@type": "Thing", name: "English grammar" },
              publisher: { "@type": "EducationalOrganization", name: siteName, url: siteBaseUrl },
            },
            {
              "@type": "BreadcrumbList",
              itemListElement: [
                { "@type": "ListItem", position: 1, name: "خانه", item: siteBaseUrl },
                { "@type": "ListItem", position: 2, name: "گرامر", item: `${siteBaseUrl}/grammar` },
                { "@type": "ListItem", position: 3, name: lesson.title, item: url },
              ],
            },
          ],
        }}
      />
      <section className="phead">
        <div className="wrap col gap-m">
          <Crumbs items={[["خانه", "/"], ["گرامر", "/grammar"], [lesson.title]]} />
          <div className="row gap-s">
            <Lvl level={lesson.level} />
            <span className="sm mut row gap-xs">
              <Icon name="clock" size="s" />
              {fa(lesson.readMinutes)} دقیقه مطالعه
            </span>
          </div>
          <h1 className="h-xl lat" style={{ fontWeight: 600 }}>
            {lesson.title}
          </h1>
          <p className="lead">{lesson.summary}</p>
          <div className="row wrap-r gap-s">
            {lesson.pdfPath ? (
              <a className="btn sec sm" href={lesson.pdfPath} target="_blank" rel="noopener noreferrer" download>
                <Icon name="download" size="s" />
                دانلود PDF
              </a>
            ) : null}
            <CopyLink />
          </div>
        </div>
      </section>

      <section className="sect s">
        <div className="wrap split rev" style={{ ["--aside" as string]: "240px", ["--aside-t" as string]: "200px" }}>
          <aside className="sticky dt-only col gap-s">
            {toc.length > 0 ? (
              <>
                <b className="sm">در این درس</b>
                <nav className="col" aria-label="فهرست درس">
                  {toc.map((t) => (
                    <a key={t.id} className="sm mut" style={{ padding: "4px 0" }} href={`#${t.id}`}>
                      {t.text}
                    </a>
                  ))}
                  {practice.length ? (
                    <a className="sm tl m6" style={{ padding: "4px 0" }} href="#practice">
                      تمرین
                    </a>
                  ) : null}
                </nav>
              </>
            ) : null}
          </aside>
          <article className="col gap-xl" style={{ minWidth: 0 }}>
            <div className="prose" dangerouslySetInnerHTML={{ __html: html }} />

            {practice.length > 0 ? (
              <div id="practice">
                <PracticeQuiz questions={practice} />
              </div>
            ) : null}

            {lesson.previous || lesson.next ? (
              <div className="row between gap-m wrap-r">
                {lesson.previous ? (
                  <Link className="card s hov row gap-s grow" href={`/grammar/${lesson.previous.slug}`}>
                    <Icon name="arrowR" size="s" />
                    <span className="col" style={{ gap: 0 }}>
                      <span className="xs mut">درس قبل</span>
                      <b className="lat">{lesson.previous.title}</b>
                    </span>
                  </Link>
                ) : (
                  <span className="grow" />
                )}
                {lesson.next ? (
                  <Link className="card s hov row gap-s grow" style={{ justifyContent: "flex-end" }} href={`/grammar/${lesson.next.slug}`}>
                    <span className="col" style={{ gap: 0, textAlign: "end" }}>
                      <span className="xs mut">درس بعد</span>
                      <b className="lat">{lesson.next.title}</b>
                    </span>
                    <Icon name="arrowL" size="s" />
                  </Link>
                ) : null}
              </div>
            ) : null}

            <div className="card navy row between wrap-r gap-m">
              <div className="col gap-xs">
                <b className="h3">می‌خواهید در کلاس تمرینش کنید؟</b>
                <span className="sm">
                  {lesson.relatedCourseName
                    ? `این ساختار در دورهٔ «${lesson.relatedCourseName}» تدریس می‌شود؛ با استاد و در گروه‌های کوچک.`
                    : "در کلاس‌های زندهٔ ما این ساختار را با استاد و در گروه‌های کوچک تمرین می‌کنید."}
                </span>
              </div>
              {lesson.relatedCourseId ? (
                <Link className="btn pri" href={`/courses/${lesson.relatedCourseId}`}>
                  دیدن دورهٔ {lesson.relatedCourseLevel ?? lesson.level}
                </Link>
              ) : (
                <Link className="btn pri" href={`/courses?level=${encodeURIComponent(lesson.level)}`}>
                  دوره‌های سطح {lesson.level}
                </Link>
              )}
            </div>
          </article>
        </div>
      </section>
    </PublicShell>
  );
}
