import type { Metadata } from "next";
import { siteBaseUrl, siteName } from "@lib/api";
import { getLocale } from "@lib/i18n/server";
import { serverGet } from "@lib/serverApi";

import { decodedSeoPath, type SeoSetting } from "@lib/seoPolicy";
export { decodedSeoPath, resolveSeoSetting } from "@lib/seoPolicy";
export type { SeoSetting } from "@lib/seoPolicy";

/** Shared metadata assembly: page data remains the fallback when no operator override exists. */
export async function publicMetadata(path: string, defaults: Metadata): Promise<Metadata> {
  path = decodedSeoPath(path);
  const [setting, locale] = await Promise.all([
    serverGet<SeoSetting>(`SeoSettings/public?path=${encodeURIComponent(path)}`, 0), getLocale(),
  ]);
  const title = (locale === "en" ? setting?.titleEn : setting?.titleFa) || defaults.title || siteName;
  const description = (locale === "en" ? setting?.descriptionEn : setting?.descriptionFa) || defaults.description || undefined;
  const canonical = setting?.canonicalPath || path;
  const image = setting?.ogImageUrl;
  const socialTitle = typeof title === "string" ? title : undefined;
  return {
    ...defaults, title, description,
    alternates: { ...defaults.alternates, canonical },
    robots: setting ? { index: typeof defaults.robots === "object" && defaults.robots?.index === false ? false : setting.robotsIndex, follow: setting.robotsFollow } : defaults.robots,
    openGraph: { ...defaults.openGraph, title: socialTitle, description, siteName,
      url: `${siteBaseUrl}${canonical === "/" ? "" : canonical}`, locale: locale === "en" ? "en_US" : "fa_IR",
      ...(image ? { images: [image] } : {}) },
    twitter: { ...defaults.twitter, card: image ? "summary_large_image" : "summary", title: socialTitle, description,
      ...(image ? { images: [image] } : {}) },
  };
}
