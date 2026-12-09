"use client";

import Link from "next/link";
import { useMemo, useState } from "react";

import { ListNavigation } from "@components/ui/ResponsiveList";
import { usePagedApi } from "@lib/usePagedApi";
import ContentLanguageSelect, { useContentLanguages } from "@components/ui/ContentLanguageSelect";
import { ENGLISH_LANGUAGE_ID, languageName } from "@lib/contentLanguages";
import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Chips, Empty, ErrorNote, Field, Icon, LoadingCards, Lvl, PageHead, Pill, SearchBox, Seg, Switch } from "@components/ui/kit";
import { Drawer, Modal } from "@components/ui/overlay";
import { useDebouncedValue } from "@hooks/useDebouncedValue";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import { vocabularyQuery } from "@lib/vocabulary";
import type { VocabularyList, VocabularyWord } from "@models/redesign";
import { useAppSelector } from "@store/index";

const LEVELS = ["A1", "A2", "B1", "B2", "C1", "C2"] as const;
const WORD_MAX = 80;
const MEANING_MAX = 300;
const IPA_MAX = 80;
const POS_MAX = 30;
const EXAMPLE_MAX = 400;

type Draft = {
  id: number | null;
  word: string;
  meaning: string;
  ipa: string;
  partOfSpeech: string;
  example: string;
  level: string;
  languageId: number;
  isPublished: boolean;
  canEdit: boolean;
};

const EMPTY: Draft = { id: null, word: "", meaning: "", ipa: "", partOfSpeech: "", example: "", level: "", languageId: ENGLISH_LANGUAGE_ID, isPublished: true, canEdit: true };

const toDraft = (w: VocabularyWord): Draft => ({
  id: w.id,
  word: w.word,
  meaning: w.meaning,
  ipa: w.ipa ?? "",
  partOfSpeech: w.partOfSpeech ?? "",
  example: w.example ?? "",
  level: w.level ?? "",
  languageId: w.languageId ?? ENGLISH_LANGUAGE_ID,
  isPublished: w.isPublished !== false,
  canEdit: Boolean(w.canEdit),
});

/**
 * The word list behind the public /vocabulary page and the classroom pin search. Staff add, edit, publish and delete
 * any word; teachers see every word, add drafts and edit their own drafts (like grammar lessons).
 */
