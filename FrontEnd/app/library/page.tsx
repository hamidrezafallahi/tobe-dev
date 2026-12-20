import { publicMetadata } from "@lib/seo";
import type { Metadata } from "next";

import PublicShell from "@components/shell/PublicShell";
import { JsonLd } from "@components/site/blocks";
import { Crumbs } from "@components/ui/kit";
import { siteBaseUrl } from "@lib/api";
import { getI18n } from "@lib/i18n/server";
import { serverGet } from "@lib/serverApi";
import type { LibraryCatalogItem } from "@models/redesign";

import LibraryClient from "./LibraryClient";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getI18n();
  return publicMetadata("/library", {
    title: t("libraryPage.title"),
    description: "فایل‌های صوتی، PDF، ویدیو و کاربرگ برای تمرین داخل و بیرون از کلاس؛ منابع کلاس‌ها با ورود باز می‌شوند.",
    alternates: { canonical: "/library" },
  });
}

export default async function LibraryPage() {
  const { t } = await getI18n();
  const catalog = (await serverGet<LibraryCatalogItem[]>("Library/catalog", 0)) ?? [];
  const publicItems = catalog.filter((item) => item.isPublic);
  return (
    <PublicShell active="library">
      <JsonLd
        data={{
          "@context": "https://schema.org",
          "@type": "CollectionPage",
          name: t("libraryPage.h1"),
          url: `${siteBaseUrl}/library`,
          hasPart: publicItems.map((item) => ({ "@type": "CreativeWork", name: item.title, description: item.description ?? undefined })),
        }}
      />
      {publicItems.length ? (
        <ul className="sr-only">
          {publicItems.map((item) => (
            <li key={item.id}>{item.title}</li>
          ))}
        </ul>
      ) : null}
      <section className="border-b border-(--line) bg-(--card) pt-7 pb-[22px] sm:pt-12 sm:pb-8">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-4">
          <Crumbs items={[[t("crumbs.home"), "/"], [t("libraryPage.crumb")]]} />
          <div className="flex flex-col gap-2">
            <h1 className="h1">{t("libraryPage.h1")}</h1>
            <p className="lead">{t("libraryPage.lead")}</p>
          </div>
        </div>
      </section>
      <LibraryClient initial={catalog} />
    </PublicShell>
  );
}
