"use client";

import { useState } from "react";

import { Icon, Seg, cx } from "@components/ui/kit";
import { apiGet } from "@lib/fetchJson";
import { ENGLISH_LANGUAGE_ID } from "@lib/contentLanguages";
import { useI18n } from "@lib/i18n/useI18n";
import type { VocabularyList, VocabularyWord } from "@models/redesign";

type Mode = "meaning" | "word" | "blank";
type Question = { word: VocabularyWord; prompt: string; options: string[]; answer: string };

const LEVELS = ["", "A1", "A2", "B1", "B2", "C1", "C2"] as const;
const ROUND = 10;
const POOL = 100; // the API's largest page

function shuffle<T>(items: T[]): T[] {
  const a = [...items];
  for (let i = a.length - 1; i > 0; i--) {
    const j = Math.floor(Math.random() * (i + 1));
    [a[i], a[j]] = [a[j], a[i]];
  }
  return a;
}

const escapeRe = (s: string) => s.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");

/** The example with the word blanked out, or null when the example does not contain the word as written. */
function blanked(w: VocabularyWord): string | null {
  if (!w.example) return null;
  const re = new RegExp(`\\b${escapeRe(w.word)}\\b`, "i");
  return re.test(w.example) ? w.example.replace(re, "_____") : null;
}

/** Ten questions from the pool; wrong options are other words of the same pool. */
function buildRound(pool: VocabularyWord[], mode: Mode): Question[] {
  const usable = mode === "blank" ? pool.filter((w) => blanked(w)) : pool;
  return shuffle(usable)
    .slice(0, ROUND)
    .map((w) => {
      const others = shuffle(pool.filter((o) => o.id !== w.id));
      const pick = (f: (o: VocabularyWord) => string, answer: string) =>
        shuffle([answer, ...[...new Set(others.map(f))].filter((x) => x !== answer).slice(0, 3)]);
      if (mode === "meaning") return { word: w, prompt: w.word, answer: w.meaning, options: pick((o) => o.meaning, w.meaning) };
      if (mode === "word") return { word: w, prompt: w.meaning, answer: w.word, options: pick((o) => o.word, w.word) };
      return { word: w, prompt: blanked(w)!, answer: w.word, options: pick((o) => o.word, w.word) };
    });
}

