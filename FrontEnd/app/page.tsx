"use client";

import Link from "next/link";

import ReviewSection from "@components/organisms/ReviewSection";
import PublicLayout from "@components/templates/PublicLayout";
import { siteName } from "@lib/api";
import { useI18n } from "@lib/i18n/useI18n";
import type { InstituteReviews } from "@models/index";
import { useGetData } from "@services/apiService";

export default function HomePage() {
  const { t } = useI18n();
  const { data: reviewsData } = useGetData<InstituteReviews>({
    url: "Reviews/institute?take=6",
    id: "institute-reviews-home",
  });
  const instituteReviews = reviewsData?.isSuccess ? reviewsData.data : undefined;

  const cards = [
    { title: t("home.liveTitle"), body: t("home.liveBody") },
    { title: t("home.grammarTitle"), body: t("home.grammarBody") },
    { title: t("home.libraryTitle"), body: t("home.libraryBody") },
  ];

  return (
    <PublicLayout>
      <section className="hero">
        <div className="hero__glow" aria-hidden />
        <div className="hero__inner">
          <div className="hero__copy">
            <p className="hero__brand">{siteName}</p>
            <h1 className="hero__headline">{t("home.headline")}</h1>
            <p className="hero__sub">{t("home.sub")}</p>
            <div className="hero__cta">
              <Link href="/login" className="hero-btn hero-btn--primary">
                {t("home.ctaLogin")}
              </Link>
              <Link href="/schedule" className="hero-btn hero-btn--ghost">
                {t("home.ctaSchedule")}
              </Link>
              <Link href="/placement-request" className="hero-btn hero-btn--ghost">
                {t("home.ctaPlacement")}
              </Link>
              <Link href="/courses" className="hero-btn hero-btn--ghost">
                {t("home.ctaCourses")}
              </Link>
              <Link href="/verify" className="hero-btn hero-btn--ghost">
                {t("home.ctaVerify")}
              </Link>
            </div>
          </div>

          <div className="hero__visual" aria-hidden>
            <div className="hero__panel hero__panel--back" />
            <div className="hero__panel hero__panel--mid" />
            <div className="hero__panel hero__panel--front">
              <span className="hero__panel-kicker">{t("home.liveTitle")}</span>
              <p className="hero__panel-title">{t("home.liveBody")}</p>
              <span className="hero__panel-line" />
            </div>
          </div>
        </div>
      </section>

      <section className="mx-auto grid max-w-6xl gap-6 px-4 py-14 md:grid-cols-3">
        {cards.map((card) => (
          <article
            key={card.title}
            className="rounded-2xl border border-[var(--color-border)] bg-white p-5 shadow-sm"
          >
            <h2 className="mb-2 font-[family-name:var(--font-display)] text-lg font-semibold text-[var(--color-navy)]">
              {card.title}
            </h2>
            <p className="text-sm text-[var(--color-ink-muted)]">{card.body}</p>
          </article>
        ))}
      </section>

      {instituteReviews && instituteReviews.reviews.length > 0 ? (
        <div className="mx-auto max-w-6xl px-4 pb-6">
          <ReviewSection
            title={t("site.instituteReviewsTitle")}
            summary={instituteReviews.rating}
            reviews={instituteReviews.reviews}
            showForm={false}
          />
          <p className="mt-4 text-sm">
            <Link href="/about" className="font-medium text-[var(--color-teal-dark)] hover:underline">
              {t("nav.about")}
            </Link>
          </p>
        </div>
      ) : null}
    </PublicLayout>
  );
}
