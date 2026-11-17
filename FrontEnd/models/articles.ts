/** Mirrors ArticleSummaryDto (BackEnd/Application/Features/Articles/ArticleFeature.cs). */
export interface ArticleSummary {
  id: number;
  title: string;
  slug: string;
  summary: string;
  coverImageUrl?: string | null;
  authorName?: string | null;
  tags?: string | null;
  isPublished: boolean;
  publishedAt?: string | null;
  updatedAt?: string | null;
  readMinutes: number;
}

/** Mirrors ArticleDto. */
export interface Article extends ArticleSummary {
  contentMd: string;
  metaDescription?: string | null;
  createdAt: string;
}

/** Body of POST/PUT /api/Articles. */
export interface ArticleInput {
  title: string;
  slug: string;
  summary: string;
  contentMd: string;
  metaDescription: string;
  coverImageUrl: string;
  authorName: string;
  tags: string;
  isPublished: boolean;
}

export const articleTags = (tags?: string | null) =>
  (tags ?? "").split(/[,،]/).map((t) => t.trim()).filter(Boolean);

/** Public path of an article; Persian slugs are percent-encoded. */
export const articleHref = (slug: string) => `/articles/${encodeURIComponent(slug)}`;