/** A short multiple-choice round over the public word list (no sign-in, nothing is saved). */
export default function VocabularyPractice() {
  const { t, num } = useI18n();
  const [level, setLevel] = useState<(typeof LEVELS)[number]>("A1");
  const [mode, setMode] = useState<Mode>("meaning");
  const [state, setState] = useState<"idle" | "loading" | "failed" | "few" | "run" | "done">("idle");
  const [questions, setQuestions] = useState<Question[]>([]);
  const [index, setIndex] = useState(0);
  const [picked, setPicked] = useState<string | null>(null);
  const [missed, setMissed] = useState<VocabularyWord[]>([]);

  async function start() {
    setState("loading");
    const query = (page: number) => `Vocabulary?${new URLSearchParams({ ...(level ? { level } : {}), languageId: String(ENGLISH_LANGUAGE_ID), page: String(page), pageSize: String(POOL) })}`;
    let list = await apiGet<VocabularyList>(query(1));
    const pages = list ? Math.ceil(list.totalCount / POOL) : 0;
    if (list && pages > 1) {
      const page = 1 + Math.floor(Math.random() * pages);
      if (page > 1) list = (await apiGet<VocabularyList>(query(page))) ?? list;
    }
    if (!list) return setState("failed");
    const round = buildRound(list.records, mode);
    if (round.length < 4) return setState("few");
    setQuestions(round);
    setIndex(0);
    setPicked(null);
    setMissed([]);
    setState("run");
  }

  function choose(option: string) {
    if (picked !== null) return;
    setPicked(option);
    const q = questions[index];
    if (option !== q.answer) setMissed((m) => [...m, q.word]);
  }

  const q = questions[index];
  const last = index === questions.length - 1;

  return (
    <div className="card flex flex-col gap-4" aria-live="polite">
      {state !== "run" ? (
        <>
          <div className="flex flex-col gap-2">
            <b className="sm">{t("vocabPractice.level")}</b>
            <div className="chips" role="radiogroup" aria-label={t("vocabPractice.level")}>
              {LEVELS.map((l) => (
                <button key={l || "all"} type="button" role="radio" aria-checked={level === l} className={cx("chip", level === l && "on")} onClick={() => setLevel(l)}>
                  {l ? <span className="lat ltr">{l}</span> : t("vocabPractice.all")}
                </button>
              ))}
            </div>
          </div>
          <div className="flex flex-col gap-2">
            <b className="sm">{t("vocabPractice.mode")}</b>
            <Seg<Mode>
              items={[
                { value: "meaning", label: t("vocabPractice.modeMeaning") },
                { value: "word", label: t("vocabPractice.modeWord") },
                { value: "blank", label: t("vocabPractice.modeBlank") },
              ]}
              value={mode}
              onChange={setMode}
              label={t("vocabPractice.mode")}
            />
          </div>
          {state === "done" ? (
            <div className="flex flex-col gap-2">
              <b className="h2">{t("vocabPractice.score", { score: num(questions.length - missed.length), total: num(questions.length) })}</b>
              {missed.length === 0 ? (
                <p className="sm">{t("vocabPractice.allRight")}</p>
              ) : (
                <>
                  <b className="sm">{t("vocabPractice.review")}</b>
                  <ul className="flex flex-col gap-1" style={{ listStyle: "none", padding: 0, margin: 0 }}>
                    {missed.map((w) => (
                      <li key={w.id} className="flex items-center flex-wrap gap-2" style={{ alignItems: "baseline" }}>
                        <b className="lat ltr" lang="en">
                          {w.word}
                        </b>
                        {w.ipa ? <span className="xs mut ltr">{w.ipa}</span> : null}
                        <span className="sm">{w.meaning}</span>
                      </li>
                    ))}
                  </ul>
                </>
              )}
            </div>
          ) : null}
          {state === "failed" ? <p className="sm" style={{ color: "var(--bad)" }}>{t("vocabPractice.failed")}</p> : null}
          {state === "few" ? <p className="sm" style={{ color: "var(--warn)" }}>{t("vocabPractice.tooFew")}</p> : null}
          <button type="button" className="btn pri" style={{ alignSelf: "flex-start" }} disabled={state === "loading"} onClick={() => void start()}>
            {state === "loading" ? t("vocabPractice.loading") : state === "done" ? t("vocabPractice.again") : t("vocabPractice.start")}
          </button>
        </>
      ) : (
        <>
          <span className="xs mut">{t("vocabPractice.progress", { n: num(index + 1), total: num(questions.length) })}</span>
          <span className="sm mut">{mode === "meaning" ? t("vocabPractice.qMeaning") : mode === "word" ? t("vocabPractice.qWord") : t("vocabPractice.qBlank")}</span>
          <p className={cx("h2", mode !== "word" && "lat ltr")} lang={mode === "word" ? "fa" : "en"} style={{ margin: 0, textAlign: mode === "word" ? undefined : "left" }}>
            {q.prompt}
          </p>
          <div className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-2">
            {q.options.map((o) => {
              const isAnswer = picked !== null && o === q.answer;
              const isWrongPick = picked === o && o !== q.answer;
              return (
                <button
                  key={o}
                  type="button"
                  className={cx("btn sec", mode !== "meaning" && "lat")}
                  lang={mode === "meaning" ? "fa" : "en"}
                  disabled={picked !== null && !isAnswer && !isWrongPick}
                  onClick={() => choose(o)}
                  style={{
                    justifyContent: "flex-start",
                    height: "auto",
                    minHeight: 46,
                    whiteSpace: "normal",
                    textAlign: "start",
                    ...(isAnswer ? { borderColor: "var(--ok)", background: "var(--ok-1)" } : {}),
                    ...(isWrongPick ? { borderColor: "var(--bad)", background: "var(--bad-1)" } : {}),
                  }}
                >
                  {isAnswer ? <Icon name="check" size="s" /> : null}
                  {o}
                </button>
              );
            })}
          </div>
          {picked !== null ? (
            <div className="flex items-center justify-between flex-wrap gap-2">
              <span className="sm" style={{ color: picked === q.answer ? "var(--ok)" : "var(--bad)" }}>
                {picked === q.answer ? t("vocabPractice.correct") : t("vocabPractice.wrong", { answer: q.answer })}
              </span>
              <button
                type="button"
                className="btn pri"
                onClick={() => {
                  if (last) setState("done");
                  else {
                    setIndex(index + 1);
                    setPicked(null);
                  }
                }}
              >
                {last ? t("vocabPractice.finish") : t("vocabPractice.next")}
              </button>
            </div>
          ) : null}
        </>
      )}
    </div>
  );
}
