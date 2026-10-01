"use client";

import Link from "next/link";

import ReviewSection from "@components/organisms/ReviewSection";
import PublicLayout from "@components/templates/PublicLayout";
import { siteName } from "@lib/api";
import { useI18n } from "@lib/i18n/useI18n";
import type { InstituteReviews } from "@models/index";
import { useGetData } from "@services/apiService";

/** About page. Institute copy is a placeholder until the final text is provided. */
export default function AboutClient() {
  const { t } = useI18n();
  const { data } = useGetData<InstituteReviews>({
    url: "Reviews/institute",
    id: "institute-reviews",
  });
  const reviews = data?.isSuccess && data.data ? data.data : { rating: { average: 0, count: 0 }, reviews: [] };
  const why = ["site.aboutWhy1", "site.aboutWhy2", "site.aboutWhy3", "site.aboutWhy4"];

  return (
    <PublicLayout>
      <div className="mx-auto flex max-w-5xl flex-col gap-10 px-4 py-10">
        <header>
          <p className="mb-1 text-sm font-medium text-[var(--color-teal-dark)]">{siteName}</p>
          <h1 className="mb-2 font-[family-name:var(--font-display)] text-3xl font-bold text-[var(--color-navy)]">
            {t("site.aboutTitle")}
          </h1>
          <p className="text-sm text-[var(--color-ink-muted)]">{t("site.aboutSub")}</p>
        </header>

        <section className="rounded-2xl border border-[var(--color-border)] bg-white p-6">
          <p className="whitespace-pre-line leading-8 text-[var(--color-ink)]">{t("site.aboutPlaceholder")}</p>
        </section>

        <div className="grid gap-6 md:grid-cols-2">
          <section className="rounded-2xl border border-[var(--color-border)] bg-white p-6">
            <h2 className="mb-2 text-xl font-semibold text-[var(--color-navy)]">{t("site.aboutMission")}</h2>
            <p className="leading-7 text-[var(--color-ink)]">{t("site.aboutMissionBody")}</p>
          </section>
          <section className="rounded-2xl border border-[var(--color-border)] bg-white p-6">
            <h2 className="mb-2 text-xl font-semibold text-[var(--color-navy)]">{t("site.aboutWhy")}</h2>
            <ul className="flex flex-col gap-2">
              {why.map((key) => (
                <li key={key} className="flex items-start gap-2 text-[var(--color-ink)]">
                  <span aria-hidden className="text-[var(--color-teal)]">✓</span>
                  <span>{t(key)}</span>
                </li>
              ))}
            </ul>
          </section>
        </div>

        <section className="flex flex-col gap-3 rounded-2xl bg-[var(--color-navy)] p-6 text-white sm:flex-row sm:items-center sm:justify-between">
          <div>
            <h2 className="mb-1 text-lg font-semibold">{t("site.aboutContact")}</h2>
            <p className="text-sm text-white/85">{t("site.aboutContactBody")}</p>
          </div>
          <Link
            href="/placement-request"
            className="inline-flex shrink-0 items-center justify-center rounded-lg bg-white px-4 py-2 text-sm font-medium text-[var(--color-navy)] transition hover:bg-[var(--color-teal-soft)]"
          >
            {t("site.ctaPlacement")}
          </Link>
        </section>

        <ReviewSection
          title={t("site.instituteReviewsTitle")}
          summary={reviews.rating}
          reviews={reviews.reviews}
        />
      </div>
    </PublicLayout>
  );
}
