"use client";

import Link from "next/link";
import { useEffect, useMemo, useRef, useState, type FormEvent } from "react";

import DashShell from "@components/shell/DashShell";
import { Empty, ErrorNote, Field, Icon, LoadingCards, Lvl, PageHead, Pill, SearchBox, Seg, Switch, cx } from "@components/ui/kit";
import { useToast } from "@components/ui/overlay";
import { fa } from "@lib/fa";
import { renderLesson } from "@lib/grammarMd";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import { CEFR_LEVELS, libraryDownloadUrl, type PublicCourseCard } from "@models/index";
import type { GrammarLessonFull, GrammarListItem } from "@models/redesign";
import { useAppSelector } from "@store/index";

type Practice = { prompt: string; options: string[]; correctIndex: number; explanation: string };
type Form = {
  id?: number;
  title: string;
  slug: string;
  summary: string;
  level: string;
  contentMd: string;
  pdfPath: string;
  isPublished: boolean;
  relatedCourseId: string;
  practice: Practice[];
};
const blank = (): Form => ({ title: "", slug: "", summary: "", level: "B1", contentMd: "## کِی استفاده می‌کنیم؟\n\n## ساختار\n\n> \n\n## مثال‌ها\n\n- \n\n## اشتباه‌های رایج فارسی‌زبان‌ها\n\n- ", pdfPath: "", isPublished: false, relatedCourseId: "", practice: [] });
const slugify = (s: string) =>
  s
    .toLowerCase()
    .replace(/[^a-z0-9\s-]/g, "")
    .trim()
    .replace(/\s+/g, "-")
    .replace(/-+/g, "-")
    .slice(0, 120);
const isLatin = (s: string) => /[A-Za-z]/.test(s) && !/[؀-ۿ]/.test(s);

