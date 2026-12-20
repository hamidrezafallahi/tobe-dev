import { publicMetadata } from "@lib/seo";
import type { Metadata } from "next";
import Link from "next/link";

import PublicShell from "@components/shell/PublicShell";
import { JsonLd } from "@components/site/blocks";
import { Crumbs } from "@components/ui/kit";
import { siteBaseUrl } from "@lib/api";
import { ENGLISH_LANGUAGE_ID, type ContentLanguage } from "@lib/contentLanguages";
import { getI18n } from "@lib/i18n/server";
import { serverGet } from "@lib/serverApi";
import { vocabularyQuery } from "@lib/vocabulary";
import type { VocabularyList } from "@models/redesign";

import VocabularyClient from "./VocabularyClient";

export const revalidate = 300;

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getI18n();
  return publicMetadata("/vocabulary", {
    title: t("vocabPage.title"),
    description: "فهرست واژه‌های پرکاربرد با معنی فارسی، تلفظ و جملهٔ نمونه؛ با جستجو و فیلتر زبان و سطح.",
    alternates: { canonical: "/vocabulary" },
  });
}

export default async function VocabularyPage({ searchParams }: { searchParams: Promise<{ q?: string; level?: string; languageId?: string }> }) {
  const sp = await searchParams;
  const q = (sp.q ?? "").trim();
  const level = sp.level ?? "";
  const requestedLanguage = Number(sp.languageId ?? ENGLISH_LANGUAGE_ID);
  const languageId = Number.isSafeInteger(requestedLanguage) && requestedLanguage >= 0 && requestedLanguage <= 2147483647
    ? requestedLanguage : ENGLISH_LANGUAGE_ID;
  const [list, languages, { t }] = await Promise.all([
    serverGet<VocabularyList>(`Vocabulary?${vocabularyQuery(q, level, 1, languageId)}`),
    serverGet<ContentLanguage[]>("ContentLanguages"),
    getI18n(),
  ]);

  return (
    <PublicShell active="vocabulary">
      {!q && !level && languageId === ENGLISH_LANGUAGE_ID && list?.records.length ? (
        <JsonLd
          data={{
            "@context": "https://schema.org",
            "@type": "DefinedTermSet",
            name: "واژه‌های پرکاربرد انگلیسی",
            url: `${siteBaseUrl}/vocabulary`,
            inLanguage: ["en", "fa"],
            hasDefinedTerm: list.records.map((w) => ({ "@type": "DefinedTerm", name: w.word, description: w.meaning })),
          }}
        />
      ) : null}
      <section className="border-b border-(--line) bg-(--card) pt-7 pb-[22px] sm:pt-12 sm:pb-8">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-4">
          <Crumbs items={[[t("crumbs.home"), "/"], [t("vocabPage.crumb")]]} />
          <div className="flex flex-col gap-2">
            <h1 className="h1">{t("vocabPage.h1")}</h1>
            <p className="lead">{t("vocabPage.lead")}</p>
          </div>
          <Link className="btn pri" href="/vocabulary/practice" style={{ alignSelf: "flex-start" }}>
            {t("vocabPractice.practiceLink")}
          </Link>
        </div>
      </section>
      <VocabularyClient initial={list} initialQ={q} initialLevel={level} initialLanguageId={languageId} languages={languages} />
    </PublicShell>
  );
}
