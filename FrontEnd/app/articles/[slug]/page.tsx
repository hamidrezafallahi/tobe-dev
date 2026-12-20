import { publicMetadata } from "@lib/seo";
import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";

import PublicShell from "@components/shell/PublicShell";
import { JsonLd } from "@components/site/blocks";
import { Crumbs, Icon } from "@components/ui/kit";
import { siteBaseUrl, siteName } from "@lib/api";
import { extractFaqFromHtml, stripFaqSectionFromHtml } from "@lib/articleFaq";
import { dateFa } from "@lib/fa";
import { renderLesson } from "@lib/grammarMd";
import { getI18n } from "@lib/i18n/server";
import { serverGet, serverGetRecord } from "@lib/serverApi";
import { articleHref, pickLocalized, splitKeywords, type Article, type ArticleSummary } from "@models/articles";

export const revalidate = 300;

/** Next may hand over the segment percent-encoded; the API wants the plain (possibly Persian) slug. */
function plainSlug(raw: string): string | null {
  let slug = raw;
  try {
    slug = decodeURIComponent(raw);
  } catch {
    return null;
  }
  return /^[a-z0-9؀-ۿ-]{1,200}$/.test(slug) ? slug : null;
}

async function load(raw: string) {
  const slug = plainSlug(raw);
  if (!slug) return null;
  return serverGetRecord<Article>(`Articles/${encodeURIComponent(slug)}`);
}

/** Thumbnail as an absolute URL (Open Graph and JSON-LD need one). */
const absolute = (url?: string | null) => (url ? (url.startsWith("/") ? `${siteBaseUrl}${url}` : url) : undefined);

