"use client";

import { useMemo, useState } from "react";

import ContentLanguageSelect, { useContentLanguages } from "@components/ui/ContentLanguageSelect";
import { ENGLISH_LANGUAGE_ID, languageName } from "@lib/contentLanguages";
import { Field, Icon, Lvl, Pill, SearchBox, Seg, cx } from "@components/ui/kit";
import { Modal } from "@components/ui/overlay";
import { useDebouncedValue } from "@hooks/useDebouncedValue";
import { fa } from "@lib/fa";
import { useApi } from "@lib/useApi";
import { CEFR_LEVELS } from "@models/index";
import type { GrammarListItem, SessionVocabulary, VocabularyList, VocabularyWord } from "@models/redesign";

export type PinKind = "word" | "grammar";
export type NewWord = { languageId: number; word: string; ipa: string; partOfSpeech: string; meaning: string; example: string; saveToBank: boolean };
export type NewGrammar = { languageId: number; title: string; level: string; summary: string; contentMd: string };

const isLatin = (s: string) => /[A-Za-z]/.test(s) && !/[؀-ۿ]/.test(s);
const norm = (s: string) => s.trim().toLowerCase();
const blankWord = (word: string, languageId: number): NewWord => ({ word, languageId, ipa: "", partOfSpeech: "", meaning: "", example: "", saveToBank: true });
const blankGrammar = (title: string, level: string, languageId: number): NewGrammar => ({ title, level, languageId, summary: "", contentMd: "" });

/**
 * Teacher's pin dialog: choose word or grammar, search what is already saved and pin it; only when it is not there,
 * write a new one (a new word can also go into the word list, a new lesson is kept as the teacher's grammar draft).
 */
