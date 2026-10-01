"use client";

import { useState } from "react";

import Badge from "@components/atoms/Badge";
import Button from "@components/atoms/Button";
import RatingStars from "@components/atoms/RatingStars";
import DashboardLayout from "@components/templates/DashboardLayout";
import { formatJalaliDateTime } from "@lib/jalali";
import { apiErrorOf } from "@lib/publicSite";
import { hasStaffAccess } from "@lib/utils";
import type { ReviewAdmin, ReviewStatus } from "@models/index";
import { useCUDDataMutation, useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

const statusLabel: Record<ReviewStatus, string> = {
  Pending: "در انتظار تأیید",
  Approved: "تأیید شده",
  Rejected: "رد شده",
};

const statusTone: Record<ReviewStatus, "amber" | "teal" | "danger"> = {
  Pending: "amber",
  Approved: "teal",
  Rejected: "danger",
};

export default function ReviewsDashboardPage() {
  const role = useAppSelector((s) => s.auth.role);
  const allowed = hasStaffAccess(role);
  const [status, setStatus] = useState<"" | ReviewStatus>("Pending");

  const { data, isLoading, isError, refetch, isFetching } = useGetData<ReviewAdmin[]>({
    url: status ? `Reviews/admin?status=${status}` : "Reviews/admin",
    id: "reviews-admin",
    skip: !allowed,
  });
  const items = data?.isSuccess && Array.isArray(data.data) ? data.data : [];

  if (!allowed) {
    return (
      <DashboardLayout title="نظرات">
        <p className="text-sm text-[var(--color-danger)]">این صفحه فقط برای مدیر و کارمندان مؤسسه است.</p>
      </DashboardLayout>
    );
  }

  return (
    <DashboardLayout title="نظرات">
      <div className="mb-4 flex flex-wrap items-end justify-between gap-3">
        <div>
          <h1 className="font-[family-name:var(--font-display)] text-2xl font-bold text-[var(--color-navy)]">
            نظرات زبان‌آموزان
          </h1>
          <p className="text-sm text-[var(--color-ink-muted)]">
            نظرات درباره مؤسسه و اساتید فقط پس از تأیید در سایت نمایش داده می‌شوند. نام کامل نویسنده فقط اینجا دیده می‌شود.
          </p>
        </div>
        <div className="flex items-end gap-2">
          <label className="flex flex-col gap-1 text-sm">
            <span className="font-medium">وضعیت</span>
            <select
              value={status}
              onChange={(e) => setStatus(e.target.value as "" | ReviewStatus)}
              className="rounded-lg border border-[var(--color-border)] bg-white px-3 py-2"
            >
              <option value="Pending">{statusLabel.Pending}</option>
              <option value="Approved">{statusLabel.Approved}</option>
              <option value="Rejected">{statusLabel.Rejected}</option>
              <option value="">همه</option>
            </select>
          </label>
          <Button variant="outline" size="md" onClick={() => refetch()} disabled={isFetching}>
            به‌روزرسانی
          </Button>
        </div>
      </div>

      {isLoading ? (
        <p role="status" className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
      ) : isError ? (
        <p role="alert" className="text-sm text-[var(--color-danger)]">دریافت نظرات ناموفق بود.</p>
      ) : items.length === 0 ? (
        <p className="rounded-xl border border-dashed border-[var(--color-border)] bg-white p-6 text-center text-sm text-[var(--color-ink-muted)]">
          نظری در این وضعیت نیست.
        </p>
      ) : (
        <ul className="flex flex-col gap-3">
          {items.map((review) => (
            <ReviewRow key={review.id} review={review} />
          ))}
        </ul>
      )}
    </DashboardLayout>
  );
}

function ReviewRow({ review }: { review: ReviewAdmin }) {
  const [cud, { isLoading }] = useCUDDataMutation();
  const [note, setNote] = useState(review.moderationNote ?? "");
  const [message, setMessage] = useState<{ ok: boolean; text: string } | null>(null);

  async function moderate(action: "approve" | "reject") {
    setMessage(null);
    const result = await cud({
      url: `Reviews/${review.id}/${action}`,
      method: "POST",
      body: { note: note.trim() || null },
      id: "reviews-admin",
    });
    const error = apiErrorOf(result);
    setMessage(error ? { ok: false, text: error.message || "انجام نشد." } : { ok: true, text: "ثبت شد." });
  }

  return (
    <li className="min-w-0 rounded-xl border border-[var(--color-border)] bg-white p-4">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="min-w-0">
          <p className="font-semibold text-[var(--color-ink)]">
            {review.targetType === "Teacher" ? `استاد: ${review.teacherName ?? "—"}` : "مؤسسه"}
          </p>
          <p className="text-xs text-[var(--color-ink-muted)]">
            نویسنده: {review.authorFullName} (نمایش عمومی: {review.authorDisplayName})
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <RatingStars value={review.rating} label={`${review.rating} ستاره`} size="sm" />
          <Badge tone={statusTone[review.status]}>{statusLabel[review.status]}</Badge>
          <time dateTime={review.createdAt} className="text-xs text-[var(--color-ink-muted)]">
            {formatJalaliDateTime(review.createdAt)}
          </time>
        </div>
      </div>
      <p className="mt-3 whitespace-pre-line break-words text-sm text-[var(--color-ink)]">{review.comment}</p>
      <div className="mt-3 flex flex-wrap items-end gap-2 border-t border-[var(--color-border)] pt-3">
        <label className="flex min-w-0 flex-1 flex-col gap-1 text-xs">
          <span className="text-[var(--color-ink-muted)]">یادداشت (اختیاری؛ برای نویسنده قابل مشاهده است)</span>
          <input
            value={note}
            onChange={(e) => setNote(e.target.value)}
            maxLength={500}
            className="rounded-lg border border-[var(--color-border)] bg-white px-2 py-1.5 text-sm"
          />
        </label>
        <Button size="sm" onClick={() => moderate("approve")} disabled={isLoading || review.status === "Approved"}>
          تأیید و نمایش
        </Button>
        <Button
          size="sm"
          variant="danger"
          onClick={() => moderate("reject")}
          disabled={isLoading || review.status === "Rejected"}
        >
          رد
        </Button>
        {message ? (
          <span
            role={message.ok ? "status" : "alert"}
            className={message.ok ? "text-xs text-[var(--color-teal-dark)]" : "text-xs text-[var(--color-danger)]"}
          >
            {message.text}
          </span>
        ) : null}
      </div>
    </li>
  );
}
