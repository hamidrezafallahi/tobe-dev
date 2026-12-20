import { publicMetadata } from "@lib/seo";
import type { Metadata } from "next";

import PublicShell from "@components/shell/PublicShell";
import { JsonLd } from "@components/site/blocks";
import { Crumbs } from "@components/ui/kit";
import { siteBaseUrl } from "@lib/api";
import { getI18n } from "@lib/i18n/server";
import { breadcrumbLd } from "@lib/jsonld";
import { serverGet } from "@lib/serverApi";
import type { PublicSchedule } from "@models/redesign";

import ScheduleClient from "./ScheduleClient";

export const revalidate = 120;

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getI18n();
  return publicMetadata("/schedule", {
    title: t("schedulePage.title"),
    description: "برنامهٔ هفتگی کلاس‌های زبان آنلاین با سطح، استاد، ساعت و تعداد جای خالی هر کلاس.",
    alternates: { canonical: "/schedule" },
  });
}

export default async function SchedulePage() {
  const initial = await serverGet<PublicSchedule>("PublicSchedule",0);
  const { t } = await getI18n();
  return (
    <PublicShell active="schedule">
      <JsonLd
        data={{
          "@context": "https://schema.org",
          "@graph": [
            {
              "@type": "CollectionPage",
              name: t("schedulePage.h1"),
              url: `${siteBaseUrl}/schedule`,
            },
            breadcrumbLd([
              { name: t("crumbs.home"), path: "/" },
              { name: t("schedulePage.crumb"), path: "/schedule" },
            ]),
            {
              "@type": "ItemList",
              itemListElement: (initial?.items ?? []).map((item, index) => ({
                "@type": "ListItem",
                position: index + 1,
                name: item.courseName ?? item.classTitle,
                url: item.courseId ? `${siteBaseUrl}/courses/${item.courseId}` : `${siteBaseUrl}/schedule`,
              })),
            },
          ],
        }}
      />
      {(initial?.items ?? []).length ? (
        <ol className="sr-only">
          {(initial?.items ?? []).map((item) => (
            <li key={item.occurrenceId}>
              {item.courseName ?? item.classTitle} · {item.teacherName} · {item.startsAtUtc}
            </li>
          ))}
        </ol>
      ) : null}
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
