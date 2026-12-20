import { publicMetadata } from "@lib/seo";
import type { Metadata } from "next";

import PublicShell from "@components/shell/PublicShell";
import { JsonLd } from "@components/site/blocks";
import { Crumbs } from "@components/ui/kit";
import { siteBaseUrl } from "@lib/api";
import type { ContentLanguage } from "@lib/contentLanguages";
import { getI18n } from "@lib/i18n/server";
import { serverGet } from "@lib/serverApi";
import type { GrammarListItem } from "@models/redesign";

import GrammarListClient from "./GrammarListClient";

export const revalidate = 300;

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getI18n();
  return publicMetadata("/grammar", {
    title: t("grammarPage.title"),
    description: "درس‌های کوتاه گرامر با توضیح فارسی ساده، ساختار، مثال، اشتباه‌های رایج و تمرین با جواب؛ به ترتیب سطح CEFR.",
    alternates: { canonical: "/grammar" },
  });
}

export default async function GrammarListPage() {
  const [records, languages, { t }] = await Promise.all([
    serverGet<GrammarListItem[]>("Grammar"),
    serverGet<ContentLanguage[]>("ContentLanguages"),
    getI18n(),
  ]);
  const lessons = records ?? [];
  return (
    <PublicShell active="grammar">
      <JsonLd
        data={{
          "@context": "https://schema.org",
          "@type": "CollectionPage",
          name: "درس‌های گرامر",
          url: `${siteBaseUrl}/grammar`,
          hasPart: lessons.map((l) => ({ "@type": "LearningResource", name: l.title, url: `${siteBaseUrl}/grammar/${l.slug}`, educationalLevel: l.level })),
        }}
      />
      <section className="border-b border-(--line) bg-(--card) pt-7 pb-[22px] sm:pt-12 sm:pb-8">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-4">
          <Crumbs items={[[t("crumbs.home"), "/"], [t("grammarPage.crumb")]]} />
          <div className="flex flex-col gap-2">
            <h1 className="h1">{t("grammarPage.h1")}</h1>
            <p className="lead">{t("grammarPage.lead")}</p>
          </div>
        </div>
      </section>
      <GrammarListClient lessons={lessons} languages={languages} />
    </PublicShell>
  );
}
