"use client";

import Link from "next/link";
import { useMemo, useState } from "react";

import Button from "@components/atoms/Button";
import DashboardLayout from "@components/templates/DashboardLayout";
import type {
  PlacementAttemptItem,
  PlacementTestDetail,
  PlacementTestSummary,
} from "@models/index";
import { hasStaffAccess } from "@lib/utils";
import { useCUDDataMutation, useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

export default function DashboardPlacementPage() {
  const role = useAppSelector((s) => s.auth.role);
  const isStaff = hasStaffAccess(role);
  const { data: listData, isLoading } = useGetData<PlacementTestSummary[]>({
    url: "Placement",
  });
  const tests = Array.isArray(listData?.data) ? listData.data : [];
  const testId = tests[0]?.id;

  const { data: detailData } = useGetData<PlacementTestDetail>({
    url: `Placement/${testId}`,
    id: testId,
    skip: !testId,
  });
  const { data: mineData, refetch: refetchMine } = useGetData<
    PlacementAttemptItem[]
  >({
    url: "Placement/attempts/mine",
    id: "mine",
  });
  const [cud] = useCUDDataMutation();

  const test = detailData?.data;
  const questions = useMemo(() => test?.questions ?? [], [test]);
  const attempts = Array.isArray(mineData?.data) ? mineData.data : [];
  const latest = attempts[0];

  const [answers, setAnswers] = useState<Record<number, number>>({});
  const [message, setMessage] = useState("");
  const [busy, setBusy] = useState(false);

  async function submit() {
    if (!testId) return;
    setMessage("");
    setBusy(true);
    try {
      const payload = questions.map((q) => ({
        questionId: q.id,
        choiceId: answers[q.id],
      }));
      if (payload.some((a) => !a.choiceId)) {
        setMessage("به همهٔ پرسش‌ها پاسخ دهید.");
        return;
      }
      const res = await cud({
        url: `Placement/${testId}/attempts`,
        method: "POST",
        body: { answers: payload },
      }).unwrap();
      if (res.isSuccess && res.data) {
        const attempt = res.data as PlacementAttemptItem;
        setMessage(`سطح پیشنهادی: ${attempt.recommendedLevel ?? "—"}`);
        await refetchMine();
      } else {
        setMessage(res.error || "ثبت آزمون ناموفق بود.");
      }
    } catch {
      setMessage("خطا در ثبت آزمون.");
    } finally {
      setBusy(false);
    }
  }

  return (
    <DashboardLayout title="سطح‌سنجی (Placement)">
      <p className="mb-4 text-sm text-[var(--color-ink-muted)]">
        آزمون MCQ نسخهٔ ۱. پس از ارسال، RecommendedLevel روی Attempt ذخیره
        می‌شود. تصمیم ثبت‌نام با Staff است.
      </p>
      {isStaff ? (
        <p className="mb-4 text-sm">
          <Link
            href="/dashboard/placement/admit"
            className="text-[var(--color-navy)] underline"
          >
            مسیر پذیرش Staff: نتیجه → پیشنهاد کلاس
          </Link>
        </p>
      ) : null}

      {latest?.recommendedLevel ? (
        <p className="mb-4 text-sm text-[var(--color-navy)]">
          آخرین نتیجه: {latest.recommendedLevel}
          {latest.rawScore != null && latest.totalQuestions != null
            ? ` · ${latest.rawScore}/${latest.totalQuestions}`
            : ""}
        </p>
      ) : null}

      {message ? (
        <p className="mb-4 text-sm text-[var(--color-navy)]">{message}</p>
      ) : null}

      {isLoading ? (
        <p className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
      ) : !test ? (
        <p className="text-sm text-[var(--color-ink-muted)]">
          آزمون منتشرشده‌ای نیست.
        </p>
      ) : (
        <div className="space-y-4">
          <h2 className="font-semibold text-[var(--color-ink)]">{test.title}</h2>
          {questions.map((q, i) => (
            <fieldset
              key={q.id}
              className="rounded-2xl border border-[var(--color-border)] bg-white p-4"
            >
              <legend className="font-medium text-[var(--color-ink)]">
                {i + 1}. {q.prompt}
              </legend>
              <div className="mt-2 space-y-2">
                {q.choices.map((c) => (
                  <label key={c.id} className="flex items-center gap-2 text-sm">
                    <input
                      type="radio"
                      name={`q-${q.id}`}
                      checked={answers[q.id] === c.id}
                      onChange={() =>
                        setAnswers((prev) => ({ ...prev, [q.id]: c.id }))
                      }
                    />
                    {c.text}
                  </label>
                ))}
              </div>
            </fieldset>
          ))}
          <Button disabled={busy} onClick={() => void submit()}>
            {busy ? "…" : "ارسال و ذخیره سطح"}
          </Button>
        </div>
      )}
    </DashboardLayout>
  );
}
