import { publicMetadata } from "@lib/seo";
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
  return publicMetadata("/teachers", {
    title: t("teachersPage.title"),
    description: "با اساتید مؤسسه، زبان‌ها و سطح‌هایی که تدریس می‌کنند، سابقه و شیوهٔ تدریس آن‌ها آشنا شوید.",
    alternates: { canonical: "/teachers" },
  });
}

export default async function TeachersPage() {
  const teachers = (await serverGet<PublicTeacherCard[]>("Teachers")) ?? [];
  const { t } = await getI18n();
  return (
    <PublicShell active="teachers">
      <section className="border-b border-(--line) bg-(--card) pt-7 pb-[22px] sm:pt-12 sm:pb-8">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-4">
          <Crumbs items={[[t("crumbs.home"), "/"], [t("teachersPage.crumb")]]} />
          <div className="flex flex-col gap-2">
            <h1 className="h1">{t("teachersPage.h1")}</h1>
            <p className="lead">{t("teachersPage.lead")}</p>
          </div>
        </div>
      </section>
      <TeachersClient teachers={teachers} />
    </PublicShell>
  );
}
