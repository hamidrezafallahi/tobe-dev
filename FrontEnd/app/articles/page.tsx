import { publicMetadata } from "@lib/seo";
import ResponsiveList from "@components/ui/ResponsiveList";
import type { Metadata } from "next";
import Link from "next/link";

import PublicShell from "@components/shell/PublicShell";
import { JsonLd } from "@components/site/blocks";
import { Crumbs, Empty, Icon } from "@components/ui/kit";
import { siteBaseUrl, siteName } from "@lib/api";
import { dateFa } from "@lib/fa";
import { getI18n } from "@lib/i18n/server";
import { serverGet } from "@lib/serverApi";
import { articleHref, pickLocalized, type ArticleSummary } from "@models/articles";

export const revalidate = 300;

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getI18n();
  return publicMetadata("/articles", {
    title: t("articlesPage.title"),
    description: t("articlesPage.description"),
    alternates: { canonical: "/articles" },
    openGraph: { type: "website", title: t("articlesPage.title"), description: t("articlesPage.description") },
  });
}

export default async function ArticlesPage() {
  const articles = (await serverGet<ArticleSummary[]>("Articles")) ?? [];
  const { t, locale } = await getI18n();
  const abs = (url?: string | null) => (url ? (url.startsWith("/") ? `${siteBaseUrl}${url}` : url) : undefined);

  return (
    <PublicShell active="articles">
      <JsonLd
        data={{
          "@context": "https://schema.org",
          "@type": "Blog",
          name: t("articlesPage.title"),
          url: `${siteBaseUrl}/articles`,
          inLanguage: locale === "en" ? "en" : "fa-IR",
          publisher: { "@type": "EducationalOrganization", name: siteName, url: siteBaseUrl },
          blogPost: articles.map((a) => ({
            "@type": "BlogPosting",
            headline: pickLocalized(locale, a.titleFa, a.titleEn),
            description: pickLocalized(locale, a.excerptFa, a.excerptEn),
            url: `${siteBaseUrl}${articleHref(a.slug)}`,
            ...(a.thumbnailFile ? { image: abs(a.thumbnailFile) } : {}),
            ...(a.authorName ? { author: { "@type": "Person", name: a.authorName } } : {}),
            datePublished: a.publishedAt ?? a.createdAt,
            dateModified: a.updatedAt ?? a.publishedAt ?? a.createdAt,
          })),
        }}
      />
      <section className="border-b border-(--line) bg-(--card) pt-7 pb-[22px] sm:pt-12 sm:pb-8">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-4">
          <Crumbs items={[[t("crumbs.home"), "/"], [t("articlesPage.crumb")]]} />
          <div className="flex flex-col gap-2">
            <h1 className="h1">{t("articlesPage.h1")}</h1>
            <p className="lead">{t("articlesPage.lead")}</p>
          </div>
        </div>
      </section>
      <section className="py-8 sm:py-12">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10">
          {articles.length === 0 ? (
            <Empty
              icon="note"
              title={t("articlesPage.emptyT")}
              text={t("articlesPage.emptyS")}
              action={
                <Link className="btn sec" href="/grammar">
                  {t("articlesPage.toGrammar")}
                </Link>
              }
            />
          ) : (
            <ul className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-2 desktop:grid-cols-3" style={{ listStyle: "none", padding: 0, margin: 0 }}>
              <ResponsiveList inList>{articles.map((a) => (
                <li key={a.id}>
                  <Link className="card hov flex flex-col gap-2" style={{ height: "100%" }} href={articleHref(a.slug)}>
                    {a.thumbnailFile ? (
                      // Thumbnail URLs are admin-entered (site path or any https host), so a plain img avoids next/image host config.
                      // eslint-disable-next-line @next/next/no-img-element
                      <img src={a.thumbnailFile} alt={pickLocalized(locale, a.titleFa, a.titleEn)} loading="lazy" style={{ width: "100%", aspectRatio: "16/9", objectFit: "cover", borderRadius: "var(--r)" }} />
                    ) : null}
                    <h2 className="h3">{pickLocalized(locale, a.titleFa, a.titleEn)}</h2>
                    <p className="sm mut" style={{ margin: 0 }}>
                      {pickLocalized(locale, a.excerptFa, a.excerptEn)}
                    </p>
                    <span className="xs mut flex items-center gap-1" style={{ marginTop: "auto" }}>
                      <Icon name="clock" size="s" />
                      {t("articlesPage.readMinutes", { count: a.readMinutes })}
                      {a.publishedAt ? <> · {dateFa(a.publishedAt)}</> : null}
                    </span>
                  </Link>
                </li>
              ))}</ResponsiveList>
            </ul>
          )}
        </div>
      </section>
    </PublicShell>
  );
}
