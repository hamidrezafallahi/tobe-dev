import type { Metadata } from "next";
import Link from "next/link";

import PublicShell from "@components/shell/PublicShell";
import { JsonLd } from "@components/site/blocks";
import { Crumbs } from "@components/ui/kit";
import { siteBaseUrl, siteName } from "@lib/api";
import { getI18n } from "@lib/i18n/server";

import VocabularyPractice from "./VocabularyPractice";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getI18n();
  return {
    title: t("vocabPractice.title"),
    description: t("vocabPractice.description"),
    alternates: { canonical: "/vocabulary/practice" },
    robots: { index: false, follow: true },
  };
}

export default async function VocabularyPracticePage() {
  const { t } = await getI18n();
  return (
    <PublicShell active="vocabulary">
      <JsonLd
        data={{
          "@context": "https://schema.org",
          "@type": "LearningResource",
          name: t("vocabPractice.title"),
          description: t("vocabPractice.description"),
          url: `${siteBaseUrl}/vocabulary/practice`,
          inLanguage: ["fa", "en"],
          learningResourceType: "Quiz",
          educationalLevel: ["A1", "A2", "B1", "B2", "C1", "C2"],
          isAccessibleForFree: true,
          about: { "@type": "Thing", name: "English vocabulary" },
          publisher: { "@type": "EducationalOrganization", name: siteName, url: siteBaseUrl },
        }}
      />
      <section className="border-b border-(--line) bg-(--card) pt-7 pb-[22px] sm:pt-12 sm:pb-8">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-4">
          <Crumbs items={[[t("crumbs.home"), "/"], [t("vocabPage.crumb"), "/vocabulary"], [t("vocabPractice.crumb")]]} />
          <div className="flex flex-col gap-2">
            <h1 className="h1">{t("vocabPractice.h1")}</h1>
            <p className="lead">{t("vocabPractice.lead")}</p>
          </div>
        </div>
      </section>
      <section className="py-8 sm:py-12">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-10">
          <VocabularyPractice />
          <div className="card flex flex-col gap-2">
            <h2 className="h3">{t("vocabPractice.howH")}</h2>
            <ul className="flex flex-col gap-1" style={{ margin: 0, paddingInlineStart: 20 }}>
              <li>{t("vocabPractice.how1")}</li>
              <li>{t("vocabPractice.how2")}</li>
              <li>{t("vocabPractice.how3")}</li>
            </ul>
          </div>
          <div className="card navy flex items-center justify-between flex-wrap gap-4">
            <div className="flex flex-col gap-1">
              <b className="h3">{t("vocabPractice.ctaH")}</b>
              <span className="sm">{t("vocabPractice.ctaS")}</span>
            </div>
            <div className="flex items-center gap-2 flex-wrap">
              <Link className="btn pri" href="/placement-request">
                {t("vocabPractice.ctaBtn")}
              </Link>
              <Link className="btn sec" href="/vocabulary">
                {t("vocabPractice.toList")}
              </Link>
            </div>
          </div>
        </div>
      </section>
    </PublicShell>
  );
}
