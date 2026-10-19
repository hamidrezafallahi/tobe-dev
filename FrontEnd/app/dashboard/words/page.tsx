"use client";

import { useMemo, useState, type FormEvent } from "react";

import Flashcards from "@components/learn/Flashcards";
import { speak } from "@components/classroom/Panels";
import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Empty, ErrorNote, Field, Icon, Kpi, LoadingCards, PageHead, Pill, SearchBox, Seg } from "@components/ui/kit";
import { Modal } from "@components/ui/overlay";
import { dayDateFa, fa, relDayFa } from "@lib/fa";
import { useAction, useApi } from "@lib/useApi";
import type { StudentWord, WordBank } from "@models/redesign";

type Filter = "all" | "due" | "mastered";
type Draft = { id?: number; word: string; meaning: string; ipa: string; example: string };
const EMPTY: Draft = { word: "", meaning: "", ipa: "", example: "" };
const BOX_FA = ["تازه", "در حال یادگیری", "در حال یادگیری", "تقریباً بلد", "تقریباً بلد", "بلد"];

/** Leitner word bank: words pinned in class are saved here automatically; students can add their own. */
export default function WordsPage() {
  const { data, isLoading, error, refetch } = useApi<WordBank>("WordBank?take=500", { id: "wordbank-all" });
  const { run, busy } = useAction();
  const [filter, setFilter] = useState<Filter>("all");
  const [q, setQ] = useState("");
  const [reviewing, setReviewing] = useState(false);
  const [draft, setDraft] = useState<Draft | null>(null);

  const items = data?.items ?? [];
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
    const r = draft.id ? await run(`WordBank/${draft.id}`, "PUT", body, "واژه به‌روز شد") : await run("WordBank", "POST", body, "واژه اضافه شد");
    if (r.ok) {
      setDraft(null);
      void refetch();
    }
  }
  async function remove(w: StudentWord) {
    if (!window.confirm(`«${w.word}» از واژه‌های شما حذف شود؟`)) return;
    const r = await run(`WordBank/${w.id}`, "DELETE", undefined, "واژه حذف شد");
    if (r.ok) void refetch();
  }

  return (
    <DashShell title="واژه‌های من">
      <PageHead
        title="واژه‌های من"
        sub="واژه‌هایی که استاد سر کلاس سنجاق می‌کند خودکار اینجا ذخیره می‌شوند. هر روز چند دقیقه مرور کنید؛ کارت‌های سخت زودتر برمی‌گردند."
        actions={
          <>
            <button type="button" className="btn sec" onClick={() => setDraft({ ...EMPTY })}>
              <Icon name="plus" size="s" />
              واژهٔ تازه
            </button>
            <button type="button" className="btn pri" disabled={!due.length} onClick={() => setReviewing(true)}>
              <Icon name="repeat" size="s" />
              مرور {due.length ? `${fa(due.length)} کارت` : ""}
            </button>
          </>
        }
      />
      {isLoading ? (
        <LoadingCards n={3} />
      ) : error ? (
        <ErrorNote onRetry={() => void refetch()} />
      ) : (
        <>
          <div className="g" style={{ ["--c" as string]: 4, ["--ct" as string]: 4, ["--cm" as string]: 2 }}>
            <Kpi label="همهٔ واژه‌ها" value={fa(data?.stats.total ?? 0)} icon="words" />
            <Kpi label="برای مرور امروز" value={fa(data?.stats.dueCount ?? 0)} icon="repeat" tone="warn" />
            <Kpi label="بلد هستید" value={fa(data?.stats.masteredCount ?? 0)} icon="checkC" tone="ok" />
            <Kpi label="این هفته اضافه شد" value={fa(data?.stats.addedThisWeek ?? 0)} icon="plus" tone="navy" />
          </div>

          {reviewing && due.length ? (
            <div style={{ maxWidth: 560, width: "100%", marginInline: "auto" }}>
              <Flashcards
                words={due}
                title="مرور امروز"
                onDone={() => {
                  setReviewing(false);
                  void refetch();
                }}
              />
            </div>
          ) : null}

          {items.length === 0 ? (
            <Empty icon="words" title="هنوز واژه‌ای ندارید" text="سر کلاس، واژه‌هایی که استاد سنجاق می‌کند خودکار اینجا می‌آیند. خودتان هم می‌توانید واژه اضافه کنید." action={<button type="button" className="btn pri" onClick={() => setDraft({ ...EMPTY })}>افزودن واژه</button>} />
          ) : (
            <section className="col gap-m">
              <div className="toolbar">
                <SearchBox value={q} onChange={setQ} placeholder="جستجوی واژه یا معنی…" className="search" />
                <Seg<Filter>
                  items={[
                    { value: "all", label: "همه", count: items.length },
                    { value: "due", label: "برای مرور", count: due.length },
                    { value: "mastered", label: "بلد", count: data?.stats.masteredCount ?? 0 },
                  ]}
                  value={filter}
                  onChange={setFilter}
                  label="فیلتر واژه‌ها"
                />
              </div>
              <DataTable
                rows={rows}
                rowKey={(w) => w.id}
                empty={<p className="sm mut">واژه‌ای با این فیلتر نیست.</p>}
                columns={[
                  {
                    header: "واژه",
                    cell: (w) => (
                      <span className="row gap-s">
                        <button type="button" className="btn ghost xs ic" aria-label={`تلفظ ${w.word}`} onClick={() => speak(w.word)}>
                          <Icon name="vol" size="s" />
                        </button>
                        <span className="col" style={{ gap: 0 }}>
                          <b className="lat ltr" style={{ textAlign: "start" }}>
                            {w.word}
                          </b>
                          {w.ipa ? <span className="xs mut lat ltr">{w.ipa}</span> : null}
                        </span>
                      </span>
                    ),
                  },
                  { header: "معنی", cell: (w) => <span className="sm">{w.meaning || "—"}</span> },
                  { header: "مثال", hideOnCard: true, cell: (w) => (w.example ? <span className="xs lat ltr" style={{ fontStyle: "italic" }}>{w.example}</span> : <span className="faint">—</span>) },
                  {
                    header: "وضعیت",
                    cell: (w) => (w.isDue ? <Pill tone="warn">مرور امروز</Pill> : <Pill tone={w.box >= 5 ? "ok" : "teal"}>{BOX_FA[Math.min(5, Math.max(0, w.box))]}</Pill>),
                  },
                  { header: "مرور بعدی", cell: (w) => <span className="xs mut">{w.isDue ? "امروز" : relDayFa(w.dueAt)}</span> },
                  { header: "افزوده‌شده", hideOnCard: true, cell: (w) => <span className="xs mut">{dayDateFa(w.createdAt)}{w.sourceSessionId ? " · سر کلاس" : ""}</span> },
                  {
                    header: "",
                    end: true,
                    cell: (w) => (
                      <span className="row gap-xs" style={{ justifyContent: "flex-end" }}>
                        <button type="button" className="btn ghost xs ic" aria-label={`ویرایش ${w.word}`} onClick={() => setDraft({ id: w.id, word: w.word, meaning: w.meaning ?? "", ipa: w.ipa ?? "", example: w.example ?? "" })}>
                          <Icon name="edit" size="s" />
                        </button>
                        <button type="button" className="btn ghost xs ic" aria-label={`حذف ${w.word}`} onClick={() => void remove(w)} style={{ color: "var(--bad)" }}>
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
        title={draft?.id ? "ویرایش واژه" : "واژهٔ تازه"}
        footer={
          <>
            <button type="button" className="btn ghost" onClick={() => setDraft(null)}>
              انصراف
            </button>
            <button type="submit" form="word-form" className="btn pri" disabled={busy || !draft?.word.trim()}>
              ذخیره
            </button>
          </>
        }
      >
        {draft ? (
          <form id="word-form" className="col gap-m" onSubmit={(e) => void save(e)}>
            <Field label="واژه یا عبارت">
              <input className="inp lat ltr" value={draft.word} onChange={(e) => setDraft({ ...draft, word: e.target.value })} maxLength={120} required disabled={Boolean(draft.id)} autoFocus />
            </Field>
            <Field label="معنی" optional>
              <input className="inp" value={draft.meaning} onChange={(e) => setDraft({ ...draft, meaning: e.target.value })} maxLength={300} />
            </Field>
            <div className="g" style={{ ["--c" as string]: 2, ["--ct" as string]: 2, ["--cm" as string]: 1, gap: 12 }}>
              <Field label="تلفظ (IPA)" optional>
                <input className="inp lat ltr" value={draft.ipa} onChange={(e) => setDraft({ ...draft, ipa: e.target.value })} maxLength={120} placeholder="/ˈwɜːd/" />
              </Field>
              <Field label="مثال" optional>
                <input className="inp lat ltr" value={draft.example} onChange={(e) => setDraft({ ...draft, example: e.target.value })} maxLength={300} />
              </Field>
            </div>
          </form>
        ) : null}
      </Modal>
    </DashShell>
  );
}
