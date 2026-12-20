import { getPublishedFaqs } from "@lib/siteSettings";
import { decodedSeoPath, resolveSeoSetting, type SeoSetting } from "@lib/seoPolicy";
import type { MetadataRoute } from "next";

import { siteBaseUrl } from "@lib/api";
import { serverGet } from "@lib/serverApi";
import { articleHref, type ArticleSummary } from "@models/articles";
import type { PublicCourseCard, PublicTeacherCard } from "@models/index";
import type { VocabularyList } from "@models/redesign";
import type { GrammarListItem } from "@models/redesign";

/** Catalog publication and reviewed redirects must be evaluated against the current public API. */
export const dynamic = "force-dynamic";

const STATIC: Array<[path: string, priority: number, freq: MetadataRoute.Sitemap[number]["changeFrequency"]]> = [
  ["/", 1, "weekly"],
  ["/courses", 0.7, "weekly"],
  ["/schedule", 0.8, "weekly"],
  ["/placement-request", 0.8, "monthly"],
  ["/grammar", 0.9, "weekly"],
  ["/vocabulary", 0.8, "weekly"],
  ["/articles", 0.8, "weekly"],
  ["/teachers", 0.7, "monthly"],
  ["/about", 0.5, "yearly"],
  ["/faq", 0.5, "monthly"],
  ["/contact", 0.5, "yearly"],
  ["/library", 0.4, "monthly"],
  ["/developers/mcp", 0.4, "monthly"],
];

type Modified = { lastModified?: string | null; updatedAt?: string | null; createdAt?: string | null };
type PublicRow = { isPublished?: boolean; isActive?: boolean; isDeleted?: boolean };
type Policy = SeoSetting & { updatedAtUtc?: string | null };