export default function VocabularyAdminPage() {
  const { t } = useI18n();
  const [languageId, setLanguageId] = useState(ENGLISH_LANGUAGE_ID);
  const role = useAppSelector((s) => s.auth.role);
  const staff = hasStaffAccess(role);
  const canAuthor = staff || role === "Teacher";
  const languages = useContentLanguages(canAuthor).data;
  const [search, setSearch] = useState("");
  const [level, setLevel] = useState("");
  const [show, setShow] = useState<"all" | "drafts">("all");
  const [draft, setDraft] = useState<Draft | null>(null);
  const [toDelete, setToDelete] = useState<VocabularyWord | null>(null);
  const term = useDebouncedValue(search.trim(), 350);
  const url = canAuthor ? `Vocabulary/admin?${vocabularyQuery(term, level, undefined, languageId)}${show === "drafts" ? "&drafts=true" : ""}` : null;
  const list = usePagedApi<VocabularyWord, VocabularyList>(url, { keyOf: row => row.id });
  const { run, busy } = useAction();

  const rows = list.rows;

  const chips = useMemo(() => {
    const counts = list.data?.levelCounts ?? [];
    const byLevel = new Map(counts.map((c) => [c.level ?? "", c.count]));
    return [
      { value: "", label: t("vadmin.all"), count: counts.reduce((s, c) => s + c.count, 0) },
      ...LEVELS.map((l) => ({ value: l as string, label: l, count: byLevel.get(l) ?? 0 })),
      ...(byLevel.has("") ? [{ value: "none", label: t("vadmin.noLevel"), count: byLevel.get("") }] : []),
    ];
  }, [list.data, t]);

  async function save() {
    if (!draft) return;
    const body = {
      word: draft.word.trim(),
      meaning: draft.meaning.trim(),
      ipa: draft.ipa.trim() || null,
      partOfSpeech: draft.partOfSpeech.trim() || null,
      example: draft.example.trim() || null,
      level: draft.level || null,
      languageId: draft.languageId,
      isPublished: staff ? draft.isPublished : null,
    };
    const r = draft.id
      ? await run(`Vocabulary/${draft.id}`, "PUT", body, t("vadmin.saved"))
      : await run("Vocabulary", "POST", body, staff ? t("vadmin.added") : t("vadmin.addedDraft"));
    if (!r.ok) return;
    setDraft(null);
    list.refresh();
  }

  async function remove() {
    if (!toDelete) return;
    const r = await run(`Vocabulary/${toDelete.id}`, "DELETE", undefined, t("vadmin.deleted"));
    if (!r.ok) return;
    setToDelete(null);
    list.refresh();
  }

  const readOnly = draft !== null && !draft.canEdit;
  const invalid =
    !draft ||
    !draft.word.trim() ||
    !draft.meaning.trim() ||
    draft.word.length > WORD_MAX ||
    draft.meaning.length > MEANING_MAX ||
    draft.ipa.length > IPA_MAX ||
    draft.partOfSpeech.length > POS_MAX ||
    draft.example.length > EXAMPLE_MAX;

  return (
    <DashShell title={t("vadmin.title")}>
      <PageHead
        title={t("vadmin.title")}
        sub={
          staff
            ? t("vadmin.subStaff")
            : t("vadmin.subTeacher")
        }
        actions={
          canAuthor ? (
            <>
              <Link className="btn ghost" href="/vocabulary" target="_blank">
                <Icon name="ext" size="s" />
                {t("vadmin.viewSite")}
              </Link>
              <button type="button" className="btn pri" onClick={() => setDraft({ ...EMPTY, isPublished: staff })}>
                <Icon name="plus" size="s" />
                {t("vadmin.new")}
              </button>
            </>
          ) : null
        }
      />
      {!canAuthor ? (
        <Empty icon="lock" title={t("vadmin.deniedT")} text={t("vadmin.deniedS")} />
      ) : (
        <>
          {!staff ? (
            <div className="note navy">
              <Icon name="info" />
              <span className="sm">
                {t("vadmin.teacherNote")}
              </span>
            </div>
          ) : null}
          <div className="toolbar">
            <Chips<string> scroll items={chips} value={level} onChange={setLevel} label={t("vadmin.level")} />
            <Seg<"all" | "drafts">
              items={[
                { value: "all", label: t("vadmin.all") },
                { value: "drafts", label: t("vadmin.drafts") },
              ]}
              value={show}
              onChange={setShow}
              label={t("vadmin.publishState")}
            />
            <ContentLanguageSelect value={languageId} onChange={setLanguageId} languages={languages} allowAll />
            <SearchBox value={search} onChange={setSearch} placeholder={t("vadmin.search")} className="search" />
          </div>
          {list.pending ? (
            <LoadingCards n={3} />
          ) : list.error ? (
            <ErrorNote text={list.error} onRetry={() => void list.refetch()} />
          ) : (
            <>
              <DataTable<VocabularyWord>
                rows={rows} pageSize={false}
                rowKey={(w) => w.id}
                empty={
                  <div className="card">
                    <Empty icon="words" title={t("vadmin.emptyT")} text={t("vadmin.emptyS")} />
                  </div>
                }
                columns={[
                  {
                    header: t("vadmin.colWord"),
                    cell: (w) => (
                      <div className="flex flex-col gap-3 ltr" style={{ gap: 2, minWidth: 0 }}>
                        <b className="lat" lang={(w.languageId ?? ENGLISH_LANGUAGE_ID) === ENGLISH_LANGUAGE_ID ? "en" : undefined}>
                          {w.word}
                        </b>
                        {w.ipa || w.partOfSpeech ? <span className="xs mut">{[w.ipa, w.partOfSpeech].filter(Boolean).join(" · ")}</span> : null}
                      </div>
                    ),
                  },
                  {
                    header: t("vadmin.colMeaning"),
                    cell: (w) => (
                      <div className="flex flex-col gap-1" style={{ minWidth: 0 }}>
                        <span className="sm">{w.meaning}</span>
                        {w.example ? (
                          <span className="xs mut ltr clamp2" lang={(w.languageId ?? ENGLISH_LANGUAGE_ID) === ENGLISH_LANGUAGE_ID ? "en" : undefined}>
                            {w.example}
                          </span>
                        ) : null}
                      </div>
                    ),
                  },
                  {
                    header: t("vadmin.colLevel"),
                    cell: (w) => (
                      <span className="flex items-center gap-1">
                        <span className="xs mut">{languageName(languages ?? [], w.languageId)}</span>
                        {w.level ? <Lvl level={w.level} /> : <span className="xs mut">—</span>}
                        {w.isPublished === false ? <Pill>{t("vadmin.draft")}</Pill> : null}
                      </span>
                    ),
                  },
                  {
                    header: "",
                    end: true,
                    cell: (w) => (
                      <span className="flex items-center gap-1" style={{ justifyContent: "flex-end" }}>
                        <button type="button" className="btn sec xs" onClick={() => setDraft(toDraft(w))}>
                          <Icon name={w.canEdit ? "edit" : "eye"} size="s" />
                          {w.canEdit ? t("vadmin.edit") : t("vadmin.details")}
                        </button>
                        {staff ? (
                          <button type="button" className="btn ghost xs ic" aria-label={t("vadmin.deleteWord", { word: w.word })} style={{ color: "var(--bad)" }} onClick={() => setToDelete(w)}>
                            <Icon name="trash" size="s" />
                          </button>
                        ) : null}
                      </span>
                    ),
                  },
                ]}
              />
              <ListNavigation page={list.page} pages={list.pages} onPage={list.goTo} busy={list.isFetching} />
            </>
          )}
        </>
      )}

      <Drawer
        open={draft !== null}
        onClose={() => setDraft(null)}
        title={readOnly ? t("vadmin.detailTitle") : draft?.id ? t("vadmin.editTitle") : t("vadmin.new")}
        sub={t("vadmin.title")}
        footer={
          readOnly ? (
            <button type="button" className="btn sec min-w-0 flex-1" onClick={() => setDraft(null)}>
              {t("vadmin.close")}
            </button>
          ) : (
            <>
              <button type="button" className="btn sec min-w-0 flex-1" onClick={() => setDraft(null)}>
                {t("common.cancel")}
              </button>
              <button type="button" className="btn pri min-w-0 flex-1" disabled={busy || invalid} onClick={() => void save()}>
                {t("common.save")}
              </button>
            </>
          )
        }
      >
        {draft ? (
          <fieldset disabled={readOnly} className="flex flex-col gap-4" style={{ border: 0, padding: 0, margin: 0, minWidth: 0 }}>
            {readOnly ? (
              <p className="xs mut">
                {draft.isPublished ? t("vadmin.readOnlyPublished") : t("vadmin.readOnlyOther")}
              </p>
            ) : null}
            <ContentLanguageSelect key={draft.id ?? "new"} value={draft.languageId} onChange={(id) => setDraft((current) => current && { ...current, languageId: id })} languages={languages} allowAdd={!readOnly} disabled={readOnly || busy} />
            <Field label={t("vadmin.word")} hint={t("vadmin.wordHint")}>
              <input className="inp" dir="auto" lang={draft.languageId === ENGLISH_LANGUAGE_ID ? "en" : undefined} value={draft.word} maxLength={WORD_MAX} placeholder="journey" onChange={(e) => setDraft({ ...draft, word: e.target.value })} />
            </Field>
            <Field label={t("vadmin.meaning")} hint={t("vadmin.chars", { count: draft.meaning.length, max: MEANING_MAX })}>
              <input className="inp" value={draft.meaning} maxLength={MEANING_MAX} placeholder={t("vadmin.meaningPlaceholder")} onChange={(e) => setDraft({ ...draft, meaning: e.target.value })} />
            </Field>
            <div className="fgrid">
              <Field label={t("vadmin.ipa")} optional>
                <input className="inp ltr" value={draft.ipa} maxLength={IPA_MAX} placeholder="/ˈdʒɝni/" onChange={(e) => setDraft({ ...draft, ipa: e.target.value })} />
              </Field>
              <Field label={t("vadmin.pos")} optional>
                <input className="inp ltr" lang={draft.languageId === ENGLISH_LANGUAGE_ID ? "en" : undefined} value={draft.partOfSpeech} maxLength={POS_MAX} placeholder="noun" onChange={(e) => setDraft({ ...draft, partOfSpeech: e.target.value })} />
              </Field>
            </div>
            <Field label={t("vadmin.level")} optional hint={t("vadmin.levelHint")}>
              <select className="inp" value={draft.level} onChange={(e) => setDraft({ ...draft, level: e.target.value })}>
                <option value="">{t("vadmin.noLevel")}</option>
                {LEVELS.map((l) => (
                  <option key={l} value={l}>
                    {l}
                  </option>
                ))}
              </select>
            </Field>
            <Field label={t("vadmin.example")} optional hint={t("vadmin.chars", { count: draft.example.length, max: EXAMPLE_MAX })}>
              <textarea
                className="inp ltr"
                lang={draft.languageId === ENGLISH_LANGUAGE_ID ? "en" : undefined}
                rows={3}
                value={draft.example}
                maxLength={EXAMPLE_MAX}
                placeholder="The journey took three hours."
                onChange={(e) => setDraft({ ...draft, example: e.target.value })}
              />
            </Field>
            <div className="flex items-center justify-between flex-wrap gap-2">
              <span className="flex items-center gap-2 sm m6">
                {t("vadmin.publishedOnSite")}
                <Switch on={draft.isPublished} onChange={(v) => setDraft({ ...draft, isPublished: v })} label={t("vadmin.publish")} disabled={!staff || readOnly} />
              </span>
              {!staff ? <span className="xs mut">{t("vadmin.publishByStaff")}</span> : null}
            </div>
          </fieldset>
        ) : null}
      </Drawer>

      <Modal
        open={toDelete !== null}
        onClose={() => setToDelete(null)}
        title={t("vadmin.deleteTitle")}
        footer={
          <>
            <button type="button" className="btn sec min-w-0 flex-1" onClick={() => setToDelete(null)}>
              {t("common.cancel")}
            </button>
            <button type="button" className="btn bad min-w-0 flex-1" disabled={busy} onClick={() => void remove()}>
              {t("common.delete")}
            </button>
          </>
        }
      >
        <p className="sm">
          {t("vadmin.deleteText", { word: toDelete?.word ?? "" })}
        </p>
      </Modal>
    </DashShell>
  );
}
