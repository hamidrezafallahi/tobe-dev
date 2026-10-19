import type { Metadata } from "next";

import PublicShell from "@components/shell/PublicShell";
import { JsonLd } from "@components/site/blocks";
import { Crumbs } from "@components/ui/kit";
import { siteBaseUrl } from "@lib/api";
import { serverGet } from "@lib/serverApi";
import type { PublicCourseCard } from "@models/index";
import type { PublicSchedule } from "@models/redesign";

import CoursesClient from "./CoursesClient";

export const revalidate = 300;

export const metadata: Metadata = {
  title: "دوره‌های آموزش زبان آنلاین",
  description: "دوره‌های فعال ترم با سطح، تعداد جلسه، ظرفیت، استاد و شهریه؛ کلاس زبان آنلاین ترمی در گروه‌های حداکثر ۱۰ نفره.",
  alternates: { canonical: "/courses" },
};

export default async function CoursesPage({ searchParams }: { searchParams: Promise<{ level?: string; lang?: string }> }) {
  const [courses, schedule, sp] = await Promise.all([
    serverGet<PublicCourseCard[]>("PublicCourses"),
    serverGet<PublicSchedule>("PublicSchedule"),
    searchParams,
  ]);
  const list = courses ?? [];

  return (
    <PublicShell active="courses">
      <JsonLd
        data={{
          "@context": "https://schema.org",
          "@type": "ItemList",
          itemListElement: list.map((c, i) => ({ "@type": "ListItem", position: i + 1, url: `${siteBaseUrl}/courses/${c.id}`, name: c.name })),
        }}
      />
      <section className="phead">
        <div className="wrap col gap-m">
          <Crumbs items={[["خانه", "/"], ["دوره‌ها"]]} />
          <div className="col gap-s">
            <h1 className="h1">دوره‌های آموزشی</h1>
            <p className="lead">
              {schedule?.termName ? `دوره‌های فعال ترم ${schedule.termName}.` : "دوره‌های فعال این ترم."} سطح، ساعت و استاد را مقایسه کنید.
            </p>
          </div>
        </div>
      </section>
      <CoursesClient courses={list} initialLevel={sp.level ?? null} initialLanguage={sp.lang ?? null} />
    </PublicShell>
  );
}