// EF's legacy PostgreSQL timestamps are UTC even when serialized without a zone.
function date(value?: string | null): string | undefined {
  if (!value) return undefined;
  const text = value.trim();
  const parsed = new Date(text.includes("T") && !/(Z|[+-]\d{2}:?\d{2})$/i.test(text) ? `${text}Z` : text);
  return Number.isNaN(parsed.getTime()) || parsed.getUTCFullYear() < 1 ? undefined : parsed.toISOString();
}
const modified = (row: Modified) => date(row.lastModified ?? row.updatedAt ?? row.createdAt);
const latest = (values: Array<string | undefined>) => values.filter((x): x is string => !!x).sort().at(-1);
const published = (row: PublicRow) => row.isPublished !== false && row.isActive !== false && row.isDeleted !== true;
function images(value?: string | null): string[] | undefined {
  if (!value || !(value.startsWith("/") || /^https?:\/\//i.test(value))) return undefined;
  try {
    const url = new URL(value, `${siteBaseUrl}/`);
    // The pinned Next metadata serializer interpolates image URLs without XML escaping.
    return ["http:", "https:"].includes(url.protocol) && !url.username && !url.password ? [url.href.replace(/&/g, "&amp;")] : undefined;
  } catch { return undefined; }
}

export default async function sitemap(): Promise<MetadataRoute.Sitemap> {
  // No fetch cache: publication, deletions and SEO policy changes are visible on the next request.
  const [grammar, articles, courses, teachers, settings, faqs, vocabulary] = await Promise.all([
    serverGet<Array<GrammarListItem & Modified & PublicRow>>("Grammar", 0),
    serverGet<Array<ArticleSummary & PublicRow>>("Articles", 0),
    serverGet<Array<PublicCourseCard & Modified & PublicRow>>("PublicCourses", 0),
    serverGet<Array<PublicTeacherCard & Modified & PublicRow>>("Teachers", 0),
    serverGet<Policy[]>("SeoSettings/sitemap", 0, []),
    getPublishedFaqs(undefined, { revalidate: 0, strict: true }),
    serverGet<VocabularyList & Modified>("Vocabulary?languageId=1&page=1&pageSize=1", 0),
  ]);
  // An upstream failure must not masquerade as an empty successful inventory.
  if (grammar === null || articles === null || courses === null || teachers === null || settings === null || vocabulary === null)
    throw new Error("Public SEO inventory unavailable for sitemap.");

  const lessons = grammar.filter(published);
  const posts = articles.filter(published);
  const catalog = courses.filter(published);
  const people = teachers.filter(published);
  const coursesModified = latest(catalog.map(modified));
  const teachersModified = latest(people.map(modified));
  const articlesModified = latest(posts.map(a => date(a.updatedAt ?? a.publishedAt ?? a.createdAt)));
  const grammarModified = latest(lessons.map(modified));
  const faqModified = latest((faqs as Array<Modified>).map(modified));
  const collectionDates: Record<string, string | undefined> = {
    "/courses": coursesModified, "/teachers": teachersModified, "/articles": articlesModified,
    "/grammar": grammarModified, "/vocabulary": modified(vocabulary), "/faq": faqModified,
    "/schedule": latest([coursesModified, teachersModified]),
    "/": latest([coursesModified, teachersModified, articlesModified, grammarModified, faqModified]),
  };
  const entries: MetadataRoute.Sitemap = [
    ...STATIC.map(([path, priority, changeFrequency]) => ({
      url: `${siteBaseUrl}${path === "/" ? "" : path}`, priority, changeFrequency, lastModified: collectionDates[path],
    })),
    ...lessons.filter(l => typeof l.slug === "string" && /^[a-z0-9-]{1,220}$/.test(l.slug)).map(l => ({
      url: `${siteBaseUrl}/grammar/${encodeURIComponent(l.slug)}`, lastModified: modified(l), priority: 0.8, changeFrequency: "monthly" as const,
    })),
    ...posts.filter(a => typeof a.slug === "string" && /^[a-z0-9؀-ۿ-]{1,200}$/.test(a.slug)).map(a => ({
      url: `${siteBaseUrl}${articleHref(a.slug)}`, lastModified: date(a.updatedAt ?? a.publishedAt ?? a.createdAt),
      images: images(a.thumbnailFile), priority: 0.7, changeFrequency: "monthly" as const,
    })),
    ...catalog.filter(c => Number.isSafeInteger(c.id) && c.id > 0).map(c => ({
      url: `${siteBaseUrl}/courses/${c.id}`, lastModified: modified(c), priority: 0.8, changeFrequency: "weekly" as const,
    })),
    ...people.filter(t => Number.isSafeInteger(t.id) && t.id > 0).map(t => ({
      url: `${siteBaseUrl}/teachers/${t.id}`, lastModified: modified(t), images: images(t.photoUrl), priority: 0.5, changeFrequency: "monthly" as const,
    })),
  ];
  const unique = new Map<string, MetadataRoute.Sitemap[number]>();
  for (const entry of entries) {
    const url = new URL(entry.url);
    const path = decodedSeoPath(url.pathname);
    if (url.origin !== new URL(siteBaseUrl).origin || url.search || url.hash || path === "/faq" && !faqs.length) continue;
    const rule = resolveSeoSetting(path, settings) as Policy | undefined;
    if (rule && (!rule.robotsIndex || rule.canonicalPath && decodedSeoPath(rule.canonicalPath) !== path)) continue;
    entry.lastModified = latest([typeof entry.lastModified === "string" ? entry.lastModified : undefined, date(rule?.updatedAtUtc)]);
    const previous = unique.get(url.href);
    if (previous) {
      entry.lastModified = latest([previous.lastModified as string | undefined, entry.lastModified as string | undefined]);
      entry.images = [...new Set([...(previous.images ?? []), ...(entry.images ?? [])])];
    }
    unique.set(url.href, entry);
  }
  // Cookie-selected English is not a distinct URL: no hreflang alternates are fabricated.
  return [...unique.values()];
}
