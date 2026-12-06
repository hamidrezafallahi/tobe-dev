import type { Metadata } from "next";

import PublicShell from "@components/shell/PublicShell";
import { Crumbs } from "@components/ui/kit";
import { getI18n } from "@lib/i18n/server";

import LibraryClient from "./LibraryClient";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getI18n();
  return {
    title: t("libraryPage.title"),
    description: "فایل‌های صوتی، PDF، ویدیو و کاربرگ برای تمرین داخل و بیرون از کلاس؛ منابع کلاس‌ها با ورود باز می‌شوند.",
    alternates: { canonical: "/library" },
  };
}

export default async function LibraryPage() {
  const { t } = await getI18n();
  return (
    <PublicShell active="library">
      <section className="border-b border-(--line) bg-(--card) pt-7 pb-[22px] sm:pt-12 sm:pb-8">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-4">
          <Crumbs items={[[t("crumbs.home"), "/"], [t("libraryPage.crumb")]]} />
          <div className="flex flex-col gap-2">
            <h1 className="h1">{t("libraryPage.h1")}</h1>
            <p className="lead">{t("libraryPage.lead")}</p>
          </div>
        </div>
      </section>
      <LibraryClient />
    </PublicShell>
  );
}
