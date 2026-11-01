"use client";

import Link from "next/link";
import { useEffect, useMemo, useState } from "react";

import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Chips, Empty, ErrorNote, Field, Icon, LoadingCards, Lvl, PageHead, Pill, SearchBox, Seg, Switch } from "@components/ui/kit";
import { Drawer, Modal } from "@components/ui/overlay";
import { useDebouncedValue } from "@hooks/useDebouncedValue";
import { fa } from "@lib/fa";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import { vocabularyQuery, VOCABULARY_PAGE_SIZE } from "@lib/vocabulary";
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
  isPublished: boolean;
  canEdit: boolean;
};

const EMPTY: Draft = { id: null, word: "", meaning: "", ipa: "", partOfSpeech: "", example: "", level: "", isPublished: true, canEdit: true };

const toDraft = (w: VocabularyWord): Draft => ({
  id: w.id,
  word: w.word,
  meaning: w.meaning,
  ipa: w.ipa ?? "",
  partOfSpeech: w.partOfSpeech ?? "",
  example: w.example ?? "",
  level: w.level ?? "",
  isPublished: w.isPublished !== false,
  canEdit: Boolean(w.canEdit),
});

/**
 * The word list behind the public /vocabulary page and the classroom pin search. Staff add, edit, publish and delete
 * any word; teachers see every word, add drafts and edit their own drafts (like grammar lessons).
 */
