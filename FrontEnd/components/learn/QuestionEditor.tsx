"use client";

import { Field, Icon, Seg, cx } from "@components/ui/kit";

export type DraftChoice = { text: string; isCorrect: boolean };
export type DraftQuestion = { type: 0 | 1; prompt: string; choices: DraftChoice[] };

export const emptyMcq = (): DraftQuestion => ({ type: 0, prompt: "", choices: [{ text: "", isCorrect: true }, { text: "", isCorrect: false }, { text: "", isCorrect: false }] });
export const emptyTf = (): DraftQuestion => ({ type: 1, prompt: "", choices: [{ text: "درست", isCorrect: true }, { text: "نادرست", isCorrect: false }] });

/** Returns a Persian error, or null when the question can be saved. */
export function questionError(q: DraftQuestion): string | null {
  if (!q.prompt.trim()) return "متن سؤال را بنویسید.";
  const filled = q.choices.filter((c) => c.text.trim());
  if (filled.length < 2) return "حداقل دو گزینه لازم است.";
  if (!filled.some((c) => c.isCorrect)) return "گزینهٔ درست را مشخص کنید.";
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
  const setChoice = (i: number, patch: Partial<DraftChoice>) => onChange({ ...value, choices: value.choices.map((c, j) => (j === i ? { ...c, ...patch } : c)) });
  const markCorrect = (i: number) => onChange({ ...value, choices: value.choices.map((c, j) => ({ ...c, isCorrect: j === i })) });

  return (
    <div className="col gap-m">
      <Seg<string>
        items={[
          { value: "0", label: "چندگزینه‌ای" },
          { value: "1", label: "درست / نادرست" },
        ]}
        value={String(value.type)}
        onChange={(v) => onChange(v === "1" ? { ...emptyTf(), prompt: value.prompt } : { ...emptyMcq(), prompt: value.prompt })}
        label="نوع سؤال"
      />
      <Field label="متن سؤال">
        <textarea className="inp" rows={2} value={value.prompt} onChange={(e) => onChange({ ...value, prompt: e.target.value })} maxLength={1000} placeholder="Before your flight, you need to ___ at the desk." />
      </Field>
      <div className="col gap-s" role="radiogroup" aria-label="گزینهٔ درست">
        <span className="lbl">گزینه‌ها · گزینهٔ درست را علامت بزنید</span>
        {value.choices.map((c, i) => (
          <div key={i} className="row gap-s">
            <button type="button" role="radio" aria-checked={c.isCorrect} aria-label={`گزینهٔ ${i + 1} درست است`} className={cx("btn sm ic", c.isCorrect ? "pri" : "sec")} onClick={() => markCorrect(i)}>
              <Icon name="check" size="s" />
            </button>
            <input className="inp grow" value={c.text} onChange={(e) => setChoice(i, { text: e.target.value })} maxLength={500} disabled={value.type === 1} aria-label={`گزینهٔ ${i + 1}`} />
            {value.type === 0 && value.choices.length > 2 ? (
              <button type="button" className="btn ghost sm ic" aria-label="حذف گزینه" onClick={() => onChange({ ...value, choices: value.choices.filter((_, j) => j !== i) })}>
                <Icon name="x" size="s" />
              </button>
            ) : null}
          </div>
        ))}
        {value.type === 0 && value.choices.length < 6 ? (
          <button type="button" className="btn ghost sm" style={{ alignSelf: "flex-start" }} onClick={() => onChange({ ...value, choices: [...value.choices, { text: "", isCorrect: false }] })}>
            <Icon name="plus" size="s" />
            گزینهٔ دیگر
          </button>
        ) : null}
      </div>
    </div>
  );
}
