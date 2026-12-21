import { publicMetadata } from "@lib/seo";
import type { Metadata } from "next";
import { Suspense } from "react";
import Link from "next/link";

import PublicShell from "@components/shell/PublicShell";
import { Crumbs, Icon } from "@components/ui/kit";
import type { MessageKey } from "@lib/i18n/messages";
import { getI18n } from "@lib/i18n/server";
import { serverGet, serverGetRecord } from "@lib/serverApi";
import type { PublicCourseCard } from "@models/index";
import { parsePublicClassId, type PlacementClass } from "@lib/coursePublic";

import PlacementRequestClient from "./PlacementRequestClient";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getI18n();
  return publicMetadata("/placement-request", {
    title: t("placementPage.title"),
    description: t("placementPage.description"),
    alternates: { canonical: "/placement-request" },
  });
}

export const revalidate = 600;

export default async function PlacementRequestPage({searchParams}:{searchParams:Promise<{classId?:string}>}) {
  const sp=await searchParams;
  const classId=parsePublicClassId(sp.classId);
  const [courses,selection]=await Promise.all([
    serverGet<PublicCourseCard[]>("PublicCourses"),
    classId===null?Promise.resolve(null):serverGetRecord<PlacementClass>(`PublicCourses/classes/${classId}/placement`,0)
  ]);
  const { t, num } = await getI18n();
  const languages: Array<{language:string;count:number}> = [];

  return (
    <PublicShell active="placement">
      <section className="border-b border-(--line) bg-(--card) pt-7 pb-[22px] sm:pt-12 sm:pb-8">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-2">
          <Crumbs items={[[t("crumbs.home"), "/"], [t("placementPage.crumb")]]} />
          <h1 className="h1">{t("placementPage.h1")}</h1>
          <p className="lead">{t("placementPage.lead")}</p>
        </div>
      </section>
      <section className="py-8 sm:py-12">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 grid grid-cols-1 items-start gap-5 sm:gap-6 desktop:gap-8 desktop:grid-cols-[minmax(0,1fr)_var(--aside,360px)] sm:grid-cols-[minmax(0,1fr)_var(--aside-t,300px)]" style={{ ["--aside" as string]: "340px", ["--aside-t" as string]: "280px" }}>
          <div className="flex flex-col gap-5">
            <section className="card raise flex flex-col gap-3" aria-labelledby="online-placement-title">
              <h2 id="online-placement-title" className="h2">{t("placementPage.onlineH")}</h2>
              <p>{t("placementPage.onlineText")}</p>
              <div className="flex items-center flex-wrap gap-2">
                <Link href="/dashboard/placement" className="btn pri" prefetch={false}>
                  {t("placementPage.startOnline")}
                </Link>
                <Link href="/register?next=%2Fdashboard%2Fplacement" className="btn sec">
                  {t("placementPage.registerOnline")}
                </Link>
              </div>
            </section>
            <section className="flex flex-col gap-3" aria-labelledby="callback-placement-title">
              <h2 id="callback-placement-title" className="h2">{t("placementPage.callbackH")}</h2>
              <p className="mut">{t("placementPage.callbackText")}</p>
              <Suspense fallback={<div className="card raise" style={{ minHeight: 360 }} />}>
                <PlacementRequestClient key={String(classId??sp.classId??"general")} languages={languages} selection={selection} invalidSelection={sp.classId!==undefined&&!selection} />
              </Suspense>
            </section>
          </div>
          <aside className="flex flex-col gap-4">
            <div className="card flat flex flex-col gap-4">
              <b className="h3">{t("placementPage.afterH")}</b>
              {(
                [
                  ["phone", "placementPage.callT", "placementPage.callS"],
                  ["quiz", "placementPage.testT", "placementPage.testS"],
                  ["users", "placementPage.classT", "placementPage.classS"],
                ] as const satisfies ReadonlyArray<readonly [string, MessageKey, MessageKey]>
              ).map(([icon, title, sub], k) => (
                <div key={title} className="flex items-start gap-4">
                  <span className="ico" style={{ background: "var(--card)" }}>
                    <Icon name={icon} />
                  </span>
                  <div className="flex flex-col gap-3" style={{ gap: 0 }}>
                    <b className="sm">
                      {num(k + 1)}. {t(title)}
                    </b>
                    <span className="xs mut">{t(sub)}</span>
                  </div>
                </div>
              ))}
            </div>
            <div className="note navy">
              <Icon name="shield" />
              <span className="sm">{t("placementPage.privacy")}</span>
            </div>
          </aside>
        </div>
      </section>
    </PublicShell>
  );
}
