import type { Metadata } from "next";

import PublicShell from "@components/shell/PublicShell";
import { Crumbs } from "@components/ui/kit";
import { getI18n } from "@lib/i18n/server";
import { serverGet } from "@lib/serverApi";
import type { PublicTeacherCard } from "@models/index";

import TeachersClient from "./TeachersClient";

export const revalidate = 300;

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getI18n();
  return {
    title: t("teachersPage.title"),
    description: "با اساتید مؤسسه، زبان‌ها و سطح‌هایی که تدریس می‌کنند، سابقه و شیوهٔ تدریس آن‌ها آشنا شوید.",
    alternates: { canonical: "/teachers" },
  };
}

export default async function TeachersPage() {
  const teachers = (await serverGet<PublicTeacherCard[]>("Teachers")) ?? [];
  const { t } = await getI18n();
  return (
    <PublicShell active="teachers">
      <section className="phead">
        <div className="wrap col gap-m">
          <Crumbs items={[[t("crumbs.home"), "/"], [t("teachersPage.crumb")]]} />
          <div className="col gap-s">
            <h1 className="h1">{t("teachersPage.h1")}</h1>
            <p className="lead">{t("teachersPage.lead")}</p>
          </div>
        </div>
      </section>
      <TeachersClient teachers={teachers} />
    </PublicShell>
  );
}
