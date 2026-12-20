import { publicMetadata } from "@lib/seo";
import type { Metadata } from "next";
import Link from "next/link";
import { permanentRedirect } from "next/navigation";

import PublicShell from "@components/shell/PublicShell";
import { JsonLd } from "@components/site/blocks";
import { Crumbs } from "@components/ui/kit";
import { siteBaseUrl } from "@lib/api";
import { getI18n } from "@lib/i18n/server";
import { serverGet } from "@lib/serverApi";
import type { PublicCourseCard } from "@models/index";
import type { PublicSchedule } from "@models/redesign";

import CoursesClient from "./CoursesClient";

export const revalidate = 300;

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getI18n();
  return publicMetadata("/courses", {
    title: t("coursesPage.title"),
    description: "دوره‌های فعال ترم با سطح، تعداد جلسه، ظرفیت، استاد و شهریه؛ کلاس زبان آنلاین ترمی در گروه‌های حداکثر ۱۰ نفره.",
    alternates: { canonical: "/courses" },
  });
}

export default async function CoursesPage({ searchParams }: { searchParams: Promise<{ level?: string; lang?: string }> }) {
  const [courses, schedule, sp] = await Promise.all([
    serverGet<PublicCourseCard[]>("PublicCourses",0),
    serverGet<PublicSchedule>("PublicSchedule"),
    searchParams,
  ]);
  const list = (courses ?? []);
  const { t } = await getI18n();

  return (
    <PublicShell active="courses">
      <JsonLd
        data={{
          "@context": "https://schema.org",
          "@type": "ItemList",
          itemListElement: list.map((c, i) => ({
            "@type": "ListItem",
            position: i + 1,
            url: `${siteBaseUrl}/courses/${c.id}`,
            name: c.name,
            item: { "@type": "Course", name: c.name, url: `${siteBaseUrl}/courses/${c.id}`, courseCode: c.code },
          })),
        }}
      />
      <section className="border-b border-(--line) bg-(--card) pt-7 pb-[22px] sm:pt-12 sm:pb-8">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-4">
          <Crumbs items={[[t("crumbs.home"), "/"], [t("coursesPage.crumb")]]} />
          <div className="flex flex-col gap-2">
            <h1 className="h1">{t("coursesPage.h1")}</h1>
            <Link href="/courses" className="btn sec self-start">{t("programPublic.title")}</Link>
            <p className="lead">
              {schedule?.termName ? t("coursesPage.leadTerm", { term: schedule.termName }) : t("coursesPage.leadNoTerm")} {t("coursesPage.leadCompare")}
            </p>
          </div>
        </div>
      </section>
      <CoursesClient courses={list} initialLevel={sp.level ?? null} />
    </PublicShell>
  );
}
