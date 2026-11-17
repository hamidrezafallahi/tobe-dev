import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";

import PublicShell from "@components/shell/PublicShell";
import { JsonLd } from "@components/site/blocks";
import { Crumbs, Icon } from "@components/ui/kit";
import { siteBaseUrl, siteName } from "@lib/api";
import { dateFa } from "@lib/fa";
import { renderLesson } from "@lib/grammarMd";
import { getI18n } from "@lib/i18n/server";
import { serverGet, serverGetRecord } from "@lib/serverApi";
import { articleHref, articleTags, type Article, type ArticleSummary } from "@models/articles";

export const revalidate = 300;

/** Next may hand over the segment percent-encoded; the API wants the plain (possibly Persian) slug. */
function plainSlug(raw: string): string | null {
  let slug = raw;
  try {
    slug = decodeURIComponent(raw);
  } catch {
    return null;
  }
  return /^[a-z0-9؀-ۿ-]{1,220}$/.test(slug) ? slug : null;
}

async function load(raw: string) {
  const slug = plainSlug(raw);
  if (!slug) return null;
  return serverGetRecord<Article>(`Articles/${encodeURIComponent(slug)}`);
}

export async function generateMetadata({ params }: { params: Promise<{ slug: string }> }): Promise<Metadata> {
  const { slug } = await params;
  const a = await load(slug);
  const { t } = await getI18n();
  if (!a) return { title: t("articlesPage.notFound") };
  const description = a.metaDescription || a.summary;
  return {
    title: a.title,
    description,
    keywords: articleTags(a.tags),
    alternates: { canonical: articleHref(a.slug) },
    openGraph: {
      type: "article",
      title: a.title,
      description,
      ...(a.publishedAt ? { publishedTime: a.publishedAt } : {}),
      ...(a.updatedAt ? { modifiedTime: a.updatedAt } : {}),
      ...(a.coverImageUrl ? { images: [{ url: a.coverImageUrl, alt: a.title }] } : {}),
    },
  };
}

export default async function ArticlePage({ params }: { params: Promise<{ slug: string }> }) {
  const { slug } = await params;
  const article = await load(slug);
  if (!article) notFound();
  const [{ t }, all] = await Promise.all([getI18n(), serverGet<ArticleSummary[]>("Articles")]);

  const { html, toc } = renderLesson(article.contentMd);
  const sections = toc.filter((x) => x.level === 2);
  const tags = articleTags(article.tags);
  const url = `${siteBaseUrl}${articleHref(article.slug)}`;
  const others = (all ?? []).filter((a) => a.id !== article.id).slice(0, 3);
  const cover = article.coverImageUrl
    ? article.coverImageUrl.startsWith("/")
      ? `${siteBaseUrl}${article.coverImageUrl}`
      : article.coverImageUrl
    : undefined;

  return (
    <PublicShell active="articles">
      <JsonLd
        data={{
          "@context": "https://schema.org",
          "@graph": [
            {
              "@type": "BlogPosting",
              headline: article.title,
              description: article.metaDescription || article.summary,
              url,
              mainEntityOfPage: url,
              inLanguage: "fa-IR",
              ...(cover ? { image: cover } : {}),
              ...(article.publishedAt ? { datePublished: article.publishedAt } : {}),
              ...(article.updatedAt ? { dateModified: article.updatedAt } : {}),
              ...(tags.length ? { keywords: tags.join(", ") } : {}),
              timeRequired: `PT${article.readMinutes}M`,
              author: article.authorName
                ? { "@type": "Person", name: article.authorName }
                : { "@type": "EducationalOrganization", name: siteName, url: siteBaseUrl },
              publisher: { "@type": "EducationalOrganization", name: siteName, url: siteBaseUrl },
            },
            {
              "@type": "BreadcrumbList",
              itemListElement: [
                { "@type": "ListItem", position: 1, name: "خانه", item: siteBaseUrl },
                { "@type": "ListItem", position: 2, name: "مقالات", item: `${siteBaseUrl}/articles` },
                { "@type": "ListItem", position: 3, name: article.title, item: url },
              ],
            },
          ],
        }}
      />
      <section className="phead">
        <div className="wrap col gap-m">
          <Crumbs items={[[t("crumbs.home"), "/"], [t("articlesPage.crumb"), "/articles"], [article.title]]} />
          <h1 className="h-xl">{article.title}</h1>
          <p className="lead">{article.summary}</p>
          <div className="row wrap-r gap-m sm mut">
            {article.authorName ? <span>{t("articlesPage.by", { name: article.authorName })}</span> : null}
            {article.publishedAt ? (
              <time dateTime={article.publishedAt}>{t("articlesPage.published", { date: dateFa(article.publishedAt) })}</time>
            ) : null}
            <span className="row gap-xs">
              <Icon name="clock" size="s" />
              {t("articlesPage.readMinutes", { count: article.readMinutes })}
            </span>
          </div>
        </div>
      </section>

      <section className="sect s">
        <div className="wrap split rev" style={{ ["--aside" as string]: "240px", ["--aside-t" as string]: "200px" }}>
          <aside className="sticky dt-only col gap-s">
            {sections.length > 1 ? (
              <nav className="col" aria-label={article.title}>
                {sections.map((item) => (
                  <a key={item.id} className="sm mut" style={{ padding: "4px 0" }} href={`#${item.id}`}>
                    {item.text}
                  </a>
                ))}
              </nav>
            ) : null}
          </aside>
          <article className="col gap-xl" style={{ minWidth: 0 }}>
            {article.coverImageUrl ? (
              // eslint-disable-next-line @next/next/no-img-element
              <img src={article.coverImageUrl} alt={article.title} style={{ width: "100%", borderRadius: "var(--r-l)", objectFit: "cover", maxHeight: 420 }} />
            ) : null}
            <div className="prose" dangerouslySetInnerHTML={{ __html: html }} />

            {tags.length ? (
              <div className="row wrap-r gap-s" aria-label={t("articlesPage.tags")}>
                {tags.map((tag) => (
                  <span key={tag} className="chip">
                    {tag}
                  </span>
                ))}
              </div>
            ) : null}

            <div className="card navy row between wrap-r gap-m">
              <div className="col gap-xs">
                <b className="h3">{t("articlesPage.ctaH")}</b>
                <span className="sm">{t("articlesPage.ctaS")}</span>
              </div>
              <div className="row gap-s wrap-r">
                <Link className="btn pri" href="/placement-request">
                  {t("articlesPage.ctaPlacement")}
                </Link>
                <Link className="btn sec" href="/courses">
                  {t("articlesPage.ctaCourses")}
                </Link>
              </div>
            </div>

            {others.length ? (
              <div className="col gap-m">
                <h2 className="h2">{t("articlesPage.more")}</h2>
                <ul className="g" style={{ ["--c" as string]: 3, ["--ct" as string]: 2, ["--cm" as string]: 1, listStyle: "none", padding: 0, margin: 0 }}>
                  {others.map((a) => (
                    <li key={a.id}>
                      <Link className="card s hov col gap-xs" style={{ height: "100%" }} href={articleHref(a.slug)}>
                        <b>{a.title}</b>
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
