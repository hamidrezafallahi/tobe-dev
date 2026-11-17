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
      <section className="phead">
        <div className="wrap col gap-m">
          <Crumbs items={[[t("crumbs.home"), "/"], [t("vocabPage.crumb"), "/vocabulary"], [t("vocabPractice.crumb")]]} />
          <div className="col gap-s">
            <h1 className="h1">{t("vocabPractice.h1")}</h1>
            <p className="lead">{t("vocabPractice.lead")}</p>
          </div>
        </div>
      </section>
      <section className="sect s">
        <div className="wrap col gap-xl">
          <VocabularyPractice />
          <div className="card col gap-s">
            <h2 className="h3">{t("vocabPractice.howH")}</h2>
            <ul className="col gap-xs" style={{ margin: 0, paddingInlineStart: 20 }}>
              <li>{t("vocabPractice.how1")}</li>
              <li>{t("vocabPractice.how2")}</li>
              <li>{t("vocabPractice.how3")}</li>
            </ul>
          </div>
          <div className="card navy row between wrap-r gap-m">
            <div className="col gap-xs">
              <b className="h3">{t("vocabPractice.ctaH")}</b>
              <span className="sm">{t("vocabPractice.ctaS")}</span>
            </div>
            <div className="row gap-s wrap-r">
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