export function PinModal({
  kind,
  onKind,
  onClose,
  pinnedWords,
  pinnedLessonIds,
  classLevel,
  busy,
  onPinWord,
  onNewWord,
  onPinGrammar,
  onNewGrammar,
}: {
  kind: PinKind;
  onKind: (k: PinKind) => void;
  onClose: () => void;
  /** Words already pinned in this session (shown as pinned in the results). */
  pinnedWords: SessionVocabulary[];
  pinnedLessonIds: number[];
  /** Default level of a new lesson and the level listed first. */
  classLevel?: string | null;
  busy: boolean;
  onPinWord: (w: VocabularyWord) => void;
  onNewWord: (w: NewWord) => void;
  onPinGrammar: (lesson: GrammarListItem) => void;
  onNewGrammar: (g: NewGrammar) => void;
}) {
  const [languageId, setLanguageId] = useState(ENGLISH_LANGUAGE_ID);
  const languages = useContentLanguages().data;
  const [wordQ, setWordQ] = useState("");
  const [grammarQ, setGrammarQ] = useState("");
  const [wordForm, setWordForm] = useState<NewWord | null>(null);
  const [grammarForm, setGrammarForm] = useState<NewGrammar | null>(null);

  const level = classLevel && (CEFR_LEVELS as readonly string[]).includes(classLevel) ? classLevel : "B1";

  // Words: server search over the whole word list (published words and drafts).
  const wordTerm = useDebouncedValue(wordQ.trim(), 300);
  const wordUrl = kind === "word" && wordTerm ? `Vocabulary/admin?q=${encodeURIComponent(wordTerm)}&pageSize=8${languageId ? `&languageId=${languageId}` : ""}` : null;
  const wordRes = useApi<VocabularyList>(wordUrl, { id: wordUrl ?? "pin-word-search" });
  const wordRows = wordTerm ? wordRes.currentData?.records ?? [] : [];
  const pinnedSet = useMemo(() => new Set(pinnedWords.map((w) => `${w.languageId ?? ENGLISH_LANGUAGE_ID}:${norm(w.word)}`)), [pinnedWords]);
  const exactWord = wordRows.some((w) => (w.languageId ?? ENGLISH_LANGUAGE_ID) === (languageId || ENGLISH_LANGUAGE_ID) && norm(w.word) === norm(wordTerm));
  const searchingWord = Boolean(wordTerm) && (wordRes.isLoading || wordRes.isFetching || wordTerm !== wordQ.trim());

  // Grammar: the lessons this teacher can use (published + own drafts), filtered here.
  const lessonsRes = useApi<GrammarListItem[]>(kind === "grammar" ? "Grammar/admin/all" : null, { id: "grammar-admin" });
  const lessons = useMemo(() => {
    const term = norm(grammarQ);
    const all = (lessonsRes.data ?? []).filter((l) => !languageId || (l.languageId ?? ENGLISH_LANGUAGE_ID) === languageId);
    const hits = term
      ? all.filter((l) => norm(l.title).includes(term) || norm(l.slug.replace(/-/g, " ")).includes(term) || norm(l.summary).includes(term))
      : [...all].sort((a, b) => Number(b.level === level) - Number(a.level === level));
    return hits.slice(0, 30);
  }, [lessonsRes.data, grammarQ, level, languageId]);

  const wordInvalid = !wordForm || !wordForm.word.trim() || (wordForm.saveToBank && !wordForm.meaning.trim());
  const grammarInvalid = !grammarForm || !grammarForm.title.trim() || !grammarForm.summary.trim();

  const footer =
    kind === "word" && wordForm ? (
      <>
        <button type="button" className="btn sec min-w-0 flex-1" onClick={() => setWordForm(null)}>
          بازگشت به جستجو
        </button>
        <button type="button" className="btn pri min-w-0 flex-1" disabled={busy || wordInvalid} onClick={() => wordForm && onNewWord(wordForm)}>
          سنجاق برای همه
        </button>
      </>
    ) : kind === "grammar" && grammarForm ? (
      <>
        <button type="button" className="btn sec min-w-0 flex-1" onClick={() => setGrammarForm(null)}>
          بازگشت به جستجو
        </button>
        <button type="button" className="btn pri min-w-0 flex-1" disabled={busy || grammarInvalid} onClick={() => grammarForm && onNewGrammar(grammarForm)}>
          ذخیره و سنجاق برای همه
        </button>
      </>
    ) : (
      <button type="button" className="btn sec min-w-0 flex-1" onClick={onClose}>
        بستن
      </button>
    );

  return (
    <Modal open onClose={onClose} title="سنجاق برای کلاس" footer={footer}>
      <Seg<PinKind>
        items={[
          { value: "word", label: "واژه" },
          { value: "grammar", label: "گرامر" },
        ]}
        value={kind}
        onChange={onKind}
        label="چه چیزی سنجاق شود؟"
      />

      {kind === "word" ? (
        wordForm ? (
          <div className="fgrid">
            <div className="full">
              <ContentLanguageSelect value={wordForm.languageId} onChange={(id) => setWordForm((current) => current && { ...current, languageId: id })} languages={languages} allowAdd disabled={busy} />
            </div>
            <Field label="واژه">
              <input className="inp" dir="auto" value={wordForm.word} onChange={(e) => setWordForm({ ...wordForm, word: e.target.value })} maxLength={80} autoFocus />
            </Field>
            <Field label="تلفظ (IPA)" optional>
              <input className="inp ltr lat" value={wordForm.ipa} onChange={(e) => setWordForm({ ...wordForm, ipa: e.target.value })} placeholder="/aɪˈtɪn.ər.ər.i/" maxLength={80} />
            </Field>
            <Field label="نوع کلمه" optional>
              <input className="inp ltr" value={wordForm.partOfSpeech} onChange={(e) => setWordForm({ ...wordForm, partOfSpeech: e.target.value })} placeholder="noun" maxLength={30} />
            </Field>
            <Field label="معنی" optional={!wordForm.saveToBank}>
              <input className="inp" value={wordForm.meaning} onChange={(e) => setWordForm({ ...wordForm, meaning: e.target.value })} maxLength={300} />
            </Field>
            <div className="full">
              <Field label="مثال" optional>
                <input className="inp" dir="auto" value={wordForm.example} onChange={(e) => setWordForm({ ...wordForm, example: e.target.value })} maxLength={300} />
              </Field>
            </div>
            <label className="full flex items-center gap-2 sm" style={{ alignItems: "flex-start" }}>
              <input type="checkbox" checked={wordForm.saveToBank} onChange={(e) => setWordForm({ ...wordForm, saveToBank: e.target.checked })} style={{ marginTop: 4 }} />
              <span>
                در فهرست واژه‌ها هم ذخیره شود
                <span className="xs mut" style={{ display: "block" }}>
                  دفعهٔ بعد با جستجو پیدا می‌شود. تا تأیید پذیرش پیش‌نویس است؛ برای ذخیره، معنی لازم است.
                </span>
              </span>
            </label>
          </div>
        ) : (
          <div className="flex flex-col gap-2">
            <ContentLanguageSelect value={languageId} onChange={setLanguageId} languages={languages} allowAll />
            <SearchBox value={wordQ} onChange={setWordQ} placeholder="جستجو در واژه‌های ذخیره‌شده…" />
            {!wordTerm ? (
              <button type="button" className="btn sec sm self-start" onClick={() => setWordForm(blankWord("", languageId || ENGLISH_LANGUAGE_ID))}>
                <Icon name="plus" size="s" /> واژهٔ تازه
              </button>
            ) : wordRes.error ? (
              <p className="xs" style={{ color: "var(--bad)" }}>جستجو ممکن نشد؛ دوباره تلاش کنید.</p>
            ) : (
              <div className="flex flex-col gap-1" aria-live="polite" aria-busy={searchingWord}>
                {wordRows.map((w) => {
                  const already = pinnedSet.has(`${w.languageId ?? ENGLISH_LANGUAGE_ID}:${norm(w.word)}`);
                  return (
                    <div key={w.id} className="flex items-center gap-2" style={{ padding: "8px 10px", border: "1px solid var(--line-2)", borderRadius: 12 }}>
                      <span className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 2, minWidth: 0 }}>
                        <span className="flex items-center gap-1 flex-wrap">
                          <b className="lat" dir="auto">{w.word}</b>
                          <span className="xs mut">{languageName(languages ?? [], w.languageId)}</span>
                          {w.level ? <Lvl level={w.level} /> : null}
                          {w.isPublished === false ? <Pill>پیش‌نویس</Pill> : null}
                        </span>
                        {w.ipa || w.partOfSpeech ? <span className="xs mut lat ltr" style={{ textAlign: "start" }}>{[w.ipa, w.partOfSpeech].filter(Boolean).join(" · ")}</span> : null}
                        <span className="xs">{w.meaning}</span>
                      </span>
                      <button type="button" className={cx("btn xs", already ? "soft" : "pri")} disabled={busy || already} onClick={() => onPinWord(w)}>
                        <Icon name={already ? "check" : "bookmark"} size="s" />
                        {already ? "سنجاق شده" : "سنجاق"}
                      </button>
                    </div>
                  );
                })}
                {!searchingWord && wordRows.length === 0 ? <p className="xs mut">«{wordTerm}» در فهرست واژه‌ها نیست.</p> : null}
                {!searchingWord && !exactWord ? (
                  <button type="button" className="btn sec sm" style={{ alignSelf: "flex-start" }} onClick={() => setWordForm(blankWord(isLatin(wordTerm) ? wordTerm : "", languageId || ENGLISH_LANGUAGE_ID))}>
                    <Icon name="plus" size="s" />
                    {isLatin(wordTerm) ? <>واژهٔ تازه: <span className="lat ltr">{wordTerm}</span></> : "واژهٔ تازه"}
                  </button>
                ) : null}
              </div>
            )}
          </div>
        )
      ) : grammarForm ? (
        <div className="flex flex-col gap-4">
          <ContentLanguageSelect value={grammarForm.languageId} onChange={(id) => setGrammarForm((current) => current && { ...current, languageId: id })} languages={languages} allowAdd disabled={busy} />
          <div className="fgrid">
            <Field label="عنوان درس">
              <input className={cx("inp", isLatin(grammarForm.title) && "ltr")} value={grammarForm.title} onChange={(e) => setGrammarForm({ ...grammarForm, title: e.target.value })} maxLength={200} placeholder="Present perfect" autoFocus />
            </Field>
            <Field label="سطح">
              <select className="inp" value={grammarForm.level} onChange={(e) => setGrammarForm({ ...grammarForm, level: e.target.value })}>
                {CEFR_LEVELS.map((l) => (
                  <option key={l} value={l}>
                    {l}
                  </option>
                ))}
              </select>
            </Field>
          </div>
          <Field label="توضیح کوتاه" hint="کِی و چرا به کار می‌رود؛ همین در کارت کلاس و «گرامر من» دیده می‌شود.">
            <textarea className="inp" rows={2} value={grammarForm.summary} onChange={(e) => setGrammarForm({ ...grammarForm, summary: e.target.value })} maxLength={500} />
          </Field>
          <Field label="ساختار و مثال‌ها" optional hint="Markdown؛ مثلاً «> have + past participle» و فهرست مثال‌ها با «- ».">
            <textarea className="inp" rows={5} dir="auto" value={grammarForm.contentMd} onChange={(e) => setGrammarForm({ ...grammarForm, contentMd: e.target.value })} style={{ fontFamily: "'IBM Plex Mono',monospace", fontSize: 13 }} />
          </Field>
          <p className="xs mut">درس به‌صورت پیش‌نویس در بخش «گرامر» پنل شما ذخیره می‌شود تا بعد از کلاس کاملش کنید.</p>
        </div>
      ) : (
        <div className="flex flex-col gap-2">
          <ContentLanguageSelect value={languageId} onChange={setLanguageId} languages={languages} allowAll />
          <SearchBox value={grammarQ} onChange={setGrammarQ} placeholder="جستجو در درس‌های گرامر…" />
          {lessonsRes.isLoading ? (
            <p className="xs mut">در حال دریافت درس‌ها…</p>
          ) : lessonsRes.error ? (
            <p className="xs" style={{ color: "var(--bad)" }}>دریافت درس‌ها ممکن نشد؛ دوباره تلاش کنید.</p>
          ) : (
            <div className="flex flex-col gap-1" style={{ maxHeight: 340, overflow: "auto" }} aria-live="polite">
              {lessons.map((l) => {
                const already = pinnedLessonIds.includes(l.id);
                return (
                  <div key={l.id} className="flex items-center gap-2" style={{ padding: "8px 10px", border: "1px solid var(--line-2)", borderRadius: 12 }}>
                    <span className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 2, minWidth: 0 }}>
                      <span className="flex items-center gap-1 flex-wrap">
                        <Lvl level={l.level} />
                        <span className="xs mut">{languageName(languages ?? [], l.languageId)}</span>
                        <b className={cx("sm", isLatin(l.title) && "lat ltr")}>{l.title}</b>
                        {l.isPublished ? null : <Pill>پیش‌نویس</Pill>}
                      </span>
                      <span className="xs mut clamp2">{l.summary}</span>
                    </span>
                    <button type="button" className={cx("btn xs", already ? "soft" : "pri")} disabled={busy || already} onClick={() => onPinGrammar(l)}>
                      <Icon name={already ? "check" : "bookmark"} size="s" />
                      {already ? "سنجاق شده" : "سنجاق"}
                    </button>
                  </div>
                );
              })}
              {lessons.length === 0 ? <p className="xs mut">{grammarQ.trim() ? `درسی با «${grammarQ.trim()}» پیدا نشد.` : "هنوز درس گرامری ذخیره نشده است."}</p> : null}
            </div>
          )}
          {!lessonsRes.isLoading && !lessonsRes.error ? (
            <div className="flex items-center justify-between flex-wrap gap-2">
              <span className="xs mut">{fa(lessons.length)} درس در دسترس</span>
              <button type="button" className="btn sec sm" onClick={() => setGrammarForm(blankGrammar(grammarQ.trim(), level, languageId || ENGLISH_LANGUAGE_ID))}>
                <Icon name="plus" size="s" />
                {grammarQ.trim() && lessons.length === 0 ? `درس تازه: ${grammarQ.trim()}` : "درس تازه"}
              </button>
            </div>
          ) : null}
        </div>
      )}
    </Modal>
  );
}
