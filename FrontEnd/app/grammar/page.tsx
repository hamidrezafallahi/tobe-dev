"use client";

import Link from "next/link";

import Badge from "@components/atoms/Badge";
import PublicLayout from "@components/templates/PublicLayout";
import { useI18n } from "@lib/i18n/useI18n";
import type { GrammarItem } from "@models/index";
import { useGetData } from "@services/apiService";

const fallback: GrammarItem[] = [
  {
    id: "1",
    slug: "present-perfect",
    title: "Present Perfect",
    summary: "کاربرد have/has + past participle",
    level: "B1",
  },
  {
    id: "2",
    slug: "conditionals",
    title: "شرطی‌ها",
    summary: "Zero تا Third Conditional",
    level: "B2",
  },
];

export default function GrammarListPage() {
  const { t } = useI18n();
  const { data, isError } = useGetData<GrammarItem[]>({ url: "Grammar" });
  const items =
    Array.isArray(data?.data) && data.data.length > 0 ? data.data : fallback;

  return (
    <PublicLayout>
      <div className="mx-auto max-w-6xl px-4 py-10">
        <h1 className="mb-2 font-[family-name:var(--font-display)] text-3xl font-bold text-[var(--color-navy)]">
          {t("public.grammarTitle")}
        </h1>
        <p className="mb-6 text-sm text-[var(--color-ink-muted)]">
          {t("public.grammarSub")}
          {isError ? ` · ${t("public.grammarSample")}` : ""}
        </p>
        <div className="grid gap-4 md:grid-cols-2">
          {items.map((item) => (
            <Link
              key={item.id}
              href={`/grammar/${item.slug}`}
              className="rounded-2xl border border-[var(--color-border)] bg-white p-5 transition hover:border-[var(--color-teal)]"
            >
              <div className="mb-2 flex items-center justify-between gap-2">
                <h2 className="font-semibold text-[var(--color-ink)]">
                  {item.title}
                </h2>
                {item.level ? <Badge>{item.level}</Badge> : null}
              </div>
              <p className="text-sm text-[var(--color-ink-muted)]">
                {item.summary}
              </p>
            </Link>
          ))}
        </div>
      </div>
    </PublicLayout>
  );
}
