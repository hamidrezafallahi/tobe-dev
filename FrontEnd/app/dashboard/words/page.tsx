"use client";

import { useMemo, useState, type FormEvent } from "react";

import Flashcards from "@components/learn/Flashcards";
import { speak } from "@components/classroom/Panels";
import ContentLanguageSelect, { useContentLanguages } from "@components/ui/ContentLanguageSelect";
import { ENGLISH_LANGUAGE_ID } from "@lib/contentLanguages";
import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Empty, ErrorNote, Field, Icon, Kpi, LoadingCards, PageHead, Pill, SearchBox, Seg } from "@components/ui/kit";
import { Modal } from "@components/ui/overlay";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import type { StudentWord, WordBank } from "@models/redesign";

type Filter = "all" | "due" | "mastered";
type Draft = { id?: number; word: string; meaning: string; ipa: string; example: string };
const EMPTY: Draft = { word: "", meaning: "", ipa: "", example: "" };
/** Leitner box 0–5 → label key. */
const BOX_KEY: MessageKey[] = ["words.box.new", "words.box.learning", "words.box.learning", "words.box.almost", "words.box.almost", "words.box.known"];

/** Leitner word bank: words pinned in class are saved here automatically; students can add their own. */
export default function WordsPage() {
  const { t, num, fmtDayDate, relDay } = useI18n();
  const { data, isLoading, error, refetch } = useApi<WordBank>("WordBank?take=500", { id: "wordbank-all" });
  const { run, busy } = useAction();
  const [filter, setFilter] = useState<Filter>("all");
  const [languageId, setLanguageId] = useState(0);
  const languages = useContentLanguages().data;
  const [q, setQ] = useState("");
  const [reviewing, setReviewing] = useState(false);
  const [draft, setDraft] = useState<Draft | null>(null);

  const items = useMemo(() => (data?.items ?? []).filter((w) => !languageId || (w.languageId ?? ENGLISH_LANGUAGE_ID) === languageId), [data, languageId]);
  const due = items.filter((w) => w.isDue);
  const rows = useMemo(() => {
    const term = q.trim().toLowerCase();
    return items
      .filter((w) => (filter === "due" ? w.isDue : filter === "mastered" ? w.box >= 5 : true))
      .filter((w) => !term || w.word.toLowerCase().includes(term) || (w.meaning ?? "").includes(term));
  }, [items, filter, q]);

  async function save(e: FormEvent) {
    e.preventDefault();
    if (!draft?.word.trim()) return;
    const body = { word: draft.word.trim(), meaning: draft.meaning.trim() || null, ipa: draft.ipa.trim() || null, example: draft.example.trim() || null };
    const r = draft.id ? await run(`WordBank/${draft.id}`, "PUT", body, t("words.updated")) : await run("WordBank", "POST", body, t("words.added"));
    if (r.ok) {
      setDraft(null);
      void refetch();
    }
  }
  async function remove(w: StudentWord) {
    if (!window.confirm(t("words.confirmDelete", { word: w.word }))) return;
    const r = await run(`WordBank/${w.id}`, "DELETE", undefined, t("words.deleted"));
    if (r.ok) void refetch();
  }

  return (
    <DashShell title={t("words.title")}>
      <PageHead
        title={t("words.title")}
        sub={t("words.sub")}
        actions={
          <>
            <button type="button" className="btn sec" onClick={() => setDraft({ ...EMPTY })}>
              <Icon name="plus" size="s" />
              {t("words.new")}
            </button>
            <button type="button" className="btn pri" disabled={!due.length} onClick={() => setReviewing(true)}>
              <Icon name="repeat" size="s" />
              {due.length ? t("words.reviewN", { count: due.length }) : t("words.review")}
            </button>
          </>
        }
      />
      {isLoading ? (
        <LoadingCards n={3} />
      ) : error ? (
        <ErrorNote text={error} onRetry={() => void refetch()} />
      ) : (
        <>
          <div className="grid grid-cols-2 gap-3 sm:gap-5 sm:grid-cols-4">
            <Kpi label={t("words.all")} value={num(data?.stats.total ?? 0)} icon="words" />
            <Kpi label={t("words.dueToday")} value={num(data?.stats.dueCount ?? 0)} icon="repeat" tone="warn" />
            <Kpi label={t("words.mastered")} value={num(data?.stats.masteredCount ?? 0)} icon="checkC" tone="ok" />
            <Kpi label={t("words.addedWeek")} value={num(data?.stats.addedThisWeek ?? 0)} icon="plus" tone="navy" />
          </div>

          {reviewing && due.length ? (
            <div style={{ maxWidth: 560, width: "100%", marginInline: "auto" }}>
              <Flashcards
                words={due}
                title={t("words.todayReview")}
                onDone={() => {
                  setReviewing(false);
                  void refetch();
                }}
              />
            </div>
          ) : null}

          {!data?.items.length ? (
            <Empty icon="words" title={t("words.emptyT")} text={t("words.emptyS")} action={<button type="button" className="btn pri" onClick={() => setDraft({ ...EMPTY })}>{t("words.addWord")}</button>} />
          ) : (
            <section className="flex flex-col gap-4">
              <div className="toolbar">
                    <ContentLanguageSelect value={languageId} onChange={setLanguageId} languages={languages} allowAll />
                <SearchBox value={q} onChange={setQ} placeholder={t("words.search")} className="search" />
                <Seg<Filter>
                  items={[
                    { value: "all", label: t("words.filterAll"), count: items.length },
                    { value: "due", label: t("words.filterDue"), count: due.length },
                    { value: "mastered", label: t("words.filterKnown"), count: data?.stats.masteredCount ?? 0 },
                  ]}
                  value={filter}
                  onChange={setFilter}
                  label={t("words.filterLabel")}
                />
              </div>
              <DataTable
                rows={rows}
                rowKey={(w) => w.id}
                empty={<p className="sm mut">{t("words.noneFilter")}</p>}
                columns={[
                  {
                    header: t("words.colWord"),
                    cell: (w) => (
                      <span className="flex items-center gap-2">
                        <button type="button" className="btn ghost xs ic" aria-label={t("words.pronounce", { word: w.word })} onClick={() => speak(w.word)}>
                          <Icon name="vol" size="s" />
                        </button>
                        <span className="flex flex-col gap-3" style={{ gap: 0 }}>
                          <b className="lat ltr" style={{ textAlign: "start" }}>
                            {w.word}
                          </b>
                          {w.ipa ? <span className="xs mut lat ltr">{w.ipa}</span> : null}
                        </span>
                      </span>
                    ),
                  },
                  { header: t("words.colMeaning"), cell: (w) => <span className="sm">{w.meaning || "—"}</span> },
                  { header: t("words.colExample"), hideOnCard: true, cell: (w) => (w.example ? <span className="xs lat ltr" style={{ fontStyle: "italic" }}>{w.example}</span> : <span className="faint">—</span>) },
                  {
                    header: t("words.colStatus"),
                    cell: (w) => (w.isDue ? <Pill tone="warn">{t("words.reviewToday")}</Pill> : <Pill tone={w.box >= 5 ? "ok" : "teal"}>{t(BOX_KEY[Math.min(5, Math.max(0, w.box))])}</Pill>),
                  },
                  { header: t("words.colNext"), cell: (w) => <span className="xs mut">{w.isDue ? t("words.today") : relDay(w.dueAt)}</span> },
                  { header: t("words.colAdded"), hideOnCard: true, cell: (w) => <span className="xs mut">{fmtDayDate(w.createdAt)}{w.sourceSessionId ? t("words.inClass") : ""}</span> },
                  {
                    header: "",
                    end: true,
                    cell: (w) => (
                      <span className="flex items-center gap-1" style={{ justifyContent: "flex-end" }}>
                        <button type="button" className="btn ghost xs ic" aria-label={t("words.edit", { word: w.word })} onClick={() => setDraft({ id: w.id, word: w.word, meaning: w.meaning ?? "", ipa: w.ipa ?? "", example: w.example ?? "" })}>
                          <Icon name="edit" size="s" />
                        </button>
                        <button type="button" className="btn ghost xs ic" aria-label={t("words.delete", { word: w.word })} onClick={() => void remove(w)} style={{ color: "var(--bad)" }}>
                          <Icon name="trash" size="s" />
                        </button>
                      </span>
                    ),
                  },
                ]}
              />
            </section>
          )}
        </>
      )}

      <Modal
        open={draft !== null}
        onClose={() => setDraft(null)}
        title={draft?.id ? t("words.editTitle") : t("words.new")}
        footer={
          <>
            <button type="button" className="btn ghost" onClick={() => setDraft(null)}>
              {t("common.cancel")}
            </button>
            <button type="submit" form="word-form" className="btn pri" disabled={busy || !draft?.word.trim()}>
              {t("common.save")}
            </button>
          </>
        }
      >
        {draft ? (
          <form id="word-form" className="flex flex-col gap-4" onSubmit={(e) => void save(e)}>
            <Field label={t("words.wordLabel")}>
              <input className="inp lat ltr" value={draft.word} onChange={(e) => setDraft({ ...draft, word: e.target.value })} maxLength={120} required disabled={Boolean(draft.id)} autoFocus />
            </Field>
            <Field label={t("words.meaning")} optional>
              <input className="inp" value={draft.meaning} onChange={(e) => setDraft({ ...draft, meaning: e.target.value })} maxLength={300} />
            </Field>
            <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
              <Field label={t("words.ipa")} optional>
                <input className="inp lat ltr" value={draft.ipa} onChange={(e) => setDraft({ ...draft, ipa: e.target.value })} maxLength={120} placeholder="/ˈwɜːd/" />
              </Field>
              <Field label={t("words.example")} optional>
                <input className="inp lat ltr" value={draft.example} onChange={(e) => setDraft({ ...draft, example: e.target.value })} maxLength={300} />
              </Field>
            </div>
          </form>
        ) : null}
      </Modal>
    </DashShell>
  );
}
