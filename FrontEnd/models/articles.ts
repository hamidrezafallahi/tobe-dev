/** Field names follow luca-dev's IBlog (BackEnd/Application/Features/Articles/ArticleFeature.cs). */

export interface ArticleTag {
  id: number;
  name: string;
  slug: string;
}

/** Mirrors ArticleSummaryDto. */
export interface ArticleSummary {
  id: number;
  titleFa: string;
  titleEn: string;
  slug: string;
  /** Excerpt, or the intro cut to 160 characters. */
  excerptFa: string;
  excerptEn: string;
  thumbnailFile?: string | null;
  authorId?: number | null;
  authorName?: string | null;
  blogTags: ArticleTag[];
  isPublished: boolean;
  publishedAt?: string | null;
  createdAt: string;
  updatedAt?: string | null;
  readMinutes: number;
}

/** Mirrors ArticleDto. Bodies (intro / content / conclusion) are Markdown. */
export interface Article {
  id: number;
  titleFa: string;
  introFa: string;
  contentFa: string;
  conclusionFa: string;
  excerptFa?: string | null;
  metaDescriptionFa?: string | null;
  metaKeywordsFa?: string | null;
  titleEn: string;
  introEn: string;
  contentEn: string;
  conclusionEn: string;
  excerptEn?: string | null;
  metaDescriptionEn?: string | null;
  metaKeywordsEn?: string | null;
  slug: string;
  thumbnailFile?: string | null;
  authorId?: number | null;
  authorName?: string | null;
  blogTags: ArticleTag[];
  isPublished: boolean;
  publishedAt?: string | null;
  createdAt: string;
  updatedAt?: string | null;
  readMinutes: number;
}

/** Body of POST/PUT /api/Articles. */
export interface ArticleInput {
  titleFa: string;
  introFa: string;
  contentFa: string;
  conclusionFa: string;
  excerptFa: string;
  metaDescriptionFa: string;
  metaKeywordsFa: string;
  titleEn: string;
  introEn: string;
  contentEn: string;
  conclusionEn: string;
  excerptEn: string;
  metaDescriptionEn: string;
  metaKeywordsEn: string;
  slug: string;
  thumbnailFile: string;
  authorId: number | null;
  tags: string[];
  isPublished: boolean;
}

/** A user that can be picked as author (GET Articles/admin/authors). */
export interface ArticleAuthorOption {
  id: number;
  fullName: string;
  role: string;
}

/** Column limits of the Articles table (same as luca-dev's Blogs). */
export const ARTICLE_LIMITS = {
  title: 200,
  intro: 1000,
  conclusion: 2000,
  excerpt: 160,
  metaDescription: 160,
  metaKeywords: 250,
  slug: 200,
  thumbnail: 500,
  tags: 15,
} as const;

export const splitKeywords = (value?: string | null) =>
  (value ?? "").split(/[,،]/).map((t) => t.trim()).filter(Boolean);

/** Picks the visitor's language and falls back to the other one (luca-dev's pickLocalized). */
export const pickLocalized = (locale: string, fa?: string | null, en?: string | null) =>
  (locale === "en" ? en?.trim() || fa : fa?.trim() || en) ?? "";

/** Public path of an article; Persian slugs are percent-encoded. */
export const articleHref = (slug: string) => `/articles/${encodeURIComponent(slug)}`;
