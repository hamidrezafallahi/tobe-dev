"use client";

import ResponsiveList from "@components/ui/ResponsiveList";
import Link from "next/link";
import { useEffect, useMemo, useRef, useState, type FormEvent } from "react";

import ContentLanguageSelect, { useContentLanguages } from "@components/ui/ContentLanguageSelect";
import { ENGLISH_LANGUAGE_ID, languageName } from "@lib/contentLanguages";
import DashShell from "@components/shell/DashShell";
import { Empty, ErrorNote, Field, Icon, LoadingCards, Lvl, PageHead, Pill, SearchBox, Seg, Switch, cx } from "@components/ui/kit";
import { useToast } from "@components/ui/overlay";
import { useI18n } from "@lib/i18n/useI18n";
import { renderLesson } from "@lib/grammarMd";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import { CEFR_LEVELS, libraryDownloadUrl } from "@models/index";
import type { ProgramCard, ProgramProfile } from "@lib/programPublic";
import { grammarProgramPayload, grammarProgramOptions } from "@lib/grammarProgramForm";
import type { GrammarLessonFull, GrammarListItem } from "@models/redesign";
import { useAppSelector } from "@store/index";

type Practice = { prompt: string; options: string[]; correctIndex: number; explanation: string };
type Form = {
  id?: number;
  title: string;
  slug: string;
  summary: string;
  level: string;
  languageId: number;
  contentMd: string;
  pdfPath: string;
  isPublished: boolean;
  relatedProgramId: string;
  originalProgramId: string;
  legacyCourseId: number | null;
  legacyCourseName: string | null;
  practice: Practice[];
};
const blank = (): Form => ({ title: "", slug: "", summary: "", level: "B1", languageId: ENGLISH_LANGUAGE_ID, contentMd: "## کِی استفاده می‌کنیم؟\n\n## ساختار\n\n> \n\n## مثال‌ها\n\n- \n\n## اشتباه‌های رایج فارسی‌زبان‌ها\n\n- ", pdfPath: "", isPublished: false, relatedProgramId: "", originalProgramId: "", legacyCourseId: null, legacyCourseName: null, practice: [] });
const slugify = (s: string) =>
  s
    .normalize("NFD")
    .replace(/\p{M}/gu, "")
    .toLowerCase()
    .replace(/[^a-z0-9\s-]/g, "")
    .trim()
    .replace(/\s+/g, "-")
    .replace(/-+/g, "-")
    .slice(0, 120);
const isLatin = (s: string) => /[A-Za-z]/.test(s) && !/[؀-ۿ]/.test(s);

