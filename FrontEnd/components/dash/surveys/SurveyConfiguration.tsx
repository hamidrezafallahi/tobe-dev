"use client";

import { useState, type FormEvent } from "react";

import { Empty, ErrorNote, Field, LoadingCards } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import type { SurveyFormData, SurveyPage, SurveyQuestion, SurveyQuestionKind } from "@models/surveys";
import { ListNavigation } from "@components/ui/ResponsiveList";
import { usePagedApi } from "@lib/usePagedApi";

const kinds: SurveyQuestionKind[] = ["Text", "Choice", "Rating", "Score"];

function QuestionCreator({ onSaved }: { onSaved: () => void }) {
  const { t } = useI18n();
  const [kind, setKind] = useState<SurveyQuestionKind>("Text");
  const { run, busy } = useAction();
  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = event.currentTarget;
    const values = new FormData(form);
    const response = await run("MidcourseSurveys/questions", "POST", {
      prompt: String(values.get("prompt") ?? "").trim(), kind,
      options: kind === "Choice" ? values.getAll("option").map(value => String(value).trim()) : [],
    }, t("surveys.added"));
    if (response.ok) {
      form.reset();
      setKind("Text");
      onSaved();
    }
  }
  return (
    <form onSubmit={submit} className="grid gap-3 rounded-xl border border-(--line) bg-(--card) p-4">
      <h2 className="text-base font-semibold">{t("surveys.bank")}</h2>
      <Field label={t("surveys.prompt")}><textarea name="prompt" className="inp" rows={2} required maxLength={1000} /></Field>
      <Field label={t("surveys.kind")}>
        <select className="inp" value={kind} onChange={event => setKind(event.target.value as SurveyQuestionKind)}>
          {kinds.map(value => <option key={value} value={value}>{t(`surveys.${value}`)}</option>)}
        </select>
      </Field>
      {kind === "Choice" ? <div className="grid gap-2 sm:grid-cols-2">
        {[1, 2, 3, 4].map(number => <Field key={number} label={t("surveys.option", { number })}>
          <input className="inp" name="option" required maxLength={300} />
        </Field>)}
      </div> : null}
      <button className="btn sec justify-self-start" type="submit" disabled={busy}>{t("surveys.add")}</button>
    </form>
  );
}

export default function SurveyConfiguration({ classId }: { classId: string }) {
  const { t } = useI18n();
  const url = `MidcourseSurveys/${classId}/configuration`;
  const config = useApi<SurveyFormData>(url, { fresh: true });
  const bank = usePagedApi<SurveyQuestion, SurveyPage<SurveyQuestion>>("MidcourseSurveys/questions", { keyOf: row => row.id });
  const { run, busy } = useAction();
  const [selection, setSelection] = useState<number[] | null>(null);
  const [selectAll, setSelectAll] = useState(false);
  const [required, setRequired] = useState<boolean | null>(null);
  const selected = selection ?? config.data?.questions.map(q => q.id) ?? [];
  const locked = Boolean(config.data?.open);

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const response = await run<SurveyFormData>(url, "PUT", {
      questionIds: selected, selectAll: !locked && selectAll, required: required ?? config.data?.required ?? false,
    }, t("surveys.saved"));
    if (response.ok) {
      await config.refetch();
      setSelection(null);
      setRequired(null);
      setSelectAll(false);
    }
  }

  if (config.error) return <ErrorNote text={config.error} onRetry={() => void config.refetch()} />;
  if (!config.data) return <LoadingCards n={2} />;
  return (
    <div className="grid max-w-4xl gap-4">
      {!locked ? <QuestionCreator onSaved={bank.refresh} /> : null}
      <form className="grid gap-3 rounded-xl border border-(--line) bg-(--card) p-4" onSubmit={save}>
        <h2 className="text-base font-semibold">{t("surveys.configuration")}</h2>
        <p className="text-sm text-(--muted)">{t(locked ? "surveys.locked" : "surveys.waiting")}</p>
        <label className="flex items-center gap-2">
          <input type="checkbox" className="accent-(--teal)" checked={required ?? config.data.required} onChange={event => setRequired(event.target.checked)} />
          {t("surveys.required")}
        </label>
        {!locked ? <label className="flex items-center gap-2">
          <input type="checkbox" className="accent-(--teal)" checked={selectAll} onChange={event => setSelectAll(event.target.checked)} />
          {t("surveys.selectAll")}
        </label> : null}
        <p className="text-sm font-semibold">{selectAll ? t("surveys.allSelected") : t("surveys.selected", { count: selected.length })}</p>
        {!locked && bank.error ? <ErrorNote text={bank.error} onRetry={() => void bank.refetch()} /> : null}
        {!locked && bank.data?.totalCount === 0 ? <Empty icon="list" title={t("surveys.bank")} /> : null}
        <ul className="m-0 grid list-none gap-2 p-0">
          {(locked ? config.data.questions : bank.rows).map(question => (
            <li key={question.id} className="rounded-lg border border-(--line) p-3">
              <label className="flex items-start gap-2">
                {!locked ? <input type="checkbox" className="mt-1 accent-(--teal)" disabled={selectAll}
                  checked={selectAll || selected.includes(question.id)}
                  onChange={event => setSelection(event.target.checked ? [...selected, question.id] : selected.filter(id => id !== question.id))} /> : null}
                <span className="min-w-0 wrap-anywhere">{question.prompt} <span className="text-xs text-(--muted)">{t(`surveys.${question.kind}`)}</span></span>
              </label>
            </li>
          ))}
        </ul>
        {!locked && bank.data ? <ListNavigation page={bank.page} pages={bank.pages} onPage={bank.goTo} busy={bank.isFetching} /> : null}
        <button className="btn pri justify-self-start" type="submit" disabled={busy || (!selectAll && selected.length === 0)}>{t("surveys.save")}</button>
      </form>
    </div>
  );
}
