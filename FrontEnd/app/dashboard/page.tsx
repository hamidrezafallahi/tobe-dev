"use client";

import Link from "next/link";
import { FormEvent, useState } from "react";

import Badge from "@components/atoms/Badge";
import Button from "@components/atoms/Button";
import DashboardLayout from "@components/templates/DashboardLayout";
import type {
  ClassAnnouncementItem,
  ClassItem,
  StudentProgress,
  WaitlistEntryItem,
} from "@models/index";
import { formatDateFa, hasDirectorAccess, hasStaffAccess } from "@lib/utils";
import { useCUDDataMutation, useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

type MyClassApi = {
  id: number;
  title: string;
  level?: string;
  teacherName?: string;
  enrollmentCount?: number;
  isLive?: boolean;
  sessionId?: number | null;
  termId?: number;
  termName?: string;
};

function toClassItem(c: MyClassApi): ClassItem {
  return {
    id: String(c.id),
    title: c.title,
    level: c.level,
    teacherName: c.teacherName,
    studentCount: c.enrollmentCount,
    isLive: Boolean(c.isLive),
    sessionId: c.sessionId != null ? String(c.sessionId) : undefined,
    termName: c.termName,
    termId: c.termId,
  };
}

function extractError(err: unknown): string {
  if (err && typeof err === "object" && "data" in err) {
    const data = (err as { data?: { error?: string } }).data;
    if (data?.error) return data.error;
  }
  return "ارسال اعلان ناموفق بود.";
}

export default function DashboardPage() {
  const role = useAppSelector((s) => s.auth.role);
  const canAnnounce = role === "Teacher" || hasStaffAccess(role);
  const { data, isLoading, isError } = useGetData<MyClassApi[]>({
    url: "Classes/mine",
  });
  const { data: announceData, refetch: refetchAnnouncements } = useGetData<
    ClassAnnouncementItem[]
  >({
    url: "Announcements/mine",
  });
  const { data: waitlistData, refetch: refetchWaitlist } = useGetData<
    WaitlistEntryItem[]
  >({
    url: "Waitlist/mine",
    id: "mine",
    skip: role !== "Student",
  });
  const { data: progressData } = useGetData<StudentProgress[]>({
    url: "Progress/mine",
    id: "progress-mine",
    skip: role !== "Student",
  });
  const [cud] = useCUDDataMutation();
  const classes = Array.isArray(data?.data) ? data.data.map(toClassItem) : [];
  const announcements = Array.isArray(announceData?.data)
    ? announceData.data
    : [];
  const waitlistOffers = Array.isArray(waitlistData?.data)
    ? waitlistData.data.filter((w) => w.status === "Offered")
    : [];
  const progressByClass = new Map(
    (Array.isArray(progressData?.data) ? progressData.data : []).map((p) => [
      String(p.classId),
      p,
    ])
  );

  function pct(value: number | null | undefined) {
    return value == null ? "—" : `${value}%`;
  }

  const [classId, setClassId] = useState("");
  const [body, setBody] = useState("");
  const [message, setMessage] = useState("");
  const [busy, setBusy] = useState(false);

  async function acceptWaitlist(id: number) {
    setMessage("");
    setBusy(true);
    try {
      const res = await cud({
        url: `Waitlist/${id}/accept`,
        method: "POST",
      }).unwrap();
      if (res.isSuccess) {
        setMessage("ثبت‌نام از صف پذیرفته شد.");
        await refetchWaitlist();
        return;
      }
      setMessage(res.error || "پذیرش پیشنهاد ناموفق بود.");
    } catch (err) {
      setMessage(extractError(err));
    } finally {
      setBusy(false);
    }
  }

  async function publish(e: FormEvent) {
    e.preventDefault();
    if (!canAnnounce) return;
    setMessage("");
    setBusy(true);
    try {
      const res = await cud({
        url: "Announcements",
        method: "POST",
        body: { classId: Number(classId), body },
      }).unwrap();
      if (res.isSuccess) {
        setBody("");
        setMessage("اعلان منتشر شد.");
        await refetchAnnouncements();
        return;
      }
      setMessage(res.error || "ارسال اعلان ناموفق بود.");
    } catch (err) {
      setMessage(extractError(err));
    } finally {
      setBusy(false);
    }
  }

  return (
    <DashboardLayout title="داشبورد">
      <p className="mb-4 text-sm text-[var(--color-ink-muted)]">
        نقش فعلی: <Badge tone="navy">{role || "Guest"}</Badge>
      </p>

      {hasStaffAccess(role) ? (
        <div className="mb-6 grid grid-cols-1 gap-2 sm:grid-cols-2 md:grid-cols-3">
          {[
            { href: "/dashboard/users", label: "مدیریت کاربران" },
            { href: "/dashboard/classes", label: "مدیریت کلاس‌ها" },
            { href: "/dashboard/library", label: "آپلود کتابخانه" },
            { href: "/dashboard/fees", label: "شهریه دوره/کلاس" },
            { href: "/dashboard/debtors", label: "بدهکاران و معوقه" },
            ...(hasDirectorAccess(role)
              ? [{ href: "/dashboard/revenue", label: "گزارش درآمد ترم" }]
              : []),
          ].map((item) => (
            <Link
              key={item.href}
              href={item.href}
              className="min-w-0 rounded-xl border border-[var(--color-border)] bg-white p-3 text-sm font-medium text-[var(--color-navy)] hover:border-[var(--color-teal)] sm:p-4"
            >
              {item.label}
            </Link>
          ))}
        </div>
      ) : null}

      {role === "Student" ? (
        <div className="mb-6">
          <Link
            href="/dashboard/invoices"
            className="inline-flex rounded-xl border border-[var(--color-border)] bg-white px-4 py-3 text-sm font-medium text-[var(--color-navy)] hover:border-[var(--color-teal)]"
          >
            فاکتورها و وضعیت پرداخت
          </Link>
        </div>
      ) : null}

      {role === "Student" && waitlistOffers.length > 0 ? (
        <div className="mb-8 space-y-3">
          <h2 className="font-semibold text-[var(--color-ink)]">پیشنهاد ثبت‌نام</h2>
          {waitlistOffers.map((offer) => (
            <div
              key={offer.id}
              className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[var(--color-teal)] bg-[var(--color-teal-soft)]/30 p-4"
            >
              <div>
                <p className="font-medium text-[var(--color-navy)]">
                  {offer.classTitle ?? `کلاس #${offer.classId}`}
                </p>
                <p className="text-sm text-[var(--color-ink-muted)]">
                  {offer.expiresAt
                    ? `مهلت: ${formatDateFa(offer.expiresAt)}`
                    : "مهلت محدود"}
                </p>
              </div>
              <Button
                size="sm"
                disabled={busy}
                onClick={() => void acceptWaitlist(offer.id)}
              >
                پذیرش ثبت‌نام
              </Button>
            </div>
          ))}
        </div>
      ) : null}

      <div className="mb-8 space-y-3">
        <h2 className="font-semibold text-[var(--color-ink)]">اعلان‌های کلاس</h2>
        {announcements.length === 0 ? (
          <p className="text-sm text-[var(--color-ink-muted)]">
            هنوز اعلانی برای کلاس‌های شما نیست.
          </p>
        ) : (
          announcements.map((item) => (
            <article
              key={item.id}
              className="rounded-xl border border-[var(--color-border)] bg-white p-4"
            >
              <p className="text-sm font-medium text-[var(--color-navy)]">
                {item.classTitle}
              </p>
              <p className="mt-1 whitespace-pre-wrap text-sm text-[var(--color-ink)]">
                {item.body}
              </p>
              <p className="mt-2 text-xs text-[var(--color-ink-muted)]">
                {item.authorName} · {formatDateFa(item.publishedAt)}
              </p>
            </article>
          ))
        )}
      </div>

      {canAnnounce ? (
        <form
          onSubmit={publish}
          className="mb-8 space-y-3 rounded-xl border border-[var(--color-border)] bg-white p-4"
        >
          <h2 className="font-semibold text-[var(--color-ink)]">ارسال اعلان</h2>
          <label className="block text-sm">
            <span className="mb-1 block text-[var(--color-ink-muted)]">کلاس</span>
            <select
              className="w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
              value={classId}
              onChange={(e) => setClassId(e.target.value)}
              required
            >
              <option value="">انتخاب…</option>
              {classes.map((cls) => (
                <option key={cls.id} value={cls.id}>
                  {cls.title}
                </option>
              ))}
            </select>
          </label>
          <label className="block text-sm">
            <span className="mb-1 block text-[var(--color-ink-muted)]">متن</span>
            <textarea
              className="min-h-24 w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
              value={body}
              onChange={(e) => setBody(e.target.value)}
              maxLength={2000}
              required
            />
          </label>
          {message ? (
            <p className="text-sm text-[var(--color-ink-muted)]">{message}</p>
          ) : null}
          <Button type="submit" size="sm" disabled={busy || !classId}>
            {busy ? "در حال ارسال…" : "انتشار"}
          </Button>
        </form>
      ) : null}

      <div className="space-y-3">
        <h2 className="font-semibold text-[var(--color-ink)]">کلاس‌های من</h2>
        {isLoading ? (
          <p className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
        ) : isError ? (
          <p className="text-sm text-[var(--color-danger)]">
            دریافت کلاس‌ها ناموفق بود. دوباره وارد شوید یا اتصال API را بررسی کنید.
          </p>
        ) : classes.length === 0 ? (
          <p className="text-sm text-[var(--color-ink-muted)]">
            هنوز کلاسی به این حساب متصل نیست.
          </p>
        ) : (
          classes.map((cls) => {
            const progress = progressByClass.get(cls.id);
            return (
            <div
              key={cls.id}
              className="flex flex-col gap-3 rounded-xl border border-[var(--color-border)] bg-white p-3 sm:p-4"
            >
              <div className="min-w-0">
                <div className="flex flex-wrap items-center gap-2">
                  <p className="min-w-0 break-words font-medium">{cls.title}</p>
                  {cls.isLive ? <Badge tone="teal">زنده</Badge> : null}
                </div>
                <p className="mt-1 break-words text-sm text-[var(--color-ink-muted)]">
                  {cls.level} · {cls.teacherName}
                  {cls.termName ? ` · ${cls.termName}` : ""}
                  {typeof cls.studentCount === "number"
                    ? ` · ${cls.studentCount} نفر`
                    : ""}
                </p>
                {progress ? (
                  <p className="mt-1 break-words text-sm leading-relaxed text-[var(--color-ink)]">
                    پیشرفت: حضور {pct(progress.attendancePercent)} · تکلیف{" "}
                    {progress.assignmentsCompleted}/{progress.assignmentCount} (
                    {pct(progress.homeworkPercent)}) · آزمون {progress.quizzesCompleted}/
                    {progress.quizCount} ({pct(progress.quizPercent)}) · نهایی{" "}
                    {pct(progress.finalPercent)}
                  </p>
                ) : null}
              </div>
              <div className="flex w-full flex-wrap gap-2">
                {role === "Student" ? (
                  <>
                    <Link href={`/dashboard/classes/${cls.id}/learn`} className="min-w-0 flex-1 sm:flex-none">
                      <Button size="sm" variant="outline" className="w-full">
                        مسیر یادگیری
                      </Button>
                    </Link>
                    <Link href={`/dashboard/classes/${cls.id}/assignments`} className="min-w-0 flex-1 sm:flex-none">
                      <Button size="sm" variant="outline" className="w-full">
                        تکالیف
                      </Button>
                    </Link>
                    <Link href={`/dashboard/classes/${cls.id}/quizzes`} className="min-w-0 flex-1 sm:flex-none">
                      <Button size="sm" variant="outline" className="w-full">
                        آزمون‌ها
                      </Button>
                    </Link>
                  </>
                ) : null}
                <Link href="/dashboard/calendar" className="min-w-0 flex-1 sm:flex-none">
                  <Button size="sm" variant="outline" className="w-full">
                    تقویم
                  </Button>
                </Link>
                {cls.sessionId ? (
                  <Link href={`/classroom/${cls.sessionId}`} className="min-w-0 flex-[1_1_100%] sm:flex-none">
                    <Button size="sm" className="w-full">
                      {role === "Teacher" || hasStaffAccess(role)
                        ? "ورود به کلاس"
                        : "پیوستن به جلسه"}
                    </Button>
                  </Link>
                ) : (
                  <Button size="sm" variant="outline" disabled className="w-full sm:w-auto">
                    جلسه‌ای باز نیست
                  </Button>
                )}
              </div>
            </div>
            );
          })
        )}
      </div>
    </DashboardLayout>
  );
}
