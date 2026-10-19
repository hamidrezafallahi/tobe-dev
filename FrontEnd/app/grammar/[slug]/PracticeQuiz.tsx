"use client";

import { useState } from "react";

import { Icon, cx } from "@components/ui/kit";
import { fa } from "@lib/fa";
import type { GrammarPractice } from "@models/redesign";

const isLatin = (s: string) => /[A-Za-z]/.test(s) && !/[؀-ۿ]/.test(s);

/** Inline practice: tap an answer for instant feedback, then move on. */
export default function PracticeQuiz({ questions }: { questions: GrammarPractice[] }) {
  const [i, setI] = useState(0);
  const [answers, setAnswers] = useState<Record<number, number>>({});
  const q = questions[i];
  const picked = answers[q.id];
  const answered = picked !== undefined;
  const correct = answered && picked === q.correctIndex;
  const score = questions.filter((x) => answers[x.id] === x.correctIndex).length;
  const finished = Object.keys(answers).length === questions.length;

  return (
    <section className="card col gap-m" aria-labelledby="practice-title">
      <div className="row between">
        <b className="h3" id="practice-title">
          تمرین سریع
        </b>
        <span className="xs mut">
          سؤال {fa(i + 1)} از {fa(questions.length)}
        </span>
      </div>
      <p className={cx(isLatin(q.prompt) && "lat ltr")} style={{ fontSize: 18 }}>
        {q.prompt}
      </p>
      <div className="opts" style={{ ["--c" as string]: Math.min(3, q.options.length) }} role="radiogroup" aria-label="گزینه‌ها">
        {q.options.map((o, k) => {
          const isPicked = picked === k;
          const showRight = answered && k === q.correctIndex;
          const showWrong = answered && isPicked && k !== q.correctIndex;
          return (
            <button
              key={k}
              type="button"
              role="radio"
              aria-checked={isPicked}
              className={cx("opt-c", showRight && "right", showWrong && "wrong", !answered && isPicked && "on")}
              onClick={() => !answered && setAnswers((a) => ({ ...a, [q.id]: k }))}
              disabled={answered && !isPicked && !showRight}
            >
              <span className="rad" />
              <span className={cx(isLatin(o) && "lat ltr")}>{o}</span>
            </button>
          );
        })}
      </div>
      {answered ? (
        <div className={cx("note", !correct && "bad")} role="status">
          <Icon name={correct ? "checkC" : "info"} />
          <span className="sm">{q.explanation || (correct ? "درست است." : "نه کاملاً؛ گزینهٔ سبز درست است.")}</span>
        </div>
      ) : null}
      <div className="row between">
        <span className="xs mut">{finished ? `امتیاز شما: ${fa(score)} از ${fa(questions.length)}` : ""}</span>
        <span className="row gap-s">
          {i > 0 ? (
            <button type="button" className="btn ghost sm" onClick={() => setI(i - 1)}>
              <Icon name="arrowR" size="s" />
              قبلی
            </button>
          ) : null}
          {i < questions.length - 1 ? (
            <button type="button" className="btn sec sm" onClick={() => setI(i + 1)} disabled={!answered}>
              سؤال بعد
              <Icon name="arrowL" size="s" />
            </button>
          ) : finished ? (
            <button
              type="button"
              className="btn sec sm"
              onClick={() => {
                setAnswers({});
                setI(0);
              }}
            >
              <Icon name="rotate" size="s" />
              دوباره
            </button>
          ) : null}
        </span>
      </div>
    </section>
  );
}
