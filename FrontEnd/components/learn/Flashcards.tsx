"use client";

import { useEffect, useMemo, useState } from "react";

import { speak } from "@components/classroom/Panels";
import { Icon, cx } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction } from "@lib/useApi";
import type { StudentWord } from "@models/redesign";

type Result = "again" | "hard" | "easy";

/**
 * Leitner flashcards over the student's word bank (WordBank/{id}/review moves the card between boxes).
 * `quick` shows the two-button variant used in the waiting room.
 */
export default function Flashcards({
  words,
  title,
  quick,
  onDone,
  onReviewed,
  dark,
}: {
  words: StudentWord[];
  title?: string;
  quick?: boolean;
  onDone?: () => void;
  onReviewed?: (id: number, result: Result) => void;
  dark?: boolean;
}) {
  const { t } = useI18n();
  const deck = useMemo(() => words.slice(0, 40), [words]);
  const [i, setI] = useState(0);
  const [flip, setFlip] = useState(false);
  const [known, setKnown] = useState(0);
  const { run, busy } = useAction();

  useEffect(() => {
    setI(0);
    setFlip(false);
    setKnown(0);
  }, [deck]);

  const w = deck[i];
  const done = i >= deck.length;

  async function answer(result: Result) {
    if (!w) return;
    await run(`WordBank/${w.id}/review`, "POST", { result }, undefined, { silent: true });
    onReviewed?.(w.id, result);
    if (result !== "again") setKnown((k) => k + 1);
    setFlip(false);
    setI((n) => n + 1);
  }

  if (deck.length === 0) return null;

  if (done) {
    return (
      <div className="card col gap-s" style={{ alignItems: "center", textAlign: "center", color: "var(--text)" }}>
        <span className="ico ok">
          <Icon name="check" />
        </span>
        <b className="h4">{t("flash.done")}</b>
        <span className="sm mut">
          {t("flash.knownOf", { known, total: deck.length })}
        </span>
        <div className="row gap-s">
          <button type="button" className="btn sec sm" onClick={() => { setI(0); setKnown(0); }}>
            {t("flash.again")}
          </button>
          {onDone ? (
            <button type="button" className="btn pri sm" onClick={onDone}>
              {t("flash.finish")}
            </button>
          ) : null}
        </div>
      </div>
    );
  }

  return (
    <div className="card col gap-m" style={{ width: "100%", textAlign: "start", color: "var(--text)" }}>
      <div className="row between">
        <b className="sm">{title ?? t("flash.title")}</b>
        <span className="xs mut num">
          {t("flash.progress", { current: i + 1, total: deck.length })}
        </span>
      </div>
      <button
        type="button"
        className="col gap-xs"
        style={{ alignItems: "center", padding: quick ? 24 : 36, borderRadius: 14, background: dark ? "var(--tile-2)" : "var(--paper)", width: "100%", minHeight: quick ? 120 : 180, justifyContent: "center" }}
        onClick={() => setFlip((f) => !f)}
        aria-label={flip ? t("flash.showWord") : t("flash.showMeaning")}
      >
        {flip ? (
          <>
            <span className="h2" style={{ color: "var(--ink)" }}>{w.meaning || "—"}</span>
            {w.example ? <span className="sm mut lat ltr">{w.example}</span> : null}
          </>
        ) : (
          <>
            <span className="lat ltr" style={{ fontSize: quick ? 26 : 32, fontWeight: 600, color: "var(--ink)" }}>
              {w.word}
            </span>
            {w.ipa ? <span className="xs mut lat ltr">{w.ipa}</span> : null}
            <span className="xs mut">{t("flash.tapToSee")}</span>
          </>
        )}
      </button>
      <div className="row gap-s">
        <button type="button" className="btn ghost sm ic" aria-label={t("flash.pronounce", { word: w.word })} onClick={() => speak(w.word)}>
          <Icon name="vol" size="s" />
        </button>
        {quick ? (
          <>
            <button type="button" className="btn sec sm grow" disabled={busy} onClick={() => void answer("again")}>
              {t("flash.didntKnow")}
            </button>
            <button type="button" className="btn soft sm grow" disabled={busy} onClick={() => void answer("easy")}>
              {t("flash.knew")}
            </button>
          </>
        ) : (
          <>
            <button type="button" className={cx("btn sm grow", "bad-o")} disabled={busy} onClick={() => void answer("again")}>
              {t("flash.again")}
            </button>
            <button type="button" className="btn sec sm grow" disabled={busy} onClick={() => void answer("hard")}>
              {t("flash.hard")}
            </button>
            <button type="button" className="btn soft sm grow" disabled={busy} onClick={() => void answer("easy")}>
              {t("flash.easy")}
            </button>
          </>
        )}
      </div>
    </div>
  );
}
