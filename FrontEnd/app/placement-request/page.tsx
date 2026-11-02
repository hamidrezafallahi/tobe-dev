import type { Metadata } from "next";
import { Suspense } from "react";

import PublicShell from "@components/shell/PublicShell";
import { Crumbs, Icon } from "@components/ui/kit";
import type { MessageKey } from "@lib/i18n/messages";
import { getI18n } from "@lib/i18n/server";
import { serverGet } from "@lib/serverApi";
import type { PublicCourseCard } from "@models/index";

import PlacementRequestClient from "./PlacementRequestClient";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getI18n();
  return {
    title: t("placementPage.title"),
    description: "درخواست تعیین سطح رایگان در سه مرحلهٔ کوتاه؛ همکاران ما برای آزمون شفاهی و کتبی ۲۰ دقیقه‌ای با شما تماس می‌گیرند.",
    alternates: { canonical: "/placement-request" },
  };
}

export const revalidate = 600;

export default async function PlacementRequestPage() {
  const courses = (await serverGet<PublicCourseCard[]>("PublicCourses")) ?? [];
  const { t, num } = await getI18n();
  const languages = Object.entries(
    courses.reduce<Record<string, number>>((acc, c) => {
      if (c.language) acc[c.language] = (acc[c.language] ?? 0) + 1;
      return acc;
    }, {})
  ).map(([language, count]) => ({ language, count }));

  return (
    <PublicShell active="placement">
      <section className="phead">
        <div className="wrap col gap-s">
          <Crumbs items={[[t("crumbs.home"), "/"], [t("placementPage.crumb")]]} />
          <h1 className="h1">{t("placementPage.h1")}</h1>
          <p className="lead">{t("placementPage.lead")}</p>
        </div>
      </section>
      <section className="sect s">
        <div className="wrap split" style={{ ["--aside" as string]: "340px", ["--aside-t" as string]: "280px" }}>
          <Suspense fallback={<div className="card raise" style={{ minHeight: 360 }} />}>
            <PlacementRequestClient languages={languages} />
          </Suspense>
          <aside className="col gap-m">
            <div className="card flat col gap-m">
              <b className="h3">{t("placementPage.afterH")}</b>
              {(
                [
                  ["phone", "placementPage.callT", "placementPage.callS"],
                  ["quiz", "placementPage.testT", "placementPage.testS"],
                  ["users", "placementPage.classT", "placementPage.classS"],
                ] as const satisfies ReadonlyArray<readonly [string, MessageKey, MessageKey]>
              ).map(([icon, title, sub], k) => (
                <div key={title} className="row top gap-m">
                  <span className="ico" style={{ background: "var(--card)" }}>
                    <Icon name={icon} />
                  </span>
                  <div className="col" style={{ gap: 0 }}>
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
