"use client";

import Link from "next/link";
import { useState, type FormEvent } from "react";

import { ErrorNote, LoadingCards } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import type { SurveyAnswer, SurveyFormData } from "@models/surveys";

export default function SurveyStudentForm({ classId, sessionId }: { classId: string; sessionId?: string }) {
  const { t, num } = useI18n();
  const url = `MidcourseSurveys/${classId}`;
  const form = useApi<SurveyFormData>(url, { fresh: true });
  const { run, busy } = useAction();
  const [submitted, setSubmitted] = useState(false);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const values = new FormData(event.currentTarget);
    const answers: SurveyAnswer[] = (form.data?.questions ?? []).map(question => {
      const value = String(values.get(String(question.id)) ?? "");
      return question.kind === "Text" ? { questionId: question.id, text: value } : { questionId: question.id, value: Number(value) };
    });
    const response = await run<SurveyFormData>(url, "POST", { answers }, t("surveys.submitted"));
    if (response.ok) setSubmitted(true);
  }

  if (form.error) return <ErrorNote text={form.error} onRetry={() => void form.refetch()} />;
  if (!form.data) return <LoadingCards n={2} />;
  if (submitted || form.data.submitted) return (
    <div className="grid gap-3 rounded-xl border border-(--line) bg-(--card) p-5">
      <p role="status">{t("surveys.submitted")}</p>
      {sessionId ? <Link className="btn pri justify-self-start" href={`/classroom/${sessionId}`}>{t("surveys.returnToClass")}</Link> : null}
    </div>
  );
  return (
    <form className="grid max-w-3xl gap-4" onSubmit={submit}>
      {form.data.questions.map((question, index) => (
        <fieldset key={question.id} className="min-w-0 rounded-xl border border-(--line) bg-(--card) p-4">
          <legend className="max-w-full px-2 font-semibold">{num(index + 1)}. {question.prompt}</legend>
          {question.kind === "Text" ? (
            <textarea name={String(question.id)} aria-label={question.prompt} className="inp w-full" required rows={3} maxLength={4000} />
          ) : (
            <div className={question.kind === "Choice" ? "grid gap-2 sm:grid-cols-2" : "flex flex-wrap gap-2"}>
              {Array.from({ length: question.maximum }, (_, option) => (
                <label key={option} className="flex min-h-11 cursor-pointer items-center gap-2 rounded-lg border border-(--line) px-3 py-1 has-checked:border-(--teal) has-checked:bg-(--teal-0)">
                  <input type="radio" name={String(question.id)} value={option + 1} required className="accent-(--teal)" />
                  {question.kind === "Choice" ? question.options[option] : num(option + 1)}
                </label>
              ))}
            </div>
          )}
        </fieldset>
      ))}
      <button className="btn pri justify-self-start" type="submit" disabled={busy}>{t("common.submit")}</button>
    </form>
  );
}