/** Write, preview and publish grammar lessons (Markdown + practice questions + related course). */
export default function GrammarAdminPage() {
  const role = useAppSelector((s) => s.auth.role);
  const staff = hasStaffAccess(role);
  const toast = useToast();
  const list = useApi<GrammarListItem[]>("Grammar/admin/all", { id: "grammar-admin" });
  const courses = useApi<PublicCourseCard[]>("PublicCourses", { id: "public-courses" });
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

  const lessons = list.data ?? [];
  const shown = lessons.filter((l) => !q.trim() || l.title.toLowerCase().includes(q.trim().toLowerCase()));
  const published = lessons.filter((l) => l.isPublished).length;

  useEffect(() => {
    if (selectedId === "new") {
      slugTouched.current = false;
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
      contentMd: l.contentMd ?? "",
      pdfPath: l.pdfPath ?? "",
      isPublished: l.isPublished,
      relatedCourseId: l.relatedCourseId ? String(l.relatedCourseId) : "",
      practice: (l.practice ?? []).map((p) => ({ prompt: p.prompt, options: [...p.options], correctIndex: p.correctIndex, explanation: p.explanation ?? "" })),
    });
  }, [full.data, selectedId]);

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
      toast("PDF بارگذاری شد؛ برای ثبت، درس را ذخیره کنید.");
    }
    setUploading(false);
  }

  async function save(e: FormEvent) {
    e.preventDefault();
    if (!form) return;
    if (!form.title.trim() || !form.slug.trim() || !form.summary.trim()) return toast("عنوان، نامک و خلاصه لازم است.", true);
    const bad = form.practice.findIndex((p) => !p.prompt.trim() || p.options.filter((o) => o.trim()).length < 2 || !p.options[p.correctIndex]?.trim());
    if (bad >= 0) return toast(`تمرین ${fa(bad + 1)} کامل نیست (متن، حداقل دو گزینه و پاسخ درست).`, true);
    const body = {
      title: form.title.trim(),
      slug: form.slug.trim(),
      summary: form.summary.trim(),
      level: form.level,
      contentHtml: null,
      contentMd: form.contentMd,
      pdfPath: form.pdfPath || null,
      isPublished: form.isPublished,
      relatedCourseId: form.relatedCourseId ? Number(form.relatedCourseId) : null,
      practice: form.practice.map((p) => ({ prompt: p.prompt.trim(), options: p.options.map((o) => o.trim()).filter(Boolean), correctIndex: p.correctIndex, explanation: p.explanation.trim() || null })),
    };
    const r = form.id ? await run<{ id: number }>(`Grammar/${form.id}`, "PUT", body, "درس ذخیره شد") : await run<{ id: number }>("Grammar", "POST", body, "درس ساخته شد");
    if (r.ok) {
      void list.refetch();
      if (!form.id && r.data?.id) setSelectedId(r.data.id);
      else void full.refetch();
    }
  }
  async function remove() {
    if (!form?.id || !window.confirm(`درس «${form.title}» حذف شود؟`)) return;
    const r = await run(`Grammar/${form.id}`, "DELETE", undefined, "درس حذف شد");
    if (r.ok) {
      setSelectedId(null);
      setForm(null);
      void list.refetch();
    }
  }

  const setP = (i: number, patch: Partial<Practice>) => form && setForm({ ...form, practice: form.practice.map((p, j) => (j === i ? { ...p, ...patch } : p)) });

  const listPanel = (
    <aside className={cx("card s col gap-xs", form && "dt-only")} style={{ maxHeight: "calc(100dvh - 180px)", overflow: "auto" }}>
      <SearchBox value={q} onChange={setQ} placeholder="جستجوی درس" />
      {shown.map((l) => (
        <button key={l.id} type="button" className="row gap-s" onClick={() => setSelectedId(l.id)} style={{ padding: 10, borderRadius: 10, textAlign: "start", background: selectedId === l.id ? "var(--teal-1)" : undefined }} aria-current={selectedId === l.id ? "true" : undefined}>
          <Lvl level={l.level} />
          <span className={cx("sm m6 grow", isLatin(l.title) && "lat ltr")} style={{ textAlign: "start", minWidth: 0 }}>
            {l.title}
          </span>
          {l.isPublished ? null : <Pill>پیش‌نویس</Pill>}
        </button>
      ))}
      {shown.length === 0 ? <p className="sm mut" style={{ padding: 8 }}>درسی پیدا نشد.</p> : null}
    </aside>
  );

  return (
    <DashShell title="گرامر">
      <PageHead
        title="درس‌های گرامر"
        sub={`${fa(published)} درس منتشرشده · ${fa(lessons.length - published)} پیش‌نویس`}
        actions={
          <button type="button" className="btn pri" onClick={() => setSelectedId("new")}>
            <Icon name="plus" size="s" />
            درس تازه
          </button>
        }
      />
      {!staff ? (
        <div className="note navy">
          <Icon name="info" />
          <span className="sm">استادها پیش‌نویس خودشان را می‌نویسند و ویرایش می‌کنند؛ انتشار با پذیرش یا مدیر است. مثال‌ها و قواعد باید دقیق باشند؛ اگر مطمئن نیستید، در متن علامت بگذارید.</span>
        </div>
      ) : null}
      {list.isLoading ? (
        <LoadingCards n={2} h={200} />
      ) : list.error ? (
        <ErrorNote onRetry={() => void list.refetch()} />
      ) : (
        <div className="split rev t-stack" style={{ ["--aside" as string]: "300px" }}>
          {listPanel}
          {!form ? (
            full.isLoading ? (
              <LoadingCards n={1} h={320} />
            ) : (
              <Empty icon="note" title="درسی را انتخاب کنید" text="یا درس تازه بسازید. هر درس: توضیح ساده، ساختار، مثال‌ها، اشتباه‌های رایج و چند تمرین کوتاه." />
            )
          ) : (
            <form className="card col gap-m" onSubmit={(e) => void save(e)}>
              <button type="button" className="btn ghost sm m-only" style={{ alignSelf: "flex-start" }} onClick={() => { setSelectedId(null); setForm(null); }}>
                <Icon name="arrowR" size="s" />
                فهرست درس‌ها
              </button>
              <div className="fgrid" style={{ ["--c" as string]: 3 }}>
                <Field label="عنوان">
                  <input
                    className="inp"
                    value={form.title}
                    maxLength={200}
                    onChange={(e) => setForm({ ...form, title: e.target.value, slug: slugTouched.current ? form.slug : slugify(e.target.value) })}
                    required
                  />
                </Field>
                <Field label="نامک (slug)" hint="نشانی صفحه؛ فقط حروف لاتین و خط تیره">
                  <input className="inp ltr" value={form.slug} maxLength={120} onChange={(e) => { slugTouched.current = true; setForm({ ...form, slug: slugify(e.target.value) }); }} required />
                </Field>
                <Field label="سطح">
                  <select className="inp" value={form.level} onChange={(e) => setForm({ ...form, level: e.target.value })}>
                    {CEFR_LEVELS.map((l) => (
                      <option key={l} value={l}>
                        {l}
                      </option>
                    ))}
                  </select>
                </Field>
              </div>
              <Field label="خلاصه" hint="در فهرست گرامر و توضیحات متای صفحه نمایش داده می‌شود (حدود ۱۵۰ نویسه)">
                <textarea className="inp" rows={2} value={form.summary} maxLength={500} onChange={(e) => setForm({ ...form, summary: e.target.value })} required />
              </Field>
              <div className="row between wrap-r gap-s">
                <Seg<"w" | "p">
                  items={[
                    { value: "w", label: "ویرایش" },
                    { value: "p", label: "پیش‌نمایش" },
                  ]}
                  value={mode}
                  onChange={setMode}
                  label="حالت ویرایشگر"
                />
                {mode === "w" ? (
                  <div className="row gap-xs">
                    <button type="button" className="btn ghost sm ic" aria-label="تیتر" onClick={() => insert("\n## ")}>
                      <Icon name="type" size="s" />
                    </button>
                    <button type="button" className="btn ghost sm ic" aria-label="پررنگ" onClick={() => insert("**", "**")}>
                      <b>B</b>
                    </button>
                    <button type="button" className="btn ghost sm ic" aria-label="فهرست" onClick={() => insert("\n- ")}>
                      <Icon name="list" size="s" />
                    </button>
                    <button type="button" className="btn ghost sm ic" aria-label="ساختار (نقل‌قول)" onClick={() => insert("\n> ")}>
                      <Icon name="note" size="s" />
                    </button>
                  </div>
                ) : null}
              </div>
              {mode === "w" ? (
                <textarea ref={textRef} className="inp ltr" rows={16} value={form.contentMd} onChange={(e) => setForm({ ...form, contentMd: e.target.value })} style={{ fontFamily: "'IBM Plex Mono',monospace", fontSize: 13.5, lineHeight: 1.8 }} dir="auto" aria-label="متن درس (Markdown)" />
              ) : (
                <div className="well prose" style={{ maxWidth: "none" }} dangerouslySetInnerHTML={{ __html: preview || "<p>متنی نوشته نشده است.</p>" }} />
              )}

              <div className="col gap-s">
                <div className="row between">
                  <b className="sm">تمرین‌های کوتاه با جواب</b>
                  <button type="button" className="btn ghost sm" onClick={() => setForm({ ...form, practice: [...form.practice, { prompt: "", options: ["", "", ""], correctIndex: 0, explanation: "" }] })} disabled={form.practice.length >= 12}>
                    <Icon name="plus" size="s" />
                    تمرین
                  </button>
                </div>
                {form.practice.length === 0 ? <p className="xs mut">۳ تا ۵ تمرین چندگزینه‌ای با توضیح پاسخ، درس را کامل می‌کند.</p> : null}
                {form.practice.map((p, i) => (
                  <div key={i} className="col gap-s" style={{ padding: 12, border: "1px solid var(--line-2)", borderRadius: 12 }}>
                    <div className="row between">
                      <span className="xs mut">تمرین {fa(i + 1)}</span>
                      <button type="button" className="btn ghost xs ic" aria-label={`حذف تمرین ${fa(i + 1)}`} onClick={() => setForm({ ...form, practice: form.practice.filter((_, j) => j !== i) })}>
                        <Icon name="trash" size="s" />
                      </button>
                    </div>
                    <input className="inp ltr lat" value={p.prompt} onChange={(e) => setP(i, { prompt: e.target.value })} placeholder="She has been working here ___ 2022." maxLength={500} aria-label="متن تمرین" />
                    {p.options.map((o, j) => (
                      <div key={j} className="row gap-s">
                        <button type="button" className={cx("btn sm ic", p.correctIndex === j ? "pri" : "sec")} aria-label={`گزینهٔ ${fa(j + 1)} درست است`} aria-pressed={p.correctIndex === j} onClick={() => setP(i, { correctIndex: j })}>
                          <Icon name="check" size="s" />
                        </button>
                        <input className="inp ltr lat grow" value={o} onChange={(e) => setP(i, { options: p.options.map((x, k) => (k === j ? e.target.value : x)) })} maxLength={200} aria-label={`گزینهٔ ${fa(j + 1)}`} />
                      </div>
                    ))}
                    <div className="row gap-s">
                      {p.options.length < 4 ? (
                        <button type="button" className="btn ghost xs" onClick={() => setP(i, { options: [...p.options, ""] })}>
                          گزینهٔ دیگر
                        </button>
                      ) : null}
                    </div>
                    <input className="inp" value={p.explanation} onChange={(e) => setP(i, { explanation: e.target.value })} placeholder="توضیح پاسخ (فارسی)" maxLength={500} aria-label="توضیح پاسخ" />
                  </div>
                ))}
              </div>

              <div className="fgrid">
                <Field label="ترم مرتبط" hint="لینک «این مبحث را در کدام دوره می‌آموزید» در صفحهٔ درس" optional>
                  <select className="inp" value={form.relatedCourseId} onChange={(e) => setForm({ ...form, relatedCourseId: e.target.value })}>
                    <option value="">بدون پیوند</option>
                    {(courses.data ?? []).map((c) => (
                      <option key={c.id} value={c.id}>
                        {c.name} · {c.levelCode}
                      </option>
                    ))}
                  </select>
                </Field>
                <div className="col gap-s">
                  <span className="lbl">PDF درس</span>
                  <div className="row gap-s wrap-r">
                    <input ref={fileRef} type="file" hidden accept="application/pdf,.pdf" onChange={(e) => { const f = e.target.files?.[0]; if (f) void uploadPdf(f); e.target.value = ""; }} />
                    <button type="button" className="btn sec sm" disabled={uploading} onClick={() => fileRef.current?.click()}>
                      <Icon name="upload" size="s" />
                      {uploading ? "در حال بارگذاری…" : form.pdfPath ? "جایگزینی PDF" : "PDF درس"}
                    </button>
                    {form.pdfPath ? (
                      <>
                        <a className="lnk xs" href={form.pdfPath} target="_blank" rel="noopener noreferrer">
                          دیدن PDF
                        </a>
                        <button type="button" className="btn ghost xs" onClick={() => setForm({ ...form, pdfPath: "" })}>
                          برداشتن
                        </button>
                      </>
                    ) : null}
                  </div>
                </div>
              </div>

              <div className="row between wrap-r gap-s">
                <span className="row gap-s sm m6">
                  منتشرشده
                  <Switch on={form.isPublished} onChange={(v) => setForm({ ...form, isPublished: v })} label="انتشار درس" disabled={!staff} />
                </span>
                {!staff ? <span className="xs mut">انتشار با پذیرش یا مدیر</span> : null}
              </div>
              <div className="row gap-s wrap-r">
                <button type="submit" className="btn pri" disabled={busy}>
                  ذخیره
                </button>
                {form.id && form.isPublished ? (
                  <Link className="btn ghost" href={`/grammar/${form.slug}`} target="_blank">
                    <Icon name="ext" size="s" />
                    دیدن در سایت
                  </Link>
                ) : null}
                {form.id && staff ? (
                  <button type="button" className="btn bad-o ms-auto" disabled={busy} onClick={() => void remove()}>
                    حذف درس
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