/** Write, preview and publish grammar lessons (Markdown + practice questions + related course). */
export default function GrammarAdminPage() {
  const { t } = useI18n();
  const [languageId, setLanguageId] = useState(ENGLISH_LANGUAGE_ID);
  const role = useAppSelector((s) => s.auth.role);
  const staff = hasStaffAccess(role);
  const toast = useToast();
  const list = useApi<GrammarListItem[]>("Grammar/admin/all", { id: "grammar-admin" });
  const languages = useContentLanguages().data;
  const publishedPrograms = useApi<ProgramCard[]>(staff ? null : "PublicPrograms", { id: "public-programs" });
  const adminPrograms = useApi<ProgramProfile[]>(staff ? "PublicPrograms/admin" : null, { id: "program-pages-admin" });
  const { run, busy } = useAction();
  const [selectedId, setSelectedId] = useState<number | "new" | null>(null);
  const full = useApi<GrammarLessonFull>(typeof selectedId === "number" ? `Grammar/admin/${selectedId}` : null, { id: `grammar-edit-${selectedId}` });
  const [form, setForm] = useState<Form | null>(null);
  const [mode, setMode] = useState<"w" | "p">("w");
  const [q, setQ] = useState("");
  const [uploading, setUploading] = useState(false);
  const textRef = useRef<HTMLTextAreaElement>(null);
  const fileRef = useRef<HTMLInputElement>(null);
  const slugTouched = useRef(false);
  const fallbackSlug = useRef("");

  const lessons = list.data ?? [];
  const shown = lessons.filter((l) => (!languageId || (l.languageId ?? ENGLISH_LANGUAGE_ID) === languageId) && (!q.trim() || l.title.toLowerCase().includes(q.trim().toLowerCase())));
  const published = lessons.filter((l) => l.isPublished).length;

  useEffect(() => {
    if (selectedId === "new") {
      slugTouched.current = false;
      fallbackSlug.current = "";
      setForm(blank());
      setMode("w");
    }
  }, [selectedId]);
  useEffect(() => {
    const l = full.data;
    if (!l || selectedId !== l.id) return;
    slugTouched.current = true;
    setForm({
      id: l.id,
      title: l.title,
      slug: l.slug,
      summary: l.summary ?? "",
      level: l.level,
      languageId: l.languageId ?? ENGLISH_LANGUAGE_ID,
      contentMd: l.contentMd ?? "",
      pdfPath: l.pdfPath ?? "",
      isPublished: l.isPublished,
      relatedProgramId: l.relatedProgramId ? String(l.relatedProgramId) : "",
      originalProgramId: l.relatedProgramId ? String(l.relatedProgramId) : "",
      legacyCourseId: l.relatedCourseId ?? null,
      legacyCourseName: l.relatedCourseName ?? null,
      practice: (l.practice ?? []).map((p) => ({ prompt: p.prompt, options: [...p.options], correctIndex: p.correctIndex, explanation: p.explanation ?? "" })),
    });
  }, [full.data, selectedId]);

  const programQuery = staff ? adminPrograms : publishedPrograms;
  const programOptions = grammarProgramOptions(staff ? (adminPrograms.data ?? []).map(p => ({ id: p.programId, name: p.programName, language: p.language, active: p.programIsActive })) : (publishedPrograms.data ?? []).map(p => ({ id: p.id, name: p.name, language: p.language, active: true })),
    languages?.find(l => l.id === form?.languageId)?.name ?? null);
  const preview = useMemo(() => (form && mode === "p" ? renderLesson(form.contentMd).html : ""), [form, mode]);

  function insert(before: string, after = "") {
    const el = textRef.current;
    if (!el || !form) return;
    const { selectionStart: a, selectionEnd: b, value } = el;
    const next = value.slice(0, a) + before + value.slice(a, b) + after + value.slice(b);
    setForm({ ...form, contentMd: next });
    requestAnimationFrame(() => {
      el.focus();
      el.selectionStart = a + before.length;
      el.selectionEnd = b + before.length;
    });
  }

  async function uploadPdf(file: File) {
    if (!form) return;
    setUploading(true);
    const fd = new FormData();
    fd.append("title", `${form.title || "Grammar"} (PDF)`);
    fd.append("description", "PDF درس گرامر");
    fd.append("mediaType", "pdf");
    fd.append("file", file);
    const r = await run<{ id?: number; Id?: number }>("Library/upload", "POST", fd);
    const id = Number(r.data?.id ?? r.data?.Id);
    if (r.ok && id > 0) {
      await run(`Library/${id}/visibility`, "PUT", { isPublic: true, level: form.level }, undefined, { silent: true });
      setForm((f) => (f ? { ...f, pdfPath: libraryDownloadUrl(id) } : f));
      toast(t("gadmin.pdfUploaded"));
    }
    setUploading(false);
  }

  async function save(e: FormEvent) {
    e.preventDefault();
    if (!form) return;
    if (!form.title.trim() || !form.slug.trim() || !form.summary.trim()) return toast(t("gadmin.required"), true);
    const bad = form.practice.findIndex((p) => !p.prompt.trim() || p.options.filter((o) => o.trim()).length < 2 || !p.options[p.correctIndex]?.trim());
    if (bad >= 0) return toast(t("gadmin.practiceIncomplete", { n: bad + 1 }), true);
    const association = grammarProgramPayload(form);
    if (association === null || (form.relatedProgramId !== form.originalProgramId && form.relatedProgramId && !programOptions.some(p => String(p.id) === form.relatedProgramId))) return toast(t("gadmin.programInvalid"), true);
    const body = {
      title: form.title.trim(),
      slug: form.slug.trim(),
      summary: form.summary.trim(),
      level: form.level,
      languageId: form.languageId,
      contentHtml: null,
      contentMd: form.contentMd,
      pdfPath: form.pdfPath || null,
      isPublished: form.isPublished,
      ...association,
      practice: form.practice.map((p) => ({ prompt: p.prompt.trim(), options: p.options.map((o) => o.trim()).filter(Boolean), correctIndex: p.correctIndex, explanation: p.explanation.trim() || null })),
    };
    const r = form.id ? await run<{ id: number }>(`Grammar/${form.id}`, "PUT", body, t("gadmin.saved")) : await run<{ id: number }>("Grammar", "POST", body, t("gadmin.created"));
    if (r.ok) {
      void list.refetch();
      if (!form.id && r.data?.id) setSelectedId(r.data.id);
      else void full.refetch();
    }
  }
  async function remove() {
    if (!form?.id || !window.confirm(t("gadmin.confirmDelete", { title: form.title }))) return;
    const r = await run(`Grammar/${form.id}`, "DELETE", undefined, t("gadmin.deleted"));
    if (r.ok) {
      setSelectedId(null);
      setForm(null);
      void list.refetch();
    }
  }

  const setP = (i: number, patch: Partial<Practice>) => form && setForm({ ...form, practice: form.practice.map((p, j) => (j === i ? { ...p, ...patch } : p)) });

  const listPanel = (
    <aside className={cx("card s flex flex-col gap-1", form && "dt-only")} style={{ maxHeight: "calc(100dvh - 180px)", overflow: "auto" }}>
      <ContentLanguageSelect value={languageId} onChange={setLanguageId} languages={languages} allowAll />
      <SearchBox value={q} onChange={setQ} placeholder={t("gadmin.search")} />
      <ResponsiveList resetKey={JSON.stringify([q, languageId])}>{shown.map((l) => (
        <button key={l.id} type="button" className="flex items-center gap-2" onClick={() => setSelectedId(l.id)} style={{ padding: 10, borderRadius: 10, textAlign: "start", background: selectedId === l.id ? "var(--teal-1)" : undefined }} aria-current={selectedId === l.id ? "true" : undefined}>
          <Lvl level={l.level} />
          <span className="xs mut">{languageName(languages ?? [], l.languageId)}</span>
          <span className={cx("sm m6 min-w-0 flex-1", isLatin(l.title) && "lat ltr")} style={{ textAlign: "start", minWidth: 0 }}>
            {l.title}
          </span>
          {l.isPublished ? null : <Pill>{t("gadmin.draft")}</Pill>}
        </button>
      ))}</ResponsiveList>
      {shown.length === 0 ? <p className="sm mut" style={{ padding: 8 }}>{t("gadmin.notFound")}</p> : null}
    </aside>
  );

  return (
    <DashShell title={t("gadmin.shellTitle")}>
      <PageHead
        title={t("gadmin.title")}
        sub={t("gadmin.sub", { published, drafts: lessons.length - published })}
        actions={
          <button type="button" className="btn pri" onClick={() => setSelectedId("new")}>
            <Icon name="plus" size="s" />
            {t("gadmin.newLesson")}
          </button>
        }
      />
      {!staff ? (
        <div className="note navy">
          <Icon name="info" />
          <span className="sm">{t("gadmin.teacherNote")}</span>
        </div>
      ) : null}
      {list.isLoading ? (
        <LoadingCards n={2} h={200} />
      ) : list.error ? (
        <ErrorNote text={list.error} onRetry={() => void list.refetch()} />
      ) : (
        <div className="grid grid-cols-1 items-start gap-5 sm:gap-6 desktop:gap-8 desktop:grid-cols-[var(--aside,360px)_minmax(0,1fr)] max-desktop:[&>[data-sticky-aside]]:static" style={{ ["--aside" as string]: "300px" }}>
          {listPanel}
          {!form ? (
            full.isLoading ? (
              <LoadingCards n={1} h={320} />
            ) : (
              <Empty icon="note" title={t("gadmin.pickT")} text={t("gadmin.pickS")} />
            )
          ) : (
            <form className="card flex flex-col gap-4" onSubmit={(e) => void save(e)}>
              <ContentLanguageSelect key={form.id ?? "new"} value={form.languageId} onChange={(id) => setForm((current) => current && { ...current, languageId: id })} languages={languages} allowAdd disabled={busy} />
              <button type="button" className="btn ghost sm m-only" style={{ alignSelf: "flex-start" }} onClick={() => { setSelectedId(null); setForm(null); }}>
                <Icon name="arrowR" size="s" />
                {t("gadmin.backList")}
              </button>
              <div className="fgrid" style={{ ["--c" as string]: 3 }}>
                <Field label={t("gadmin.titleLabel")}>
                  <input
                    className="inp"
                    value={form.title}
                    maxLength={200}
                    onChange={(e) => {
                      const title = e.target.value;
                      const generated = slugify(title);
                      if (!fallbackSlug.current && title.trim() && !generated)
                        fallbackSlug.current = `lesson-${Date.now().toString(36)}`;
                      const slug = slugTouched.current ? form.slug : generated || (title.trim() ? fallbackSlug.current : "");
                      setForm({ ...form, title, slug });
                    }}
                    required
                  />
                </Field>
                <Field label={t("gadmin.slug")} hint={t("gadmin.slugHint")}>
                  <input className="inp ltr" value={form.slug} maxLength={120} onChange={(e) => { slugTouched.current = true; setForm({ ...form, slug: slugify(e.target.value) }); }} required />
                </Field>
                <Field label={t("gadmin.level")}>
                  <select className="inp" value={form.level} onChange={(e) => setForm({ ...form, level: e.target.value })}>
                    {CEFR_LEVELS.map((l) => (
                      <option key={l} value={l}>
                        {l}
                      </option>
                    ))}
                  </select>
                </Field>
              </div>
              <Field label={t("gadmin.summary")} hint={t("gadmin.summaryHint")}>
                <textarea className="inp" rows={2} value={form.summary} maxLength={500} onChange={(e) => setForm({ ...form, summary: e.target.value })} required />
              </Field>
              <div className="flex items-center justify-between flex-wrap gap-2">
                <Seg<"w" | "p">
                  items={[
                    { value: "w", label: t("gadmin.edit") },
                    { value: "p", label: t("gadmin.preview") },
                  ]}
                  value={mode}
                  onChange={setMode}
                  label={t("gadmin.editorMode")}
                />
                {mode === "w" ? (
                  <div className="flex items-center gap-1">
                    <button type="button" className="btn ghost sm ic" aria-label={t("gadmin.heading")} onClick={() => insert("\n## ")}>
                      <Icon name="type" size="s" />
                    </button>
                    <button type="button" className="btn ghost sm ic" aria-label={t("gadmin.bold")} onClick={() => insert("**", "**")}>
                      <b>B</b>
                    </button>
                    <button type="button" className="btn ghost sm ic" aria-label={t("gadmin.list")} onClick={() => insert("\n- ")}>
                      <Icon name="list" size="s" />
                    </button>
                    <button type="button" className="btn ghost sm ic" aria-label={t("gadmin.quote")} onClick={() => insert("\n> ")}>
                      <Icon name="note" size="s" />
                    </button>
                  </div>
                ) : null}
              </div>
              {mode === "w" ? (
                <textarea ref={textRef} className="inp ltr" rows={16} value={form.contentMd} onChange={(e) => setForm({ ...form, contentMd: e.target.value })} style={{ fontFamily: "'IBM Plex Mono',monospace", fontSize: 13.5, lineHeight: 1.8 }} dir="auto" aria-label={t("gadmin.body")} />
              ) : (
                <div className="well prose" style={{ maxWidth: "none" }} dangerouslySetInnerHTML={{ __html: preview || `<p>${t("gadmin.noText")}</p>` }} />
              )}

              <div className="flex flex-col gap-2">
                <div className="flex items-center gap-3 justify-between">
                  <b className="sm">{t("gadmin.practiceH")}</b>
                  <button type="button" className="btn ghost sm" onClick={() => setForm({ ...form, practice: [...form.practice, { prompt: "", options: ["", "", ""], correctIndex: 0, explanation: "" }] })} disabled={form.practice.length >= 10}>
                    <Icon name="plus" size="s" />
                    {t("gadmin.practice")}
                  </button>
                </div>
                {form.practice.length === 0 ? <p className="xs mut">{t("gadmin.practiceHint")}</p> : null}
                {form.practice.map((p, i) => (
                  <div key={i} className="flex flex-col gap-2" style={{ padding: 12, border: "1px solid var(--line-2)", borderRadius: 12 }}>
                    <div className="flex items-center gap-3 justify-between">
                      <span className="xs mut">{t("gadmin.practiceN", { n: i + 1 })}</span>
                      <button type="button" className="btn ghost xs ic" aria-label={t("gadmin.removePractice", { n: i + 1 })} onClick={() => setForm({ ...form, practice: form.practice.filter((_, j) => j !== i) })}>
                        <Icon name="trash" size="s" />
                      </button>
                    </div>
                    <input className="inp ltr lat" value={p.prompt} onChange={(e) => setP(i, { prompt: e.target.value })} placeholder="She has been working here ___ 2022." maxLength={500} aria-label={t("gadmin.practicePrompt")} />
                    {p.options.map((o, j) => (
                      <div key={j} className="flex items-center gap-2">
                        <button type="button" className={cx("btn sm ic", p.correctIndex === j ? "pri" : "sec")} aria-label={t("gadmin.optionCorrect", { n: j + 1 })} aria-pressed={p.correctIndex === j} onClick={() => setP(i, { correctIndex: j })}>
                          <Icon name="check" size="s" />
                        </button>
                        <input className="inp ltr lat min-w-0 flex-1" value={o} onChange={(e) => setP(i, { options: p.options.map((x, k) => (k === j ? e.target.value : x)) })} maxLength={200} aria-label={t("gadmin.optionN", { n: j + 1 })} />
                      </div>
                    ))}
                    <div className="flex items-center gap-2">
                      {p.options.length < 4 ? (
                        <button type="button" className="btn ghost xs" onClick={() => setP(i, { options: [...p.options, ""] })}>
                          {t("gadmin.moreOption")}
                        </button>
                      ) : null}
                    </div>
                    <input className="inp" value={p.explanation} onChange={(e) => setP(i, { explanation: e.target.value })} placeholder={t("gadmin.explanation")} maxLength={500} aria-label={t("gadmin.explanationLabel")} />
                  </div>
                ))}
              </div>

              <div className="fgrid">
                <Field label={t("gadmin.related")} hint={t("gadmin.relatedHint")} optional>
                  <select data-testid="grammar-program" className="inp" value={form.relatedProgramId} disabled={busy || form.legacyCourseId !== null || programQuery.isLoading || Boolean(programQuery.error)}
                    onChange={(e) => setForm({ ...form, relatedProgramId: e.target.value })}>
                    <option value="">{t("gadmin.noLink")}</option>
                    {form.relatedProgramId && !programOptions.some(p => String(p.id) === form.relatedProgramId) ? <option value={form.relatedProgramId}>#{form.relatedProgramId}</option> : null}
                    {programOptions.map(p => <option key={p.id} value={p.id}>{p.name}</option>)}
                  </select>
                  {form.legacyCourseId !== null ? <p className="xs mut">{t("gadmin.legacyLink", { name: form.legacyCourseName ?? String(form.legacyCourseId) })}</p> : null}
                  {programQuery.error ? <ErrorNote text={programQuery.error} onRetry={() => void programQuery.refetch()} /> : null}
                </Field>
                <div className="flex flex-col gap-2">
                  <span className="lbl">{t("gadmin.pdf")}</span>
                  <div className="flex items-center gap-2 flex-wrap">
                    <input ref={fileRef} type="file" hidden accept="application/pdf,.pdf" onChange={(e) => { const f = e.target.files?.[0]; if (f) void uploadPdf(f); e.target.value = ""; }} />
                    <button type="button" className="btn sec sm" disabled={uploading} onClick={() => fileRef.current?.click()}>
                      <Icon name="upload" size="s" />
                      {uploading ? t("gadmin.uploading") : form.pdfPath ? t("gadmin.replacePdf") : t("gadmin.pdf")}
                    </button>
                    {form.pdfPath ? (
                      <>
                        <a className="lnk xs" href={form.pdfPath} target="_blank" rel="noopener noreferrer">
                          {t("gadmin.viewPdf")}
                        </a>
                        <button type="button" className="btn ghost xs" onClick={() => setForm({ ...form, pdfPath: "" })}>
                          {t("gadmin.removePdf")}
                        </button>
                      </>
                    ) : null}
                  </div>
                </div>
              </div>

              <div className="flex items-center justify-between flex-wrap gap-2">
                <span className="flex items-center gap-2 sm m6">
                  {t("gadmin.published")}
                  <Switch on={form.isPublished} onChange={(v) => setForm({ ...form, isPublished: v })} label={t("gadmin.publish")} disabled={!staff} />
                </span>
                {!staff ? <span className="xs mut">{t("gadmin.publishByStaff")}</span> : null}
              </div>
              <div className="flex items-center gap-2 flex-wrap">
                <button type="submit" className="btn pri" disabled={busy}>
                  {t("common.save")}
                </button>
                {form.id && form.isPublished ? (
                  <Link className="btn ghost" href={`/grammar/${form.slug}`} target="_blank">
                    <Icon name="ext" size="s" />
                    {t("gadmin.viewOnSite")}
                  </Link>
                ) : null}
                {form.id && staff ? (
                  <button type="button" className="btn bad-o ms-auto" disabled={busy} onClick={() => void remove()}>
                    {t("gadmin.delete")}
                  </button>
                ) : null}
              </div>
            </form>
          )}
        </div>
      )}
    </DashShell>
  );
}
