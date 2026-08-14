"use client";

import Link from "next/link";
import { FormEvent, useMemo, useState } from "react";
import { useParams } from "next/navigation";

import Button from "@components/atoms/Button";
import DashboardLayout from "@components/templates/DashboardLayout";
import type {
  AssignmentSubmissionItem,
  ClassAssignmentItem,
  ClassItem,
} from "@models/index";
import { isSubmittedStatus, isTextSubmissionType, submissionStatusLabel } from "@models/index";
import { formatDateFa, hasStaffAccess } from "@lib/utils";
import { useCUDDataMutation, useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

export default function AssignmentGradePage() {
  const params = useParams();
  const classId = String(params.classId ?? "");
  const assignmentId = String(params.assignmentId ?? "");
  const role = useAppSelector((s) => s.auth.role);
  const canGrade = hasStaffAccess(role) || role === "Teacher";

  const [message, setMessage] = useState("");
  const [scores, setScores] = useState<Record<number, string>>({});
  const [contents, setContents] = useState<Record<number, string>>({});
  const [organizations, setOrganizations] = useState<Record<number, string>>({});
  const [languages, setLanguages] = useState<Record<number, string>>({});
  const [feedbacks, setFeedbacks] = useState<Record<number, string>>({});
  const [busyId, setBusyId] = useState<number | null>(null);

  const { data: classData } = useGetData<ClassItem>({
    url: `Classes/${classId}`,
    id: classId,
    skip: !classId,
  });
  const { data: listData } = useGetData<ClassAssignmentItem[]>({
    url: `Assignments?classId=${encodeURIComponent(classId)}`,
    id: `assignments-${classId}`,
    skip: !classId,
  });
  const { data: queueData, refetch, isLoading } = useGetData<AssignmentSubmissionItem[]>({
    url: `Assignments/${assignmentId}/submissions`,
    id: `queue-${assignmentId}`,
    skip: !assignmentId || !canGrade,
  });
  const [cud] = useCUDDataMutation();

  const assignment = useMemo(
    () => (Array.isArray(listData?.data) ? listData.data : []).find((a) => String(a.id) === assignmentId),
    [listData, assignmentId]
  );
  const rows = Array.isArray(queueData?.data) ? queueData.data : [];
  const pending = rows.filter((r) => isSubmittedStatus(r.status)).length;
  const useRubric = isTextSubmissionType(assignment?.submissionType);

  async function onGrade(e: FormEvent, row: AssignmentSubmissionItem) {
    e.preventDefault();
    if (!canGrade) return;
    setMessage("");
    let score = Number(scores[row.id] ?? row.score ?? "");
    let rubricContent: number | null = null;
    let rubricOrganization: number | null = null;
    let rubricLanguage: number | null = null;
    if (useRubric) {
      rubricContent = Number(contents[row.id] ?? row.rubricContent ?? "");
      rubricOrganization = Number(organizations[row.id] ?? row.rubricOrganization ?? "");
      rubricLanguage = Number(languages[row.id] ?? row.rubricLanguage ?? "");
      if (
        ![rubricContent, rubricOrganization, rubricLanguage].every(
          (n) => Number.isInteger(n) && n >= 0 && (!assignment || n <= assignment.maxScore)
        )
      ) {
        setMessage("سه معیار نوشتن باید بین ۰ و حداکثر نمره باشند");
        return;
      }
      score = Math.round((rubricContent + rubricOrganization + rubricLanguage) / 3);
    } else if (!Number.isFinite(score) || score < 0 || (assignment && score > assignment.maxScore)) {
      setMessage("نمره باید بین ۰ و حداکثر نمره باشد");
      return;
    }
    setBusyId(row.id);
    try {
      const result = await cud({
        url: `Assignments/${assignmentId}/submissions/${row.id}/grade`,
        method: "POST",
        body: {
          score,
          feedback: (feedbacks[row.id] ?? row.feedback ?? "").trim() || null,
          rubricContent,
          rubricOrganization,
          rubricLanguage,
        },
        id: `queue-${assignmentId}`,
      });
      if ("data" in result && result.data?.isSuccess) {
        await refetch();
        setMessage("نمره ثبت شد");
      } else {
        const err = "data" in result ? result.data?.error : null;
        setMessage(err || "ثبت نمره ناموفق بود");
      }
    } finally {
      setBusyId(null);
    }
  }

  return (
    <DashboardLayout title="صف نمره‌دهی">
      <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
        <div>
          <p className="font-medium text-[var(--color-ink)]">
            {assignment?.title ?? `تکلیف #${assignmentId}`}
          </p>
          <p className="text-sm text-[var(--color-ink-muted)]">
            {classData?.data?.title ?? `کلاس #${classId}`}
            {assignment ? ` · حداکثر نمره: ${assignment.maxScore}` : ""}
            {useRubric ? " · Rubric نوشتن: محتوا / ساختار / زبان" : ""}
            {` · در انتظار: ${pending}`}
          </p>
        </div>
        <Link href={`/dashboard/classes/${classId}/assignments`}>
          <Button size="sm" variant="outline">
            بازگشت
          </Button>
        </Link>
      </div>

      {!canGrade ? (
        <p className="text-sm text-[var(--color-ink-muted)]">فقط معلم کلاس یا ستاد می‌تواند نمره بدهد.</p>
      ) : isLoading ? (
        <p className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
      ) : rows.length === 0 ? (
        <p className="text-sm text-[var(--color-ink-muted)]">هنوز تحویلی برای نمره‌دهی نیست.</p>
      ) : (
        <div className="space-y-3">
          {rows.map((row) => (
            <article
              key={row.id}
              className="rounded-xl border border-[var(--color-border)] bg-white p-4"
            >
              <p className="font-medium">{row.studentName || `دانش‌آموز #${row.studentUserId}`}</p>
              <p className="mt-1 text-sm text-[var(--color-ink-muted)]">
                {submissionStatusLabel(row.status)}
                {row.submittedAt ? ` · ${formatDateFa(row.submittedAt)}` : ""}
                {row.isLate ? " · تأخیر" : ""}
              </p>
              {row.bodyText ? (
                <p className="mt-2 whitespace-pre-wrap text-sm">{row.bodyText}</p>
              ) : null}
              {row.linkUrl ? (
                <a
                  className="mt-1 block text-sm text-[var(--color-accent)] underline"
                  href={row.linkUrl}
                  target="_blank"
                  rel="noreferrer"
                >
                  {row.linkUrl}
                </a>
              ) : null}
              {row.filePath ? (
                <a
                  className="mt-1 block text-sm text-[var(--color-accent)] underline"
                  href={row.filePath}
                  target="_blank"
                  rel="noreferrer"
                >
                  {row.originalFileName || "دانلود فایل"}
                </a>
              ) : null}
              <form
                className="mt-3 grid gap-3 md:grid-cols-[1fr_auto]"
                onSubmit={(e) => void onGrade(e, row)}
              >
                {useRubric ? (
                  <div className="grid gap-3 sm:grid-cols-3">
                    <label className="block text-sm">
                      <span className="mb-1 block text-[var(--color-ink-muted)]">محتوا</span>
                      <input
                        type="number"
                        min={0}
                        max={assignment?.maxScore}
                        className="w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
                        value={contents[row.id] ?? (row.rubricContent != null ? String(row.rubricContent) : "")}
                        onChange={(e) =>
                          setContents((prev) => ({ ...prev, [row.id]: e.target.value }))
                        }
                        required
                      />
                    </label>
                    <label className="block text-sm">
                      <span className="mb-1 block text-[var(--color-ink-muted)]">ساختار</span>
                      <input
                        type="number"
                        min={0}
                        max={assignment?.maxScore}
                        className="w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
                        value={
                          organizations[row.id] ??
                          (row.rubricOrganization != null ? String(row.rubricOrganization) : "")
                        }
                        onChange={(e) =>
                          setOrganizations((prev) => ({ ...prev, [row.id]: e.target.value }))
                        }
                        required
                      />
                    </label>
                    <label className="block text-sm">
                      <span className="mb-1 block text-[var(--color-ink-muted)]">زبان</span>
                      <input
                        type="number"
                        min={0}
                        max={assignment?.maxScore}
                        className="w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
                        value={languages[row.id] ?? (row.rubricLanguage != null ? String(row.rubricLanguage) : "")}
                        onChange={(e) =>
                          setLanguages((prev) => ({ ...prev, [row.id]: e.target.value }))
                        }
                        required
                      />
                    </label>
                  </div>
                ) : (
                  <label className="block text-sm">
                    <span className="mb-1 block text-[var(--color-ink-muted)]">نمره</span>
                    <input
                      type="number"
                      min={0}
                      max={assignment?.maxScore}
                      className="w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
                      value={scores[row.id] ?? (row.score != null ? String(row.score) : "")}
                      onChange={(e) =>
                        setScores((prev) => ({ ...prev, [row.id]: e.target.value }))
                      }
                      required
                    />
                  </label>
                )}
                <label className="block text-sm md:col-span-1">
                  <span className="mb-1 block text-[var(--color-ink-muted)]">بازخورد</span>
                  <textarea
                    className="min-h-16 w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
                    value={feedbacks[row.id] ?? row.feedback ?? ""}
                    onChange={(e) =>
                      setFeedbacks((prev) => ({ ...prev, [row.id]: e.target.value }))
                    }
                  />
                </label>
                <div className="flex items-end">
                  <Button type="submit" size="sm" disabled={busyId === row.id}>
                    ثبت نمره
                  </Button>
                </div>
              </form>
            </article>
          ))}
        </div>
      )}

      {message ? (
        <p className="mt-3 text-sm text-[var(--color-ink-muted)]">{message}</p>
      ) : null}
    </DashboardLayout>
  );
}
