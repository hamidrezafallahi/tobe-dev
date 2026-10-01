"use client";

import Link from "next/link";
import { FormEvent, useEffect, useState } from "react";

import Badge from "@components/atoms/Badge";
import Button from "@components/atoms/Button";
import RatingInput from "@components/atoms/RatingInput";
import RatingStars from "@components/atoms/RatingStars";
import { useI18n } from "@lib/i18n/useI18n";
import { apiErrorOf, formatDate, formatNumber, reviewStatusKey } from "@lib/publicSite";
import type { PublicReview, RatingSummary, ReviewEligibility } from "@models/index";
import { useCUDDataMutation, useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

/**
 * Approved reviews + rating summary, and (for logged-in learners) the review form.
 * `teacherProfileId` set → teacher reviews; omitted → institute reviews.
 */
export default function ReviewSection({
  title,
  summary,
  reviews,
  teacherProfileId,
  showForm = true,
}: {
  title: string;
  summary: RatingSummary;
  reviews: PublicReview[];
  teacherProfileId?: number;
  /** false → read-only list (e.g. home page teaser). */
  showForm?: boolean;
}) {
  const { t, locale } = useI18n();
  const avgLabel = t("site.ratingOf", { avg: formatNumber(summary.average, locale) });

  return (
    <section aria-labelledby="reviews-heading" className="flex flex-col gap-5">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <h2
          id="reviews-heading"
          className="font-[family-name:var(--font-display)] text-2xl font-bold text-[var(--color-navy)]"
        >
          {title}
        </h2>
        {summary.count > 0 ? (
          <div className="flex items-center gap-2 text-sm text-[var(--color-ink-muted)]">
            <RatingStars value={summary.average} label={avgLabel} />
            <span className="font-semibold text-[var(--color-ink)]">
              {formatNumber(summary.average, locale)}
            </span>
            <span>({t("site.ratingCount", { count: formatNumber(summary.count, locale) })})</span>
          </div>
        ) : null}
      </div>

      {reviews.length === 0 ? (
        <p className="rounded-xl border border-dashed border-[var(--color-border)] bg-white p-4 text-sm text-[var(--color-ink-muted)]">
          {t("site.noReviews")}
        </p>
      ) : (
        <ul className="grid gap-3 md:grid-cols-2">
          {reviews.map((review) => (
            <li
              key={review.id}
              className="flex min-w-0 flex-col gap-2 rounded-xl border border-[var(--color-border)] bg-white p-4"
            >
              <div className="flex flex-wrap items-center justify-between gap-2">
                <span className="font-medium text-[var(--color-ink)]">{review.authorName}</span>
                <RatingStars
                  value={review.rating}
                  label={t("site.stars", { count: review.rating })}
                  size="sm"
                />
              </div>
              <p className="whitespace-pre-line break-words text-sm text-[var(--color-ink)]">
                {review.comment}
              </p>
              <time dateTime={review.createdAt} className="text-xs text-[var(--color-ink-muted)]">
                {formatDate(review.createdAt, locale)}
              </time>
            </li>
          ))}
        </ul>
      )}

      {showForm ? <ReviewForm teacherProfileId={teacherProfileId} /> : null}
    </section>
  );
}

function ReviewForm({ teacherProfileId }: { teacherProfileId?: number }) {
  const { t } = useI18n();
  const { isAuthenticated, role } = useAppSelector((s) => s.auth);
  const isStudent = isAuthenticated && role === "Student";

  const eligibilityUrl =
    teacherProfileId != null
      ? `Reviews/eligibility?teacherProfileId=${teacherProfileId}`
      : "Reviews/eligibility";
  const { data, isLoading, refetch } = useGetData<ReviewEligibility>({
    url: eligibilityUrl,
    id: `review-eligibility-${teacherProfileId ?? "institute"}`,
    skip: !isStudent,
  });
  const eligibility = data?.isSuccess ? data.data : undefined;
  const existing = eligibility?.existing ?? null;

  const [cud, { isLoading: saving }] = useCUDDataMutation();
  const [rating, setRating] = useState(5);
  const [comment, setComment] = useState("");
  const [message, setMessage] = useState<{ ok: boolean; text: string } | null>(null);

  useEffect(() => {
    if (existing) {
      setRating(existing.rating);
      setComment(existing.comment);
    }
  }, [existing]);

  if (!isAuthenticated) {
    return (
      <p className="rounded-xl bg-[var(--color-teal-soft)]/50 p-4 text-sm text-[var(--color-ink)]">
        <Link href="/login" className="font-medium text-[var(--color-teal-dark)] underline">
          {t("site.reviewLogin")}
        </Link>
      </p>
    );
  }

  if (!isStudent) {
    return <p className="text-sm text-[var(--color-ink-muted)]">{t("site.reviewOnlyStudents")}</p>;
  }

  if (isLoading) {
    return <p className="text-sm text-[var(--color-ink-muted)]">{t("site.loading")}</p>;
  }

  if (!eligibility?.canReview) {
    return (
      <p className="rounded-xl border border-[var(--color-border)] bg-white p-4 text-sm text-[var(--color-ink-muted)]">
        {teacherProfileId != null ? t("site.reviewNotAllowed") : t("site.reviewOnlyStudents")}
      </p>
    );
  }

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    setMessage(null);
    if (comment.trim().length < 5) {
      setMessage({ ok: false, text: t("site.commentPlaceholder") });
      return;
    }
    const result = await cud({
      url: "Reviews",
      method: "POST",
      body: { teacherProfileId: teacherProfileId ?? null, rating, comment: comment.trim() },
      id: `review-eligibility-${teacherProfileId ?? "institute"}`,
    });
    const error = apiErrorOf(result);
    if (!error) {
      setMessage({ ok: true, text: t("site.reviewSent") });
      await refetch();
    } else {
      setMessage({
        ok: false,
        text: error.status === 429 ? t("site.tooMany") : error.message || t("site.submitError"),
      });
    }
  }

  const statusTone =
    existing?.status === "Approved" ? "teal" : existing?.status === "Rejected" ? "danger" : "amber";

  return (
    <form
      onSubmit={onSubmit}
      className="flex flex-col gap-4 rounded-2xl border border-[var(--color-border)] bg-white p-5"
      aria-labelledby="review-form-title"
    >
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h3 id="review-form-title" className="font-semibold text-[var(--color-navy)]">
          {existing ? t("site.editReview") : t("site.writeReview")}
        </h3>
        {existing ? (
          <span className="flex items-center gap-2 text-xs text-[var(--color-ink-muted)]">
            {t("site.yourReviewStatus")}:
            <Badge tone={statusTone}>{t(reviewStatusKey(existing.status))}</Badge>
          </span>
        ) : null}
      </div>

      <RatingInput
        value={rating}
        onChange={setRating}
        legend={t("site.yourRating")}
        starLabel={(count) => t("site.stars", { count })}
      />

      <label className="flex flex-col gap-1.5 text-sm">
        <span className="font-medium text-[var(--color-ink)]">{t("site.yourComment")}</span>
        <textarea
          value={comment}
          onChange={(e) => setComment(e.target.value)}
          rows={4}
          maxLength={2000}
          required
          minLength={5}
          placeholder={t("site.commentPlaceholder")}
          className="w-full rounded-lg border border-[var(--color-border)] bg-white px-3 py-2 text-[var(--color-ink)] outline-none transition focus:border-[var(--color-teal)] focus:ring-2 focus:ring-[var(--color-teal)]/20"
        />
      </label>

      {message ? (
        <p
          role={message.ok ? "status" : "alert"}
          className={message.ok ? "text-sm text-[var(--color-teal-dark)]" : "text-sm text-[var(--color-danger)]"}
        >
          {message.text}
        </p>
      ) : null}

      <div>
        <Button type="submit" disabled={saving}>
          {saving ? t("site.submitting") : t("site.submitReview")}
        </Button>
      </div>
    </form>
  );
}
