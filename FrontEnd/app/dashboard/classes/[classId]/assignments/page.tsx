"use client";

import Link from "next/link";
import { FormEvent, useEffect, useState } from "react";
import { useParams } from "next/navigation";

import Button from "@components/atoms/Button";
import DashboardLayout from "@components/templates/DashboardLayout";
import type {
  AssignmentSubmissionItem,
  ClassAssignmentItem,
  ClassItem,
  MyAssignmentSubmission,
  SubmissionType,
} from "@models/index";
import {
  assignmentSubmissionFields,
  isDraftStatus,
  submissionStatusLabel,
  submissionTypeLabel,
} from "@models/index";
import { formatDateFa, hasStaffAccess } from "@lib/utils";
import { useCUDDataMutation, useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

const SUBMISSION_FILE_ACCEPT =
  ".pdf,.txt,.doc,.docx,.odt,.jpg,.jpeg,.png,.webp,.gif,.mp3,.m4a,.wav";
const MAX_SUBMISSION_FILE_BYTES = 10 * 1024 * 1024;

const submissionOptions: { value: SubmissionType; label: string }[] = [
  { value: 0, label: "فایل" },
  { value: 1, label: "متن" },
  { value: 2, label: "لینک" },
  { value: 3, label: "ترکیبی" },
];

function toLocalInputValue(iso?: string): string {
  if (!iso) {
    const d = new Date();
    d.setDate(d.getDate() + 7);
    return d.toISOString().slice(0, 16);
  }
  const d = new Date(iso);
  const pad = (n: number) => String(n).padStart(2, "0");
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
}

export default function ClassAssignmentsPage() {
  const params = useParams();
  const classId = String(params.classId ?? "");
  const role = useAppSelector((s) => s.auth.role);
  const canManage = hasStaffAccess(role) || role === "Teacher";

  const [title, setTitle] = useState("");
  const [instructions, setInstructions] = useState("");
  const [dueAt, setDueAt] = useState(() => toLocalInputValue());
  const [maxScore, setMaxScore] = useState("10");
  const [submissionType, setSubmissionType] = useState<SubmissionType>(0);
  const [allowLate, setAllowLate] = useState(false);
  const [message, setMessage] = useState("");
  const [busyId, setBusyId] = useState<number | null>(null);

  const { data: classData } = useGetData<ClassItem>({
    url: `Classes/${classId}`,
    id: classId,
    skip: !classId,
  });
  const { data: listData, refetch, isLoading } = useGetData<ClassAssignmentItem[]>({
    url: `Assignments?classId=${encodeURIComponent(classId)}`,
    id: `assignments-${classId}`,
    skip: !classId,
  });
  const [cud, { isLoading: saving }] = useCUDDataMutation();

  const cls = classData?.data;
  const assignments = Array.isArray(listData?.data) ? listData.data : [];

  async function onCreate(e: FormEvent) {
    e.preventDefault();
    setMessage("");
    const score = Number(maxScore);
    if (!title.trim() || !Number.isFinite(score) || score <= 0) {
      setMessage("عنوان و نمرهٔ معتبر وارد کنید");
      return;
    }
    const result = await cud({
      url: "Assignments",
      method: "POST",
      body: {
        classId: Number(classId),
        title: title.trim(),
        instructions: instructions.trim() || null,
        dueAtUtc: new Date(dueAt).toISOString(),
        maxScore: score,
        submissionType,
        allowLate,
        moduleId: null,
      },
      id: classId,
    });
    if ("data" in result && result.data?.isSuccess) {
      setTitle("");
      setInstructions("");
      setMaxScore("10");
      await refetch();
    } else {
      const err = "data" in result ? result.data?.error : null;
      setMessage(err || "ایجاد تکلیف ناموفق بود");
    }
  }

  async function deleteAssignment(id: number) {
    setMessage("");
    setBusyId(id);
    try {
      const result = await cud({
        url: `Assignments/${id}`,
        method: "DELETE",
        body: {},
        id: classId,
      });
      if ("data" in result && result.data?.isSuccess) {
        await refetch();
      } else {
        const err = "data" in result ? result.data?.error : null;
        setMessage(err || "حذف ناموفق بود");
      }
    } finally {
      setBusyId(null);
    }
  }

  return (
    <DashboardLayout title="تکالیف کلاس">
      <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
        <div>
          <p className="font-medium text-[var(--color-ink)]">
            {cls?.title ?? `کلاس #${classId}`}
          </p>
          <p className="text-sm text-[var(--color-ink-muted)]">
            {canManage ? "ایجاد و مدیریت تکلیف" : "لیست تکالیف و تحویل"}
          </p>
        </div>
        <Link href={canManage ? "/dashboard/classes" : "/dashboard"}>
          <Button size="sm" variant="outline">
            بازگشت
          </Button>
        </Link>
      </div>

      {canManage ? (
        <form
          onSubmit={(e) => void onCreate(e)}
          className="mb-6 space-y-3 rounded-xl border border-[var(--color-border)] bg-white p-4"
        >
          <h2 className="font-semibold text-[var(--color-ink)]">تکلیف جدید</h2>
          <label className="block text-sm">
            <span className="mb-1 block text-[var(--color-ink-muted)]">عنوان</span>
            <input
              className="w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
              value={title}
              onChange={(e) => setTitle(e.target.value)}
              required
            />
          </label>
          <label className="block text-sm">
            <span className="mb-1 block text-[var(--color-ink-muted)]">دستورالعمل</span>
            <textarea
              className="min-h-20 w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
              value={instructions}
              onChange={(e) => setInstructions(e.target.value)}
            />
          </label>
          <div className="grid gap-3 md:grid-cols-3">
            <label className="block text-sm">
              <span className="mb-1 block text-[var(--color-ink-muted)]">مهلت</span>
              <input
                type="datetime-local"
                className="w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
                value={dueAt}
                onChange={(e) => setDueAt(e.target.value)}
                required
              />
            </label>
            <label className="block text-sm">
              <span className="mb-1 block text-[var(--color-ink-muted)]">حداکثر نمره</span>
              <input
                type="number"
                min={1}
                className="w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
                value={maxScore}
                onChange={(e) => setMaxScore(e.target.value)}
                required
              />
            </label>
            <label className="block text-sm">
              <span className="mb-1 block text-[var(--color-ink-muted)]">نوع تحویل</span>
              <select
                className="w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
                value={String(submissionType)}
                onChange={(e) => setSubmissionType(Number(e.target.value) as SubmissionType)}
              >
                {submissionOptions.map((o) => (
                  <option key={String(o.value)} value={String(o.value)}>
                    {o.label}
                  </option>
                ))}
              </select>
            </label>
          </div>
          <label className="flex items-center gap-2 text-sm">
            <input
              type="checkbox"
              checked={allowLate}
              onChange={(e) => setAllowLate(e.target.checked)}
            />
            <span>تحویل با تأخیر مجاز</span>
          </label>
          <Button type="submit" disabled={saving || !title.trim()}>
            ایجاد تکلیف
          </Button>
        </form>
      ) : null}

      {message ? (
        <p className="mb-3 text-sm text-[var(--color-ink-muted)]">{message}</p>
      ) : null}

      {isLoading ? (
        <p className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
      ) : assignments.length === 0 ? (
        <p className="text-sm text-[var(--color-ink-muted)]">
          هنوز تکلیفی ثبت نشده.
        </p>
      ) : (
        <div className="space-y-3">
          {assignments.map((item) => (
            <article
              key={item.id}
              className="rounded-xl border border-[var(--color-border)] bg-white p-4"
            >
              <div className="flex flex-wrap items-start justify-between gap-3">
                <div>
                  <p className="font-medium">{item.title}</p>
                  <p className="mt-1 text-sm text-[var(--color-ink-muted)]">
                    مهلت: {formatDateFa(item.dueAtUtc)} · نمره: {item.maxScore} ·{" "}
                    {submissionTypeLabel(item.submissionType)}
                    {item.allowLate ? " · تأخیر مجاز" : ""}
                  </p>
                  {item.instructions ? (
                    <p className="mt-2 whitespace-pre-wrap text-sm text-[var(--color-ink)]">
                      {item.instructions}
                    </p>
                  ) : null}
                  {!canManage ? (
                    <StudentSubmissionPanel assignment={item} />
                  ) : null}
                </div>
                {canManage ? (
                  <div className="flex flex-wrap gap-2">
                    <Link href={`/dashboard/classes/${classId}/assignments/${item.id}/grade`}>
                      <Button size="sm" variant="outline">
                        نمره‌دهی
                      </Button>
                    </Link>
                    <Button
                      size="sm"
                      variant="danger"
                      disabled={busyId === item.id}
                      onClick={() => void deleteAssignment(item.id)}
                    >
                      حذف
                    </Button>
                  </div>
                ) : null}
              </div>
            </article>
          ))}
        </div>
      )}
    </DashboardLayout>
  );
}

function StudentSubmissionPanel({ assignment }: { assignment: ClassAssignmentItem }) {
  const [cud, { isLoading: saving }] = useCUDDataMutation();
  const [bodyText, setBodyText] = useState("");
  const [linkUrl, setLinkUrl] = useState("");
  const [file, setFile] = useState<File | null>(null);
  const [message, setMessage] = useState("");

  const { data, refetch, isLoading } = useGetData<MyAssignmentSubmission>({
    url: `Assignments/${assignment.id}/submission`,
    id: `submission-${assignment.id}`,
  });

  const mine = data?.data;
  const submission = mine?.exists ? mine.submission ?? null : null;
  const locked = submission ? !isDraftStatus(submission.status) : false;
  const lateClosed =
    !assignment.allowLate && new Date(assignment.dueAtUtc).getTime() < Date.now();
  const showText = assignmentSubmissionFields.wantsText(assignment.submissionType);
  const showFile = assignmentSubmissionFields.wantsFile(assignment.submissionType);
  const showLink = assignmentSubmissionFields.wantsLink(assignment.submissionType);

  useEffect(() => {
    setBodyText(submission?.bodyText ?? "");
    setLinkUrl(submission?.linkUrl ?? "");
  }, [submission?.id, submission?.bodyText, submission?.linkUrl]);

  async function send(submit: boolean) {
    setMessage("");
    if (submit && lateClosed) {
      setMessage("مهلت گذشته و تحویل با تأخیر مجاز نیست");
      return;
    }
    if (file && file.size > MAX_SUBMISSION_FILE_BYTES) {
      setMessage("حجم فایل بیش از ۱۰ مگابایت است");
      return;
    }
    const form = new FormData();
    if (showText) form.append("bodyText", bodyText);
    if (showLink) form.append("linkUrl", linkUrl);
    if (showFile && file) form.append("file", file);
    const result = await cud({
      url: submit
        ? `Assignments/${assignment.id}/submission/submit`
        : `Assignments/${assignment.id}/submission`,
      method: submit ? "POST" : "PUT",
      body: form,
      id: `submission-${assignment.id}`,
    });
    if ("data" in result && result.data?.isSuccess) {
      setFile(null);
      await refetch();
      setMessage(submit ? "تحویل شد" : "پیش‌نویس ذخیره شد");
    } else {
      const err = "data" in result ? result.data?.error : null;
      setMessage(err || (submit ? "تحویل ناموفق بود" : "ذخیره ناموفق بود"));
    }
  }

  if (isLoading) {
    return (
      <p className="mt-3 text-sm text-[var(--color-ink-muted)]">در حال بارگذاری تحویل…</p>
    );
  }

  if (locked && submission) {
    return (
      <div className="mt-3 rounded-lg border border-[var(--color-border)] bg-[var(--color-surface-muted,#f8f8f8)] p-3 text-sm">
        <p className="font-medium text-[var(--color-ink)]">
          {submissionStatusLabel(submission.status)}
          {submission.isLate ? " · با تأخیر" : ""}
        </p>
        <SubmittedPreview submission={submission} showGrade />
      </div>
    );
  }

  return (
    <div className="mt-3 space-y-2 border-t border-[var(--color-border)] pt-3">
      <p className="text-sm font-medium text-[var(--color-ink)]">تحویل شما</p>
      {submission ? (
        <p className="text-xs text-[var(--color-ink-muted)]">
          وضعیت: {submissionStatusLabel(submission.status)}
        </p>
      ) : null}
      {showText ? (
        <textarea
          className="min-h-24 w-full rounded-lg border border-[var(--color-border)] px-3 py-2 text-sm"
          placeholder="متن پاسخ"
          value={bodyText}
          onChange={(e) => setBodyText(e.target.value)}
        />
      ) : null}
      {showLink ? (
        <input
          className="w-full rounded-lg border border-[var(--color-border)] px-3 py-2 text-sm"
          placeholder="https://..."
          value={linkUrl}
          onChange={(e) => setLinkUrl(e.target.value)}
        />
      ) : null}
      {showFile ? (
        <div className="text-sm">
          {submission?.originalFileName ? (
            <p className="mb-1 text-[var(--color-ink-muted)]">
              فایل فعلی: {submission.originalFileName}
            </p>
          ) : null}
          <input
            type="file"
            accept={SUBMISSION_FILE_ACCEPT}
            onChange={(e) => {
              const next = e.target.files?.[0] ?? null;
              if (next && next.size > MAX_SUBMISSION_FILE_BYTES) {
                setMessage("حجم فایل بیش از ۱۰ مگابایت است");
                setFile(null);
                e.target.value = "";
                return;
              }
              setMessage("");
              setFile(next);
            }}
          />
          <p className="mt-1 text-xs text-[var(--color-ink-muted)]">
            حداکثر ۱۰ مگابایت · PDF، Word، متن، تصویر یا صوت
          </p>
        </div>
      ) : null}
      {lateClosed ? (
        <p className="text-sm text-[var(--color-ink-muted)]">
          مهلت گذشته است؛ تحویل با تأخیر برای این تکلیف مجاز نیست. پیش‌نویس را می‌توانید ذخیره کنید.
        </p>
      ) : assignment.allowLate ? (
        <p className="text-xs text-[var(--color-ink-muted)]">تحویل با تأخیر مجاز است.</p>
      ) : null}
      {message ? (
        <p className="text-sm text-[var(--color-ink-muted)]">{message}</p>
      ) : null}
      <div className="flex flex-wrap gap-2">
        <Button
          type="button"
          size="sm"
          variant="outline"
          disabled={saving}
          onClick={() => void send(false)}
        >
          ذخیره پیش‌نویس
        </Button>
        <Button
          type="button"
          size="sm"
          disabled={saving || lateClosed}
          onClick={() => void send(true)}
        >
          تحویل تکلیف
        </Button>
      </div>
    </div>
  );
}

function SubmittedPreview({
  submission,
  showGrade = false,
}: {
  submission: AssignmentSubmissionItem;
  showGrade?: boolean;
}) {
  return (
    <div className="mt-2 space-y-1">
      {showGrade && submission.score != null ? (
        <p className="font-medium text-[var(--color-ink)]">
          نمره: {submission.score}
          {submission.gradedByName ? ` · ${submission.gradedByName}` : ""}
        </p>
      ) : null}
      {showGrade &&
      (submission.rubricContent != null ||
        submission.rubricOrganization != null ||
        submission.rubricLanguage != null) ? (
        <p className="text-sm text-[var(--color-ink-muted)]">
          Rubric نوشتن: محتوا {submission.rubricContent ?? "—"} · ساختار{" "}
          {submission.rubricOrganization ?? "—"} · زبان {submission.rubricLanguage ?? "—"}
        </p>
      ) : null}
      {showGrade && submission.feedback ? (
        <p className="whitespace-pre-wrap text-[var(--color-ink)]">
          بازخورد: {submission.feedback}
        </p>
      ) : null}
      {submission.bodyText ? (
        <p className="whitespace-pre-wrap text-[var(--color-ink)]">{submission.bodyText}</p>
      ) : null}
      {submission.linkUrl ? (
        <a
          className="text-[var(--color-accent)] underline"
          href={submission.linkUrl}
          target="_blank"
          rel="noreferrer"
        >
          {submission.linkUrl}
        </a>
      ) : null}
      {submission.filePath ? (
        <a
          className="text-[var(--color-accent)] underline"
          href={submission.filePath}
          target="_blank"
          rel="noreferrer"
        >
          {submission.originalFileName || "دانلود فایل"}
        </a>
      ) : null}
    </div>
  );
}
