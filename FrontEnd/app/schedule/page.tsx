import type { Metadata } from "next";

import PublicShell from "@components/shell/PublicShell";
import { Crumbs } from "@components/ui/kit";
import { getI18n } from "@lib/i18n/server";
import { serverGet } from "@lib/serverApi";
import type { PublicSchedule } from "@models/redesign";

import ScheduleClient from "./ScheduleClient";

export const revalidate = 120;

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getI18n();
  return {
    title: t("schedulePage.title"),
    description: "برنامهٔ هفتگی کلاس‌های زبان آنلاین با سطح، استاد، ساعت و تعداد جای خالی هر کلاس.",
    alternates: { canonical: "/schedule" },
  };
}

export default async function SchedulePage() {
  const initial = await serverGet<PublicSchedule>("PublicSchedule",0);
  const { t } = await getI18n();
  return (
    <PublicShell active="schedule">
      <section className="border-b border-(--line) bg-(--card) pt-7 pb-[22px] sm:pt-12 sm:pb-8">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-2">
          <Crumbs items={[[t("crumbs.home"), "/"], [t("schedulePage.crumb")]]} />
          <h1 className="h1">{t("schedulePage.h1")}</h1>
          <p className="lead">
            {initial?.termName ? t("schedulePage.termPrefix", { term: initial.termName }) : ""}
            {t("schedulePage.localTime")}
          </p>
        </div>
      </section>
      <ScheduleClient initial={initial} />
    </PublicShell>
  );
}
