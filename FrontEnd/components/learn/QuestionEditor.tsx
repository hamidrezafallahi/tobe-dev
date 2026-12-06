"use client";

import { Field, Icon, Seg, cx } from "@components/ui/kit";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";

export type DraftChoice = { text: string; isCorrect: boolean };
export type DraftQuestion = { type: 0 | 1; prompt: string; choices: DraftChoice[] };

export const emptyMcq = (): DraftQuestion => ({ type: 0, prompt: "", choices: [{ text: "", isCorrect: true }, { text: "", isCorrect: false }, { text: "", isCorrect: false }] });
/** True/false question; the two options are saved as text in the editor's language. */
export const emptyTf = (labels: { true: string; false: string }): DraftQuestion => ({ type: 1, prompt: "", choices: [{ text: labels.true, isCorrect: true }, { text: labels.false, isCorrect: false }] });

/** Returns the error's dictionary key, or null when the question can be saved. */
export function questionErrorKey(q: DraftQuestion): MessageKey | null {
  if (!q.prompt.trim()) return "qedit.errPrompt";
  const filled = q.choices.filter((c) => c.text.trim());
  if (filled.length < 2) return "qedit.errChoices";
  if (!filled.some((c) => c.isCorrect)) return "qedit.errCorrect";
  return null;
}

/** API body for a question (QuizQuestion / QuestionBank). */
export function questionBody(q: DraftQuestion, sortOrder = 1) {
  return {
    prompt: q.prompt.trim(),
    type: q.type,
    sortOrder,
    choices: q.choices.filter((c) => c.text.trim()).map((c, j) => ({ text: c.text.trim(), isCorrect: c.isCorrect, sortOrder: j })),
  };
}

/** MCQ / true-false editor with the correct option marked. */
export default function QuestionEditor({ value, onChange }: { value: DraftQuestion; onChange: (q: DraftQuestion) => void }) {
  const { t } = useI18n();
  const setChoice = (i: number, patch: Partial<DraftChoice>) => onChange({ ...value, choices: value.choices.map((c, j) => (j === i ? { ...c, ...patch } : c)) });
  const markCorrect = (i: number) => onChange({ ...value, choices: value.choices.map((c, j) => ({ ...c, isCorrect: j === i })) });

  return (
    <div className="flex flex-col gap-4">
      <Seg<string>
        items={[
          { value: "0", label: t("qedit.mcq") },
          { value: "1", label: t("qedit.tf") },
        ]}
        value={String(value.type)}
        onChange={(v) => onChange(v === "1" ? { ...emptyTf({ true: t("qedit.true"), false: t("qedit.false") }), prompt: value.prompt } : { ...emptyMcq(), prompt: value.prompt })}
        label={t("qedit.type")}
      />
      <Field label={t("qedit.prompt")}>
        <textarea className="inp" rows={2} value={value.prompt} onChange={(e) => onChange({ ...value, prompt: e.target.value })} maxLength={1000} placeholder="Before your flight, you need to ___ at the desk." />
      </Field>
      <div className="flex flex-col gap-2" role="radiogroup" aria-label={t("qedit.correct")}>
        <span className="lbl">{t("qedit.choicesHint")}</span>
        {value.choices.map((c, i) => (
          <div key={i} className="flex items-center gap-2">
            <button type="button" role="radio" aria-checked={c.isCorrect} aria-label={t("qedit.isCorrect", { n: i + 1 })} className={cx("btn sm ic", c.isCorrect ? "pri" : "sec")} onClick={() => markCorrect(i)}>
              <Icon name="check" size="s" />
            </button>
            <input className="inp min-w-0 flex-1" value={c.text} onChange={(e) => setChoice(i, { text: e.target.value })} maxLength={500} disabled={value.type === 1} aria-label={t("qedit.choiceN", { n: i + 1 })} />
            {value.type === 0 && value.choices.length > 2 ? (
              <button type="button" className="btn ghost sm ic" aria-label={t("qedit.removeChoice")} onClick={() => onChange({ ...value, choices: value.choices.filter((_, j) => j !== i) })}>
                <Icon name="x" size="s" />
              </button>
            ) : null}
          </div>
        ))}
        {value.type === 0 && value.choices.length < 6 ? (
          <button type="button" className="btn ghost sm" style={{ alignSelf: "flex-start" }} onClick={() => onChange({ ...value, choices: [...value.choices, { text: "", isCorrect: false }] })}>
            <Icon name="plus" size="s" />
            {t("qedit.moreChoice")}
          </button>
        ) : null}
      </div>
    </div>
  );
}
