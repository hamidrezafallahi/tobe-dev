import type { MetadataRoute } from "next";

import { siteBaseUrl } from "@lib/api";
import { serverGet } from "@lib/serverApi";
import type { ProgramCard } from "@lib/programPublic";
import { legacyRedirectMap, finalLegacyMode } from "@lib/legacyCourseRedirects";
import { articleHref, type ArticleSummary } from "@models/articles";
import type { PublicCourseCard, PublicTeacherCard } from "@models/index";
import type { GrammarListItem } from "@models/redesign";

/** Catalog publication and reviewed redirects must be evaluated against the current public API. */
export const dynamic = "force-dynamic";

const STATIC: Array<[path: string, priority: number, freq: MetadataRoute.Sitemap[number]["changeFrequency"]]> = [
  ["/", 1, "weekly"],
  ["/programs", 0.9, "weekly"],
  ["/courses", 0.7, "weekly"],
  ["/schedule", 0.8, "weekly"],
  ["/placement-request", 0.8, "monthly"],
  ["/grammar", 0.9, "weekly"],
  ["/vocabulary", 0.8, "weekly"],
  ["/vocabulary/practice", 0.7, "monthly"],
  ["/articles", 0.8, "weekly"],
  ["/teachers", 0.7, "monthly"],
  ["/about", 0.5, "yearly"],
  ["/faq", 0.5, "monthly"],
  ["/contact", 0.5, "yearly"],
  ["/library", 0.4, "monthly"],
];

const date = (v?: string | null) => (v ? new Date(v) : undefined);

export default async function sitemap(): Promise<MetadataRoute.Sitemap> {
  const [grammar, articles, courses, teachers, programs] = await Promise.all([
    serverGet<GrammarListItem[]>("Grammar"),
    serverGet<ArticleSummary[]>("Articles"),
    serverGet<PublicCourseCard[]>("PublicCourses",0),
    serverGet<PublicTeacherCard[]>("Teachers",0),
    serverGet<ProgramCard[]>("PublicPrograms",0),
  ]);

  // On catalog outage return an error rather than publishing a deceptively empty sitemap.
  if(courses===null||programs===null)throw new Error("Public catalog unavailable for sitemap.");
  const redirected=await legacyRedirectMap(courses,programs);
  return [
    ...STATIC.filter(([path]) => !finalLegacyMode() || path !== "/courses").map(([path, priority, changeFrequency]) => ({ url: `${siteBaseUrl}${path === "/" ? "" : path}`, priority, changeFrequency })),
    ...(grammar ?? []).map((l) => ({ url: `${siteBaseUrl}/grammar/${l.slug}`, priority: 0.8, changeFrequency: "monthly" as const })),
    ...(articles ?? []).map((a) => ({
      url: `${siteBaseUrl}${articleHref(a.slug)}`,
      lastModified: date(a.updatedAt ?? a.publishedAt ?? a.createdAt),
      priority: 0.7,
      ...(a.thumbnailFile
        ? { images: [a.thumbnailFile.startsWith("/") ? `${siteBaseUrl}${a.thumbnailFile}` : a.thumbnailFile] }
        : {}),
      changeFrequency: "monthly" as const,
    })),
    ...programs.map(p=>({url:`${siteBaseUrl}/programs/${p.id}`,priority:0.8,changeFrequency:"weekly" as const})),
    ...courses.filter(c=>!redirected.has(c.id)).map((c) => ({ url: `${siteBaseUrl}/courses/${c.id}`, priority: 0.8, changeFrequency: "weekly" as const })),
    ...(teachers ?? []).map((t) => ({ url: `${siteBaseUrl}/teachers/${t.id}`, priority: 0.5, changeFrequency: "monthly" as const })),
  ];
}
