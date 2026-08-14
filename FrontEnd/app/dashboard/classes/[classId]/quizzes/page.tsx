"use client";

import Link from "next/link";
import { FormEvent, useMemo, useState } from "react";
import { useParams } from "next/navigation";

import Button from "@components/atoms/Button";
import DashboardLayout from "@components/templates/DashboardLayout";
import type {
  ClassItem,
  ClassQuizDetail,
  ClassQuizSummary,
  MyQuizAttempt,
  QuestionBankItem,
  QuizQuestionType,
} from "@models/index";
import { isTrueFalseType } from "@models/index";
import { hasStaffAccess } from "@lib/utils";
import { useCUDDataMutation, useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

type DraftChoice = { text: string; isCorrect: boolean };
type DraftQuestion = {
  key: string;
  type: 0 | 1;
  prompt: string;
  choices: DraftChoice[];
};

function newKey() {
  return `${Date.now()}-${Math.random().toString(16).slice(2)}`;
}

function emptyMcq(): DraftQuestion {
  return {
    key: newKey(),
    type: 0,
    prompt: "",
    choices: [
      { text: "", isCorrect: true },
      { text: "", isCorrect: false },
      { text: "", isCorrect: false },
    ],
  };
}

function emptyTf(): DraftQuestion {
  return {
    key: newKey(),
    type: 1,
    prompt: "",
    choices: [
      { text: "درست", isCorrect: true },
      { text: "نادرست", isCorrect: false },
    ],
  };
}

function typeLabel(type: QuizQuestionType) {
  return isTrueFalseType(type) ? "درست/نادرست" : "چندگزینه‌ای";
}

export default function ClassQuizzesPage() {
  const params = useParams();
  const classId = String(params.classId ?? "");
  const role = useAppSelector((s) => s.auth.role);
  const canManage = hasStaffAccess(role) || role === "Teacher";
  const isStudent = role === "Student";

  const [title, setTitle] = useState("");
  const [maxScore, setMaxScore] = useState("10");
  const [drafts, setDrafts] = useState<DraftQuestion[]>(() => [emptyMcq(), emptyTf()]);
  const [message, setMessage] = useState("");
  const [selectedId, setSelectedId] = useState<number | null>(null);
  const [answers, setAnswers] = useState<Record<number, number>>({});
  const [busy, setBusy] = useState(false);
  const [pickedBank, setPickedBank] = useState<number[]>([]);

  const { data: classData } = useGetData<ClassItem>({
    url: `Classes/${classId}`,
    id: classId,
    skip: !classId,
  });
  const { data: listData, refetch, isLoading } = useGetData<ClassQuizSummary[]>({
    url: `Quizzes?classId=${encodeURIComponent(classId)}`,
    id: `quizzes-${classId}`,
    skip: !classId,
  });
  const { data: detailData, refetch: refetchDetail } = useGetData<ClassQuizDetail>({
    url: `Quizzes/${selectedId}`,
    id: selectedId ?? undefined,
    skip: !selectedId,
  });
  const { data: mineData, refetch: refetchMine } = useGetData<MyQuizAttempt>({
    url: `Quizzes/${selectedId}/attempts/mine`,
    id: `quiz-mine-${selectedId}`,
    skip: !selectedId || !isStudent,
  });
  const [cud] = useCUDDataMutation();

  const cls = classData?.data;
  const bankLevel = cls?.level;
  const { data: bankData } = useGetData<QuestionBankItem[]>({
    url: bankLevel
      ? `QuestionBank?level=${encodeURIComponent(bankLevel)}`
      : "QuestionBank",
    id: `bank-for-class-${classId}-${bankLevel ?? "all"}`,
    skip: !canManage || !classId,
  });
  const quizzes = Array.isArray(listData?.data) ? listData.data : [];
  const quiz = detailData?.data;
  const questions = useMemo(() => quiz?.questions ?? [], [quiz]);
  const mine = mineData?.data;
  const attempt = mine?.exists ? mine.attempt : null;
  const bankItems = Array.isArray(bankData?.data) ? bankData.data : [];
  const usedBankIds = new Set(
    questions.map((q) => q.bankItemId).filter((id): id is number => typeof id === "number"),
  );

  async function onCreate(e: FormEvent) {
    e.preventDefault();
    setMessage("");
    const score = Number(maxScore);
    if (!title.trim() || !Number.isFinite(score) || score <= 0) {
      setMessage("عنوان و نمرهٔ معتبر وارد کنید.");
      return;
    }
    if (drafts.some((q) => !q.prompt.trim())) {
      setMessage("متن همهٔ پرسش‌ها را وارد کنید.");
      return;
    }
    if (drafts.some((q) => q.choices.filter((c) => c.text.trim()).length < 2)) {
      setMessage("هر پرسش حداقل دو گزینه نیاز دارد.");
      return;
    }
    if (drafts.some((q) => !q.choices.some((c) => c.isCorrect && c.text.trim()))) {
      setMessage("برای هر پرسش یک گزینهٔ درست مشخص کنید.");
      return;
    }

    const result = await cud({
      url: "Quizzes",
      method: "POST",
      body: {
        classId: Number(classId),
        title: title.trim(),
        maxScore: score,
        isPublished: true,
        questions: drafts.map((q, i) => ({
          prompt: q.prompt.trim(),
          type: q.type,
          sortOrder: i + 1,
          choices: q.choices
            .filter((c) => c.text.trim())
            .map((c, j) => ({
              text: c.text.trim(),
              isCorrect: c.isCorrect,
              sortOrder: j,
            })),
        })),
      },
      id: classId,
    });
    if ("data" in result && result.data?.isSuccess) {
      setTitle("");
      setMaxScore("10");
      setDrafts([emptyMcq(), emptyTf()]);
      await refetch();
    } else {
      const err = "data" in result ? result.data?.error : null;
      setMessage(err || "ایجاد آزمون ناموفق بود.");
    }
  }

  async function submit() {
    if (!selectedId) return;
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
        url: `Quizzes/${selectedId}/attempts`,
        method: "POST",
        body: { answers: payload },
      }).unwrap();
      if (res.isSuccess && res.data) {
        setMessage("آزمون ثبت شد.");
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

  async function attachFromBank() {
    if (!selectedId || pickedBank.length === 0) return;
    setMessage("");
    const result = await cud({
      url: `Quizzes/${selectedId}/questions/from-bank`,
      method: "POST",
      body: { bankItemIds: pickedBank },
    });
    if ("data" in result && result.data?.isSuccess) {
      setPickedBank([]);
      await refetch();
      await refetchDetail();
    } else {
      const err = "data" in result ? result.data?.error : null;
      setMessage(err || "افزودن از بانک ناموفق بود.");
    }
  }

  function setCorrect(questionKey: string, choiceIndex: number) {
    setDrafts((prev) =>
      prev.map((q) =>
        q.key === questionKey
          ? {
              ...q,
              choices: q.choices.map((c, i) => ({ ...c, isCorrect: i === choiceIndex })),
            }
          : q,
      ),
    );
  }

  return (
    <DashboardLayout title="آزمون کلاس">
      <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
        <div>
          <p className="font-medium text-[var(--color-ink)]">
            {cls?.title ?? `کلاس #${classId}`}
          </p>
          <p className="text-sm text-[var(--color-ink-muted)]">
            چندگزینه‌ای و درست/نادرست؛ نمره توسط سیستم محاسبه می‌شود.
          </p>
        </div>
        {canManage ? (
          <Link href="/dashboard/question-bank">
            <Button size="sm" variant="outline">
              بانک سؤال
            </Button>
          </Link>
        ) : null}
        <Link href="/dashboard">
          <Button size="sm" variant="outline">
            بازگشت به داشبورد
          </Button>
        </Link>
      </div>

      {message ? (
        <p className="mb-4 text-sm text-[var(--color-navy)]">{message}</p>
      ) : null}

      {canManage ? (
        <form
          onSubmit={onCreate}
          className="mb-6 space-y-4 rounded-2xl border border-[var(--color-border)] bg-white p-4"
        >
          <h2 className="font-semibold text-[var(--color-ink)]">آزمون جدید</h2>
          <div className="grid gap-3 sm:grid-cols-2">
            <label className="text-sm">
              عنوان
              <input
                className="mt-1 w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
                value={title}
                onChange={(e) => setTitle(e.target.value)}
              />
            </label>
            <label className="text-sm">
              نمرهٔ حداکثر
              <input
                className="mt-1 w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
                type="number"
                min={1}
                value={maxScore}
                onChange={(e) => setMaxScore(e.target.value)}
              />
            </label>
          </div>
          {drafts.map((q, qi) => (
            <fieldset
              key={q.key}
              className="rounded-xl border border-[var(--color-border)] p-3"
            >
              <legend className="text-sm font-medium">
                پرسش {qi + 1} · {typeLabel(q.type)}
              </legend>
              <input
                className="mt-2 w-full rounded-lg border border-[var(--color-border)] px-3 py-2 text-sm"
                placeholder="متن پرسش"
                value={q.prompt}
                onChange={(e) =>
                  setDrafts((prev) =>
                    prev.map((item) =>
                      item.key === q.key ? { ...item, prompt: e.target.value } : item,
                    ),
                  )
                }
              />
              <div className="mt-2 space-y-2">
                {q.choices.map((c, ci) => (
                  <label key={ci} className="flex items-center gap-2 text-sm">
                    <input
                      type="radio"
                      name={`correct-${q.key}`}
                      checked={c.isCorrect}
                      onChange={() => setCorrect(q.key, ci)}
                    />
                    {q.type === 1 ? (
                      <span>{c.text}</span>
                    ) : (
                      <input
                        className="w-full rounded-lg border border-[var(--color-border)] px-3 py-1"
                        placeholder={`گزینه ${ci + 1}`}
                        value={c.text}
                        onChange={(e) =>
                          setDrafts((prev) =>
                            prev.map((item) =>
                              item.key === q.key
                                ? {
                                    ...item,
                                    choices: item.choices.map((ch, idx) =>
                                      idx === ci ? { ...ch, text: e.target.value } : ch,
                                    ),
                                  }
                                : item,
                            ),
                          )
                        }
                      />
                    )}
                    <span className="text-[var(--color-ink-muted)]">درست</span>
                  </label>
                ))}
              </div>
            </fieldset>
          ))}
          <div className="flex flex-wrap gap-2">
            <Button
              type="button"
              size="sm"
              variant="outline"
              onClick={() => setDrafts((prev) => [...prev, emptyMcq()])}
            >
              + چندگزینه‌ای
            </Button>
            <Button
              type="button"
              size="sm"
              variant="outline"
              onClick={() => setDrafts((prev) => [...prev, emptyTf()])}
            >
              + درست/نادرست
            </Button>
            <Button type="submit">ایجاد آزمون</Button>
          </div>
        </form>
      ) : null}

      {isLoading ? (
        <p className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
      ) : quizzes.length === 0 ? (
        <p className="text-sm text-[var(--color-ink-muted)]">آزمونی برای این کلاس نیست.</p>
      ) : (
        <ul className="mb-6 space-y-2">
          {quizzes.map((item) => (
            <li key={item.id}>
              <button
                type="button"
                className={`w-full rounded-xl border px-4 py-3 text-right text-sm ${
                  selectedId === item.id
                    ? "border-[var(--color-navy)] bg-[var(--color-navy)]/5"
                    : "border-[var(--color-border)] bg-white"
                }`}
                onClick={() => {
                  setSelectedId(item.id);
                  setAnswers({});
                  setMessage("");
                }}
              >
                <span className="font-medium text-[var(--color-ink)]">{item.title}</span>
                <span className="ms-2 text-[var(--color-ink-muted)]">
                  {item.questionCount} پرسش · حداکثر {item.maxScore}
                </span>
              </button>
            </li>
          ))}
        </ul>
      )}

      {quiz ? (
        <div className="space-y-4">
          <h2 className="font-semibold text-[var(--color-ink)]">{quiz.title}</h2>
          {canManage ? (
            <div className="rounded-2xl border border-[var(--color-border)] bg-white p-4">
              <p className="mb-2 text-sm font-medium">
                افزودن از بانک
                {bankLevel ? ` · سطح ${bankLevel}` : ""}
              </p>
              {bankItems.length === 0 ? (
                <p className="text-sm text-[var(--color-ink-muted)]">
                  سؤالی در بانک این سطح نیست. از صفحهٔ بانک سؤال اضافه کنید.
                </p>
              ) : (
                <div className="space-y-2">
                  {bankItems.map((item) => {
                    const used = usedBankIds.has(item.id);
                    return (
                      <label key={item.id} className="flex items-start gap-2 text-sm">
                        <input
                          type="checkbox"
                          disabled={used}
                          checked={used || pickedBank.includes(item.id)}
                          onChange={(e) =>
                            setPickedBank((prev) =>
                              e.target.checked
                                ? [...prev, item.id]
                                : prev.filter((id) => id !== item.id),
                            )
                          }
                        />
                        <span>
                          {item.prompt}
                          {used ? (
                            <span className="ms-2 text-[var(--color-ink-muted)]">
                              (در این آزمون هست)
                            </span>
                          ) : null}
                        </span>
                      </label>
                    );
                  })}
                  <Button
                    size="sm"
                    disabled={pickedBank.length === 0}
                    onClick={() => void attachFromBank()}
                  >
                    افزودن به آزمون
                  </Button>
                </div>
              )}
            </div>
          ) : null}
          {attempt ? (
            <p className="text-sm text-[var(--color-navy)]">
              نمره: {attempt.score}/{attempt.maxScore}
              {attempt.correctCount != null && attempt.totalQuestions != null
                ? ` · ${attempt.correctCount} از ${attempt.totalQuestions} درست`
                : ""}
            </p>
          ) : null}
          {questions.map((q, i) => (
            <fieldset
              key={q.id}
              className="rounded-2xl border border-[var(--color-border)] bg-white p-4"
            >
              <legend className="font-medium text-[var(--color-ink)]">
                {i + 1}. {q.prompt}
                <span className="ms-2 text-xs font-normal text-[var(--color-ink-muted)]">
                  {typeLabel(q.type)}
                </span>
              </legend>
              <div className="mt-2 space-y-2">
                {q.choices.map((c) => (
                  <label key={c.id} className="flex items-center gap-2 text-sm">
                    <input
                      type="radio"
                      name={`take-${q.id}`}
                      checked={answers[q.id] === c.id}
                      disabled={!isStudent || Boolean(attempt)}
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
          {isStudent && !attempt ? (
            <Button disabled={busy} onClick={() => void submit()}>
              {busy ? "…" : "ارسال آزمون"}
            </Button>
          ) : null}
        </div>
      ) : null}
    </DashboardLayout>
  );
}