export default function VocabularyAdminPage() {
  const role = useAppSelector((s) => s.auth.role);
  const staff = hasStaffAccess(role);
  const canAuthor = staff || role === "Teacher";
  const [search, setSearch] = useState("");
  const [level, setLevel] = useState("");
  const [show, setShow] = useState<"all" | "drafts">("all");
  const [page, setPage] = useState(1);
  const [draft, setDraft] = useState<Draft | null>(null);
  const [toDelete, setToDelete] = useState<VocabularyWord | null>(null);
  const term = useDebouncedValue(search.trim(), 350);
  const url = canAuthor ? `Vocabulary/admin?${vocabularyQuery(term, level, page)}${show === "drafts" ? "&drafts=true" : ""}` : null;
  const list = useApi<VocabularyList>(url, { id: url ?? "vocabulary-admin" });
  const { run, busy } = useAction();

  useEffect(() => setPage(1), [term, level, show]);

  const rows = list.data?.records ?? [];
  const total = list.data?.totalCount ?? 0;
  const pages = Math.max(1, Math.ceil(total / VOCABULARY_PAGE_SIZE));

  const chips = useMemo(() => {
    const counts = list.data?.levelCounts ?? [];
    const byLevel = new Map(counts.map((c) => [c.level ?? "", c.count]));
    return [
      { value: "", label: "همه", count: counts.reduce((s, c) => s + c.count, 0) },
      ...LEVELS.map((l) => ({ value: l as string, label: l, count: byLevel.get(l) ?? 0 })),
      ...(byLevel.has("") ? [{ value: "none", label: "بدون سطح", count: byLevel.get("") }] : []),
    ];
  }, [list.data]);

  async function save() {
    if (!draft) return;
    const body = {
      word: draft.word.trim(),
      meaning: draft.meaning.trim(),
      ipa: draft.ipa.trim() || null,
      partOfSpeech: draft.partOfSpeech.trim() || null,
      example: draft.example.trim() || null,
      level: draft.level || null,
      isPublished: staff ? draft.isPublished : null,
    };
    const r = draft.id
      ? await run(`Vocabulary/${draft.id}`, "PUT", body, "واژه ذخیره شد")
      : await run("Vocabulary", "POST", body, staff ? "واژهٔ تازه اضافه شد" : "واژه به‌صورت پیش‌نویس اضافه شد");
    if (!r.ok) return;
    setDraft(null);
    await list.refetch();
  }

  async function remove() {
    if (!toDelete) return;
    const r = await run(`Vocabulary/${toDelete.id}`, "DELETE", undefined, "واژه حذف شد");
    if (!r.ok) return;
    setToDelete(null);
    await list.refetch();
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
    <DashShell title="واژه‌ها">
      <PageHead
        title="واژه‌ها"
        sub={
          staff
            ? "فهرست صفحهٔ «واژه‌ها» در سایت و جستجوی سنجاق واژه در کلاس. تغییرها در دیتابیس ذخیره می‌شوند و فایل seed را عوض نمی‌کنند."
            : "همهٔ واژه‌های مؤسسه؛ سر کلاس با دکمهٔ سنجاق همین‌ها را جستجو و سنجاق می‌کنید."
        }
        actions={
          canAuthor ? (
            <>
              <Link className="btn ghost" href="/vocabulary" target="_blank">
                <Icon name="ext" size="s" />
                دیدن در سایت
              </Link>
              <button type="button" className="btn pri" onClick={() => setDraft({ ...EMPTY, isPublished: staff })}>
                <Icon name="plus" size="s" />
                واژهٔ تازه
              </button>
            </>
          ) : null
        }
      />
      {!canAuthor ? (
        <Empty icon="lock" title="این بخش برای استاد و کارمندان است" text="این صفحه فقط برای استادها، پذیرش و مدیر مؤسسه است." />
      ) : (
        <>
          {!staff ? (
            <div className="note navy">
              <Icon name="info" />
              <span className="sm">
                واژه‌هایی که اضافه می‌کنید تا تأیید پذیرش یا مدیر پیش‌نویس می‌مانند و در صفحهٔ عمومی دیده نمی‌شوند، ولی سر کلاس سنجاق می‌شوند. پیش‌نویس‌های خودتان را می‌توانید ویرایش کنید.
              </span>
            </div>
          ) : null}
          <div className="toolbar">
            <Chips<string> scroll items={chips} value={level} onChange={setLevel} label="سطح" />
            <Seg<"all" | "drafts">
              items={[
                { value: "all", label: "همه" },
                { value: "drafts", label: "پیش‌نویس‌ها" },
              ]}
              value={show}
              onChange={setShow}
              label="وضعیت انتشار"
            />
            <SearchBox value={search} onChange={setSearch} placeholder="جستجوی واژه یا معنی" className="search" />
          </div>
          {list.isLoading && !list.data ? (
            <LoadingCards n={3} />
          ) : list.error ? (
            <ErrorNote text="دریافت واژه‌ها ممکن نشد." onRetry={() => void list.refetch()} />
          ) : (
            <>
              <DataTable<VocabularyWord>
                rows={rows}
                rowKey={(w) => w.id}
                empty={
                  <div className="card">
                    <Empty icon="words" title="واژه‌ای پیدا نشد" text="جستجو یا فیلتر سطح را تغییر دهید، یا با «واژهٔ تازه» اضافه کنید." />
                  </div>
                }
                columns={[
                  {
                    header: "واژه",
                    cell: (w) => (
                      <div className="col ltr" style={{ gap: 2, minWidth: 0 }}>
                        <b className="lat" lang="en">
                          {w.word}
                        </b>
                        {w.ipa || w.partOfSpeech ? <span className="xs mut">{[w.ipa, w.partOfSpeech].filter(Boolean).join(" · ")}</span> : null}
                      </div>
                    ),
                  },
                  {
                    header: "معنی و مثال",
                    cell: (w) => (
                      <div className="col gap-xs" style={{ minWidth: 0 }}>
                        <span className="sm">{w.meaning}</span>
                        {w.example ? (
                          <span className="xs mut ltr clamp2" lang="en">
                            {w.example}
                          </span>
                        ) : null}
                      </div>
                    ),
                  },
                  {
                    header: "سطح",
                    cell: (w) => (
                      <span className="row gap-xs">
                        {w.level ? <Lvl level={w.level} /> : <span className="xs mut">—</span>}
                        {w.isPublished === false ? <Pill>پیش‌نویس</Pill> : null}
                      </span>
                    ),
                  },
                  {
                    header: "",
                    end: true,
                    cell: (w) => (
                      <span className="row gap-xs" style={{ justifyContent: "flex-end" }}>
                        <button type="button" className="btn sec xs" onClick={() => setDraft(toDraft(w))}>
                          <Icon name={w.canEdit ? "edit" : "eye"} size="s" />
                          {w.canEdit ? "ویرایش" : "جزئیات"}
                        </button>
                        {staff ? (
                          <button type="button" className="btn ghost xs ic" aria-label={`حذف «${w.word}»`} style={{ color: "var(--bad)" }} onClick={() => setToDelete(w)}>
                            <Icon name="trash" size="s" />
                          </button>
                        ) : null}
                      </span>
                    ),
                  },
                ]}
              />
              {pages > 1 ? (
                <div className="row between gap-m">
                  <span className="sm mut">
                    {fa(total)} واژه · صفحهٔ {fa(page)} از {fa(pages)}
                  </span>
                  <span className="row gap-s">
                    <button type="button" className="btn sec sm" disabled={page <= 1 || list.isLoading} onClick={() => setPage(page - 1)}>
                      قبلی
                    </button>
                    <button type="button" className="btn sec sm" disabled={page >= pages || list.isLoading} onClick={() => setPage(page + 1)}>
                      بعدی
                    </button>
                  </span>
                </div>
              ) : null}
            </>
          )}
        </>
      )}

      <Drawer
        open={draft !== null}
        onClose={() => setDraft(null)}
        title={readOnly ? "جزئیات واژه" : draft?.id ? "ویرایش واژه" : "واژهٔ تازه"}
        sub="واژه‌ها"
        footer={
          readOnly ? (
            <button type="button" className="btn sec grow" onClick={() => setDraft(null)}>
              بستن
            </button>
          ) : (
            <>
              <button type="button" className="btn sec grow" onClick={() => setDraft(null)}>
                انصراف
              </button>
              <button type="button" className="btn pri grow" disabled={busy || invalid} onClick={() => void save()}>
                ذخیره
              </button>
            </>
          )
        }
      >
        {draft ? (
          <fieldset disabled={readOnly} className="col gap-m" style={{ border: 0, padding: 0, margin: 0, minWidth: 0 }}>
            {readOnly ? (
              <p className="xs mut">
                {draft.isPublished ? "واژه‌های منتشرشده را پذیرش یا مدیر ویرایش می‌کند." : "این پیش‌نویسِ استاد دیگری است."}
              </p>
            ) : null}
            <Field label="واژهٔ انگلیسی" hint="هر واژه فقط یک بار در فهرست می‌آید (بزرگی و کوچکی حروف فرقی نمی‌کند).">
              <input className="inp ltr" lang="en" value={draft.word} maxLength={WORD_MAX} placeholder="journey" onChange={(e) => setDraft({ ...draft, word: e.target.value })} />
            </Field>
            <Field label="معنی فارسی" hint={`${fa(draft.meaning.length)} از ${fa(MEANING_MAX)} نویسه`}>
              <input className="inp" value={draft.meaning} maxLength={MEANING_MAX} placeholder="سفر، مسیر سفر" onChange={(e) => setDraft({ ...draft, meaning: e.target.value })} />
            </Field>
            <div className="fgrid">
              <Field label="تلفظ (IPA)" optional>
                <input className="inp ltr" value={draft.ipa} maxLength={IPA_MAX} placeholder="/ˈdʒɝni/" onChange={(e) => setDraft({ ...draft, ipa: e.target.value })} />
              </Field>
              <Field label="نوع کلمه" optional>
                <input className="inp ltr" lang="en" value={draft.partOfSpeech} maxLength={POS_MAX} placeholder="noun" onChange={(e) => setDraft({ ...draft, partOfSpeech: e.target.value })} />
              </Field>
            </div>
            <Field label="سطح" optional hint="سطحی که واژه بیشتر در آن به کار می‌رود.">
              <select className="inp" value={draft.level} onChange={(e) => setDraft({ ...draft, level: e.target.value })}>
                <option value="">بدون سطح</option>
                {LEVELS.map((l) => (
                  <option key={l} value={l}>
                    {l}
                  </option>
                ))}
              </select>
            </Field>
            <Field label="جملهٔ نمونه" optional hint={`${fa(draft.example.length)} از ${fa(EXAMPLE_MAX)} نویسه`}>
              <textarea
                className="inp ltr"
                lang="en"
                rows={3}
                value={draft.example}
                maxLength={EXAMPLE_MAX}
                placeholder="The journey took three hours."
                onChange={(e) => setDraft({ ...draft, example: e.target.value })}
              />
            </Field>
            <div className="row between wrap-r gap-s">
              <span className="row gap-s sm m6">
                منتشرشده در سایت
                <Switch on={draft.isPublished} onChange={(v) => setDraft({ ...draft, isPublished: v })} label="انتشار واژه" disabled={!staff || readOnly} />
              </span>
              {!staff ? <span className="xs mut">انتشار با پذیرش یا مدیر</span> : null}
            </div>
          </fieldset>
        ) : null}
      </Drawer>

      <Modal
        open={toDelete !== null}
        onClose={() => setToDelete(null)}
        title="حذف واژه"
        footer={
          <>
            <button type="button" className="btn sec grow" onClick={() => setToDelete(null)}>
              انصراف
            </button>
            <button type="button" className="btn bad grow" disabled={busy} onClick={() => void remove()}>
              حذف
            </button>
          </>
        }
      >
        <p className="sm">
          «<span className="lat ltr">{toDelete?.word}</span>» از فهرست و سایت حذف می‌شود و با اجرای دوبارهٔ seed هم برنمی‌گردد.
        </p>
      </Modal>
    </DashShell>
  );
}