/** Localized SEO fields, with luca-dev's fallbacks: meta description → excerpt → intro (160 chars). */
function seoOf(a: Article, locale: string) {
  const title = pickLocalized(locale, a.titleFa, a.titleEn);
  const excerpt = pickLocalized(locale, a.excerptFa, a.excerptEn);
  const intro = pickLocalized(locale, a.introFa, a.introEn).replace(/[#*_`>[\]]/g, "").replace(/\s+/g, " ").trim();
  const description = (pickLocalized(locale, a.metaDescriptionFa, a.metaDescriptionEn) || excerpt || intro).slice(0, 160);
  const keywords = splitKeywords(pickLocalized(locale, a.metaKeywordsFa, a.metaKeywordsEn));
  return { title, description, keywords };
}

export async function generateMetadata({ params }: { params: Promise<{ slug: string }> }): Promise<Metadata> {
  const { slug } = await params;
  const a = await load(slug);
  const { t, locale } = await getI18n();
  if (!a) return { title: t("articlesPage.notFound"), robots: { index: false, follow: true } };
  const { title, description, keywords } = seoOf(a, locale);
  const image = absolute(a.thumbnailFile);
  const url = `${siteBaseUrl}${articleHref(a.slug)}`;
  return publicMetadata(articleHref(a.slug), {
    title,
    description,
    keywords: keywords.length ? keywords : a.blogTags.map((x) => x.name),
    alternates: { canonical: articleHref(a.slug) },
    robots: { index: true, follow: true },
    openGraph: {
      type: "article",
      url,
      siteName,
      locale: locale === "en" ? "en_US" : "fa_IR",
      title,
      description,
      ...(a.publishedAt ? { publishedTime: a.publishedAt } : {}),
      modifiedTime: a.updatedAt ?? a.publishedAt ?? a.createdAt,
      ...(a.authorName ? { authors: [a.authorName] } : {}),
      ...(a.blogTags.length ? { tags: a.blogTags.map((x) => x.name) } : {}),
      ...(image ? { images: [{ url: image, alt: title }] } : {}),
    },
    twitter: {
      card: image ? "summary_large_image" : "summary",
      title,
      description,
      ...(image ? { images: [image] } : {}),
    },
  });
}

export default async function ArticlePage({ params }: { params: Promise<{ slug: string }> }) {
  const { slug } = await params;
  const article = await load(slug);
  if (!article) notFound();
  const [{ t, locale }, all] = await Promise.all([getI18n(), serverGet<ArticleSummary[]>("Articles")]);

  const { title, description, keywords } = seoOf(article, locale);
  const intro = renderLesson(pickLocalized(locale, article.introFa, article.introEn)).html;
  const body = renderLesson(pickLocalized(locale, article.contentFa, article.contentEn));
  const conclusionMd = pickLocalized(locale, article.conclusionFa, article.conclusionEn);
  const conclusion = conclusionMd ? renderLesson(conclusionMd).html : "";
  const faqItems = extractFaqFromHtml(body.html);
  const contentHtml = faqItems.length ? stripFaqSectionFromHtml(body.html) : body.html;
  const sections = body.toc.filter((x) => x.level === 2 && !/سوالات متداول|سؤالات متداول|پرسش‌های|faq|frequently/i.test(x.text));

  const url = `${siteBaseUrl}${articleHref(article.slug)}`;
  const cover = absolute(article.thumbnailFile);
  const others = (all ?? []).filter((a) => a.id !== article.id).slice(0, 3);
  const publisher = { "@type": "EducationalOrganization", name: siteName, url: siteBaseUrl };

  return (
    <PublicShell active="articles">
      <JsonLd
        data={{
          "@context": "https://schema.org",
          "@graph": [
            {
              "@type": "BlogPosting",
              "@id": `${url}#article`,
              headline: title,
              description,
              url,
              mainEntityOfPage: { "@type": "WebPage", "@id": url },
              inLanguage: locale === "en" ? "en" : "fa-IR",
              ...(cover ? { image: [cover] } : {}),
              datePublished: article.publishedAt ?? article.createdAt,
              dateModified: article.updatedAt ?? article.publishedAt ?? article.createdAt,
              ...(keywords.length ? { keywords: keywords.join(", ") } : {}),
              ...(article.blogTags.length ? { about: article.blogTags.map((x) => ({ "@type": "Thing", name: x.name })) } : {}),
              timeRequired: `PT${article.readMinutes}M`,
              author: article.authorName ? { "@type": "Person", name: article.authorName } : publisher,
              publisher,
            },
            {
              "@type": "BreadcrumbList",
              itemListElement: [
                { "@type": "ListItem", position: 1, name: t("crumbs.home"), item: siteBaseUrl },
                { "@type": "ListItem", position: 2, name: t("articlesPage.crumb"), item: `${siteBaseUrl}/articles` },
                { "@type": "ListItem", position: 3, name: title, item: url },
              ],
            },
            ...(faqItems.length
              ? [
                  {
                    "@type": "FAQPage",
                    mainEntity: faqItems.map((f) => ({
                      "@type": "Question",
                      name: f.question,
                      acceptedAnswer: { "@type": "Answer", text: f.answer },
                    })),
                  },
                ]
              : []),
          ],
        }}
      />
      <section className="border-b border-(--line) bg-(--card) pt-7 pb-[22px] sm:pt-12 sm:pb-8">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-4">
          <Crumbs items={[[t("crumbs.home"), "/"], [t("articlesPage.crumb"), "/articles"], [title]]} />
          <h1 className="h-xl">{title}</h1>
          {description ? <p className="lead">{pickLocalized(locale, article.excerptFa, article.excerptEn) || description}</p> : null}
          <div className="flex items-center flex-wrap gap-4 sm mut">
            {article.authorName ? <span>{t("articlesPage.by", { name: article.authorName })}</span> : null}
            {article.publishedAt ? (
              <time dateTime={article.publishedAt}>{t("articlesPage.published", { date: dateFa(article.publishedAt) })}</time>
            ) : null}
            {article.updatedAt && article.publishedAt && article.updatedAt.slice(0, 10) !== article.publishedAt.slice(0, 10) ? (
              <time dateTime={article.updatedAt}>{t("articlesPage.updated", { date: dateFa(article.updatedAt) })}</time>
            ) : null}
            <span className="flex items-center gap-1">
              <Icon name="clock" size="s" />
              {t("articlesPage.readMinutes", { count: article.readMinutes })}
            </span>
          </div>
        </div>
      </section>

      <section className="py-8 sm:py-12">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 grid grid-cols-1 items-start gap-5 sm:gap-6 desktop:gap-8 desktop:grid-cols-[var(--aside,360px)_minmax(0,1fr)] sm:grid-cols-[var(--aside-t,300px)_minmax(0,1fr)]" style={{ ["--aside" as string]: "240px", ["--aside-t" as string]: "200px" }}>
          <aside data-sticky-aside className="sm:sticky sm:top-24 dt-only flex flex-col gap-2">
            {sections.length > 1 ? (
              <nav className="flex flex-col gap-3" aria-label={t("articlesPage.toc")}>
                {sections.map((item) => (
                  <a key={item.id} className="sm mut" style={{ padding: "4px 0" }} href={`#${item.id}`}>
                    {item.text}
                  </a>
                ))}
              </nav>
            ) : null}
          </aside>
          <article className="flex flex-col gap-10" style={{ minWidth: 0 }}>
            {article.thumbnailFile ? (
              // Thumbnails are a site path or any https host, so a plain img avoids next/image host config.
              // eslint-disable-next-line @next/next/no-img-element
              <img
                src={article.thumbnailFile}
                alt={title}
                fetchPriority="high"
                style={{ width: "100%", borderRadius: "var(--r-l)", objectFit: "cover", maxHeight: 420 }}
              />
            ) : null}
            <div className="prose" id="intro" dangerouslySetInnerHTML={{ __html: intro }} />
            <div className="prose" id="content" dangerouslySetInnerHTML={{ __html: contentHtml }} />
            {conclusion ? (
              <section className="flex flex-col gap-2" id="conclusion" aria-labelledby="conclusion-h">
                <h2 className="h2" id="conclusion-h">
                  {t("articlesPage.conclusion")}
                </h2>
                <div className="prose" dangerouslySetInnerHTML={{ __html: conclusion }} />
              </section>
            ) : null}

            {faqItems.length ? (
              <section className="flex flex-col gap-2" id="faq" aria-labelledby="faq-h">
                <h2 className="h2" id="faq-h">
                  {t("articlesPage.faq")}
                </h2>
                {faqItems.map((f) => (
                  <details key={f.question} className="card s">
                    <summary>
                      <b>{f.question}</b>
                    </summary>
                    <p className="sm" style={{ marginBottom: 0 }}>
                      {f.answer}
                    </p>
                  </details>
                ))}
              </section>
            ) : null}

            {article.blogTags.length ? (
              <div className="flex items-center flex-wrap gap-2" aria-label={t("articlesPage.tags")}>
                {article.blogTags.map((tag) => (
                  <span key={tag.id} className="chip">
                    {tag.name}
                  </span>
                ))}
              </div>
            ) : null}

            <div className="card navy flex items-center justify-between flex-wrap gap-4">
              <div className="flex flex-col gap-1">
                <b className="h3">{t("articlesPage.ctaH")}</b>
                <span className="sm">{t("articlesPage.ctaS")}</span>
              </div>
              <div className="flex items-center gap-2 flex-wrap">
                <Link className="btn pri" href="/placement-request">
                  {t("articlesPage.ctaPlacement")}
                </Link>
                <Link className="btn sec" href="/courses">
                  {t("articlesPage.ctaCourses")}
                </Link>
              </div>
            </div>

            {others.length ? (
              <div className="flex flex-col gap-4">
                <h2 className="h2">{t("articlesPage.more")}</h2>
                <ul className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-2 desktop:grid-cols-3" style={{ listStyle: "none", padding: 0, margin: 0 }}>
                  {others.map((a) => (
                    <li key={a.id}>
                      <Link className="card s hov flex flex-col gap-1" style={{ height: "100%" }} href={articleHref(a.slug)}>
                        <b>{pickLocalized(locale, a.titleFa, a.titleEn)}</b>
                        <span className="xs mut">{t("articlesPage.readMinutes", { count: a.readMinutes })}</span>
                      </Link>
                    </li>
                  ))}
                </ul>
              </div>
            ) : null}
          </article>
        </div>
      </section>
    </PublicShell>
  );
}
