import type { Metadata } from "next";
import { Suspense } from "react";

import PublicShell from "@components/shell/PublicShell";
import { Crumbs, Icon } from "@components/ui/kit";
import { serverGet } from "@lib/serverApi";
import type { PublicCourseCard } from "@models/index";

import PlacementRequestClient from "./PlacementRequestClient";

export const metadata: Metadata = {
  title: "تعیین سطح زبان رایگان",
  description: "درخواست تعیین سطح رایگان در سه مرحلهٔ کوتاه؛ همکاران ما برای آزمون شفاهی و کتبی ۲۰ دقیقه‌ای با شما تماس می‌گیرند.",
  alternates: { canonical: "/placement-request" },
};

export const revalidate = 600;

export default async function PlacementRequestPage() {
  const courses = (await serverGet<PublicCourseCard[]>("PublicCourses")) ?? [];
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
          <Crumbs items={[["خانه", "/"], ["تعیین سطح"]]} />
          <h1 className="h1">درخواست تعیین سطح رایگان</h1>
          <p className="lead">سه مرحلهٔ کوتاه؛ کمتر از دو دقیقه.</p>
        </div>
      </section>
      <section className="sect s">
        <div className="wrap split" style={{ ["--aside" as string]: "340px", ["--aside-t" as string]: "280px" }}>
          <Suspense fallback={<div className="card raise" style={{ minHeight: 360 }} />}>
            <PlacementRequestClient languages={languages} />
          </Suspense>
          <aside className="col gap-m">
            <div className="card flat col gap-m">
              <b className="h3">بعد از ثبت درخواست</b>
              {(
                [
                  ["phone", "تماس همکاران ما", "تا یک روز کاری"],
                  ["quiz", "آزمون ۲۰ دقیقه‌ای", "شفاهی و کتبی، آنلاین"],
                  ["users", "پیشنهاد کلاس", "هم‌سطح، با ساعت مناسب شما"],
                ] as const
              ).map(([icon, t, x], k) => (
                <div key={t} className="row top gap-m">
                  <span className="ico" style={{ background: "var(--card)" }}>
                    <Icon name={icon} />
                  </span>
                  <div className="col" style={{ gap: 0 }}>
                    <b className="sm">
                      {["۱", "۲", "۳"][k]}. {t}
                    </b>
                    <span className="xs mut">{x}</span>
                  </div>
                </div>
              ))}
            </div>
            <div className="note navy">
              <Icon name="shield" />
              <span className="sm">شماره و اطلاعات شما فقط برای هماهنگی تعیین سطح استفاده می‌شود.</span>
            </div>
          </aside>
        </div>
      </section>
    </PublicShell>
  );
}
