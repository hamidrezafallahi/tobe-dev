"use client";

import { FormEvent, useState } from "react";

import Button from "@components/atoms/Button";
import CefrLevelSelect from "@components/molecules/CefrLevelSelect";
import DashboardLayout from "@components/templates/DashboardLayout";
import type { QuestionBankItem, QuizQuestionType } from "@models/index";
import { isTrueFalseType } from "@models/index";
import { hasStaffAccess } from "@lib/utils";
import { useCUDDataMutation, useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

type DraftChoice = { text: string; isCorrect: boolean };

function emptyMcqChoices(): DraftChoice[] {
  return [
    { text: "", isCorrect: true },
    { text: "", isCorrect: false },
    { text: "", isCorrect: false },
  ];
}

function emptyTfChoices(): DraftChoice[] {
  return [
    { text: "درست", isCorrect: true },
    { text: "نادرست", isCorrect: false },
  ];
}

export default function QuestionBankPage() {
  const role = useAppSelector((s) => s.auth.role);
  const canManage = hasStaffAccess(role) || role === "Teacher";
  const [filterLevel, setFilterLevel] = useState("B1");
  const [levelCode, setLevelCode] = useState("B1");
  const [prompt, setPrompt] = useState("");
  const [type, setType] = useState<0 | 1>(0);
  const [choices, setChoices] = useState<DraftChoice[]>(() => emptyMcqChoices());
  const [message, setMessage] = useState("");

  const { data, refetch, isLoading } = useGetData<QuestionBankItem[]>({
    url: `QuestionBank?level=${encodeURIComponent(filterLevel)}`,
    id: `bank-${filterLevel}`,
    skip: !canManage,
  });
  const [cud, { isLoading: saving }] = useCUDDataMutation();
  const items = Array.isArray(data?.data) ? data.data : [];

  function setTypeAndChoices(next: 0 | 1) {
    setType(next);
    setChoices(next === 1 ? emptyTfChoices() : emptyMcqChoices());
  }

  async function onCreate(e: FormEvent) {
    e.preventDefault();
    setMessage("");
    if (!prompt.trim()) {
      setMessage("متن پرسش را وارد کنید.");
      return;
    }
    if (choices.filter((c) => c.text.trim()).length < 2) {
      setMessage("هر پرسش حداقل دو گزینه نیاز دارد.");
      return;
    }
    const result = await cud({
      url: "QuestionBank",
      method: "POST",
      body: {
        prompt: prompt.trim(),
        type,
        levelCode,
        choices: choices
          .filter((c) => c.text.trim())
          .map((c, i) => ({
            text: c.text.trim(),
            isCorrect: c.isCorrect,
            sortOrder: i,
          })),
      },
    });
    if ("data" in result && result.data?.isSuccess) {
      setPrompt("");
      setChoices(type === 1 ? emptyTfChoices() : emptyMcqChoices());
      await refetch();
    } else {
      const err = "data" in result ? result.data?.error : null;
      setMessage(err || "ثبت در بانک ناموفق بود.");
    }
  }

  if (!canManage) {
    return (
      <DashboardLayout title="بانک سؤال">
        <p className="text-sm text-[var(--color-ink-muted)]">
          فقط معلم و Staff به بانک سؤال دسترسی دارند.
        </p>
      </DashboardLayout>
    );
  }

  return (
    <DashboardLayout title="بانک سؤال سطح‌دار">
      <p className="mb-4 text-sm text-[var(--color-ink-muted)]">
        سؤال‌ها با سطح CEFR ذخیره می‌شوند و می‌توان همان سؤال را در آزمون چند کلاس
        استفاده کرد.
      </p>
      {message ? (
        <p className="mb-4 text-sm text-[var(--color-navy)]">{message}</p>
      ) : null}

      <form
        onSubmit={onCreate}
        className="mb-6 space-y-3 rounded-2xl border border-[var(--color-border)] bg-white p-4"
      >
        <h2 className="font-semibold text-[var(--color-ink)]">سؤال جدید</h2>
        <CefrLevelSelect value={levelCode} onChange={setLevelCode} required />
        <label className="text-sm">
          نوع
          <select
            className="mt-1 w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
            value={type}
            onChange={(e) => setTypeAndChoices(Number(e.target.value) as 0 | 1)}
          >
            <option value={0}>چندگزینه‌ای</option>
            <option value={1}>درست/نادرست</option>
          </select>
        </label>
        <label className="text-sm">
          متن پرسش
          <input
            className="mt-1 w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
            value={prompt}
            onChange={(e) => setPrompt(e.target.value)}
          />
        </label>
        <div className="space-y-2">
          {choices.map((c, ci) => (
            <label key={ci} className="flex items-center gap-2 text-sm">
              <input
                type="radio"
                name="bank-correct"
                checked={c.isCorrect}
                onChange={() =>
                  setChoices((prev) =>
                    prev.map((ch, idx) => ({ ...ch, isCorrect: idx === ci })),
                  )
                }
              />
              {type === 1 ? (
                <span>{c.text}</span>
              ) : (
                <input
                  className="w-full rounded-lg border border-[var(--color-border)] px-3 py-1"
                  placeholder={`گزینه ${ci + 1}`}
                  value={c.text}
                  onChange={(e) =>
                    setChoices((prev) =>
                      prev.map((ch, idx) =>
                        idx === ci ? { ...ch, text: e.target.value } : ch,
                      ),
                    )
                  }
                />
              )}
              <span className="text-[var(--color-ink-muted)]">درست</span>
            </label>
          ))}
        </div>
        <Button type="submit" disabled={saving}>
          افزودن به بانک
        </Button>
      </form>

      <div className="mb-3 max-w-xs">
        <CefrLevelSelect value={filterLevel} onChange={setFilterLevel} required />
      </div>
      {isLoading ? (
        <p className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
      ) : items.length === 0 ? (
        <p className="text-sm text-[var(--color-ink-muted)]">
          برای این سطح سؤالی در بانک نیست.
        </p>
      ) : (
        <ul className="space-y-2">
          {items.map((item) => (
            <li
              key={item.id}
              className="rounded-xl border border-[var(--color-border)] bg-white p-4 text-sm"
            >
              <p className="font-medium text-[var(--color-ink)]">{item.prompt}</p>
              <p className="mt-1 text-[var(--color-ink-muted)]">
                {item.levelCode} ·{" "}
                {isTrueFalseType(item.type as QuizQuestionType)
                  ? "درست/نادرست"
                  : "چندگزینه‌ای"}
              </p>
            </li>
          ))}
        </ul>
      )}
    </DashboardLayout>
  );
}
