import type { Metadata } from "next";

import PublicShell from "@components/shell/PublicShell";
import { JsonLd } from "@components/site/blocks";
import { Crumbs } from "@components/ui/kit";
import { siteBaseUrl } from "@lib/api";
import { serverGet } from "@lib/serverApi";
import { vocabularyQuery } from "@lib/vocabulary";
import type { VocabularyList } from "@models/redesign";

import VocabularyClient from "./VocabularyClient";

export const revalidate = 300;

export const metadata: Metadata = {
  title: "واژه‌های پرکاربرد انگلیسی با معنی فارسی",
  description: "فهرست واژه‌های پرکاربرد انگلیسی از سطح A1 تا C2 با معنی فارسی، تلفظ (IPA) و جملهٔ نمونه؛ با جستجوی انگلیسی یا فارسی.",
  alternates: { canonical: "/vocabulary" },
};

export default async function VocabularyPage({ searchParams }: { searchParams: Promise<{ q?: string; level?: string }> }) {
  const sp = await searchParams;
  const q = (sp.q ?? "").trim();
  const level = sp.level ?? "";
  const list = await serverGet<VocabularyList>(`Vocabulary?${vocabularyQuery(q, level, 1)}`);

  return (
    <PublicShell active="vocabulary">
      {!q && !level && list?.records.length ? (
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
      <section className="phead">
        <div className="wrap col gap-m">
          <Crumbs items={[["خانه", "/"], ["واژه‌ها"]]} />
          <div className="col gap-s">
            <h1 className="h1">واژه‌های پرکاربرد انگلیسی</h1>
            <p className="lead">معنی فارسی، تلفظ و جملهٔ نمونه؛ واژه را به انگلیسی یا معنی‌اش را به فارسی جستجو کنید.</p>
          </div>
        </div>
      </section>
      <VocabularyClient initial={list} initialQ={q} initialLevel={level} />
    </PublicShell>
  );
}
