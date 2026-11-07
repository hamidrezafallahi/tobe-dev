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
      <section className="phead">
        <div className="wrap col gap-s">
          <Crumbs items={[[t("crumbs.home"), "/"], [t("feedbackPage.title")]]} />
          <h1 className="h1">{t("feedbackPage.title")}</h1>
          <p className="lead">{t("feedbackPage.lead")}</p>
        </div>
      </section>
      <section className="sect s">
        <div className="wrap" style={{ maxWidth: 720 }}>
          <FeedbackClient />
        </div>
      </section>
    </PublicShell>
  );
}
