import type { Metadata } from "next";

import PublicShell from "@components/shell/PublicShell";
import { Crumbs } from "@components/ui/kit";
import { getI18n } from "@lib/i18n/server";

import FeedbackClient from "./FeedbackClient";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getI18n();
  return {
    title: t("feedbackPage.title"),
    description: t("feedbackPage.lead"),
    alternates: { canonical: "/feedback" },
  };
}

export default async function FeedbackPage() {
  const { t } = await getI18n();
  return (
    <PublicShell>
      <section className="border-b border-(--line) bg-(--card) pt-7 pb-[22px] sm:pt-12 sm:pb-8">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-2">
          <Crumbs items={[[t("crumbs.home"), "/"], [t("feedbackPage.title")]]} />
          <h1 className="h1">{t("feedbackPage.title")}</h1>
          <p className="lead">{t("feedbackPage.lead")}</p>
        </div>
      </section>
      <section className="py-8 sm:py-12">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10" style={{ maxWidth: 720 }}>
          <FeedbackClient />
        </div>
      </section>
    </PublicShell>
  );
}
