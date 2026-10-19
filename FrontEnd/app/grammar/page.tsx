import type { Metadata } from "next";

import PublicShell from "@components/shell/PublicShell";
import { JsonLd } from "@components/site/blocks";
import { Crumbs } from "@components/ui/kit";
import { siteBaseUrl } from "@lib/api";
import { serverGet } from "@lib/serverApi";
import type { GrammarListItem } from "@models/redesign";

import GrammarListClient from "./GrammarListClient";

export const revalidate = 300;

export const metadata: Metadata = {
  title: "آموزش گرامر انگلیسی",
  description: "درس‌های کوتاه گرامر با توضیح فارسی ساده، ساختار، مثال، اشتباه‌های رایج و تمرین با جواب؛ به ترتیب سطح CEFR.",
  alternates: { canonical: "/grammar" },
};

export default async function GrammarListPage() {
  const lessons = (await serverGet<GrammarListItem[]>("Grammar")) ?? [];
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
      <section className="phead">
        <div className="wrap col gap-m">
          <Crumbs items={[["خانه", "/"], ["گرامر"]]} />
          <div className="col gap-s">
            <h1 className="h1">درس‌های گرامر</h1>
            <p className="lead">درس‌های کوتاه با مثال، تمرین و نسخهٔ PDF برای دانلود.</p>
          </div>
        </div>
      </section>
      <GrammarListClient lessons={lessons} />
    </PublicShell>
  );
}
