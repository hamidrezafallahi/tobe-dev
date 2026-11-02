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
      <section className="phead">
        <div className="wrap col gap-m">
          <Crumbs items={[[t("crumbs.home"), "/"], [t("libraryPage.crumb")]]} />
          <div className="col gap-s">
            <h1 className="h1">{t("libraryPage.h1")}</h1>
            <p className="lead">{t("libraryPage.lead")}</p>
          </div>
        </div>
      </section>
      <LibraryClient />
    </PublicShell>
  );
}
