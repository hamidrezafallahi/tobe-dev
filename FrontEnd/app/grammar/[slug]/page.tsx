"use client";

import { use } from "react";

import Button from "@components/atoms/Button";
import PublicLayout from "@components/templates/PublicLayout";
import type { GrammarItem } from "@models/index";
import { renderGrammarMarkdown } from "@lib/markdown";
import { useGetData } from "@services/apiService";

export default function GrammarDetailPage({
  params,
}: {
  params: Promise<{ slug: string }>;
}) {
  const { slug } = use(params);
  const { data, isError } = useGetData<GrammarItem>({
    url: `Grammar/${slug}`,
    id: slug,
  });

  const item: GrammarItem =
    data?.data && typeof data.data === "object"
      ? (data.data as GrammarItem)
      : {
          id: slug,
          slug,
          title: slug.replace(/-/g, " "),
          summary: "جزئیات درس پس از اتصال API نمایش داده می‌شود.",
          level: "—",
          pdfUrl: undefined,
          contentHtml:
            "<p>این صفحه برای نمایش محتوای گرامر و دانلود PDF آماده است.</p>",
        };

  return (
    <PublicLayout>
      <article className="mx-auto max-w-3xl px-4 py-10">
        <h1 className="mb-2 font-[family-name:var(--font-display)] text-3xl font-bold text-[var(--color-navy)]">
          {item.title}
        </h1>
        <p className="mb-6 text-sm text-[var(--color-ink-muted)]">
          سطح {item.level}
          {isError ? " · داده نمونه" : ""}
        </p>
        <div
          className="prose prose-slate mb-6 max-w-none text-[var(--color-ink)]"
          dangerouslySetInnerHTML={{
            __html:
              item.contentHtml ||
              renderGrammarMarkdown(item.contentMd || "") ||
              `<p>${item.summary || ""}</p>`,
          }}
        />
        {item.pdfUrl ? (
          <a href={item.pdfUrl} target="_blank" rel="noreferrer">
            <Button>دانلود PDF</Button>
          </a>
        ) : (
          <Button disabled>PDF به‌زودی</Button>
        )}
      </article>
    </PublicLayout>
  );
}
