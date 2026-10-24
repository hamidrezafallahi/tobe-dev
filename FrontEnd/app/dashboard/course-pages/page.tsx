"use client";

import Link from "next/link";
import { useEffect, useMemo, useState, type FormEvent } from "react";

import DashShell from "@components/shell/DashShell";
import { Chips, Empty, ErrorNote, Field, Icon, LoadingCards, Lvl, Money, PageHead, Pill, SearchBox, Switch, cx, type Tone } from "@components/ui/kit";
import { useToast } from "@components/ui/overlay";
import { fa, toLatinDigits } from "@lib/fa";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import { TEACHING_MODES, type CoursePublicProfileAdmin, type TeachingMode } from "@models/index";
import { useAppSelector } from "@store/index";

/** Catalog course (GET Courses) — read-only facts shown above the editor. */
type CatalogCourse = {
  id: number;
  name: string;
  levelCode: string;
  defaultCapacity: number;
  defaultSessionCount?: number | null;
  defaultDurationMinutes: number;
  syllabusSummary?: string | null;
  isActive: boolean;
};
type FeePlan = { id: number; courseId?: number | null; classId?: number | null; termId?: number | null; title: string; amount: number; currency: string };
type FormState = {
  language: string;
  shortDescription: string;
  description: string;
  highlights: string[];
  audience: string;
  imageUrl: string;
  teachingModes: TeachingMode[];
  isPublished: boolean;
  sortOrder: string;
};

const MODE_FA: Record<TeachingMode, string> = { Online: "آنلاین", Group: "گروهی", Private: "خصوصی", SemiPrivate: "نیمه‌خصوصی" };
const HIGHLIGHTS_MAX = 2000;
const isLatin = (s: string) => /[A-Za-z]/.test(s) && !/[؀-ۿ]/.test(s);
/** Same rule as the backend (PublicUrl.Normalize): an http(s) link or a site path starting with a single "/". */
function validImageUrl(raw: string) {
  const v = raw.trim();
  if (!v) return true;
  if (v.startsWith("/")) return !v.startsWith("//");
  try {
    const u = new URL(v);
    return u.protocol === "http:" || u.protocol === "https:";
  } catch {
    return false;
  }
}
const sortNum = (s: string) => parseInt(toLatinDigits(s).trim(), 10) || 0;

function toForm(c: CoursePublicProfileAdmin): FormState {
  const highlights = (c.highlights ?? "")
    .split(/\r?\n/)
    .map((h) => h.trim())
    .filter(Boolean);
  return {
    language: c.language ?? "",
    shortDescription: c.shortDescription ?? "",
    description: c.description ?? "",
    highlights: highlights.length ? highlights : [""],
    audience: c.audience ?? "",
    imageUrl: c.imageUrl ?? "",
    teachingModes: c.teachingModes ?? [],
    isPublished: c.isPublished,
    sortOrder: String(c.sortOrder ?? 0),
  };
}
const highlightsText = (rows: string[]) =>
  rows
    .map((h) => h.trim())
    .filter(Boolean)
    .join("\n");
/** Same shape as the saved profile so "unsaved changes" ignores blank highlight rows. */
const snapshot = (f: FormState) => JSON.stringify({ ...f, highlights: highlightsText(f.highlights), sortOrder: sortNum(f.sortOrder) });

function statusOf(c: CoursePublicProfileAdmin): [string, Tone] {
  if (c.isPublished) return ["منتشرشده", "ok"];
  if (c.hasProfile) return ["پیش‌نویس", "warn"];
  return ["بدون معرفی", "out"];
}

/** Public text of each catalog course (only active + published courses appear on /courses). */
export default function CoursePagesDashboardPage() {
  const role = useAppSelector((s) => s.auth.role);
  const staff = hasStaffAccess(role);
  const toast = useToast();
  const { data, isLoading, error, refetch } = useApi<CoursePublicProfileAdmin[]>(staff ? "PublicCourses/admin" : null, { id: "course-pages-admin" });
  const catalog = useApi<CatalogCourse[]>(staff ? "Courses" : null, { id: "courses" });
  const { run, busy } = useAction();
  const [q, setQ] = useState("");
  const [selectedId, setSelectedId] = useState<number | null>(null);
  const [wanted, setWanted] = useState<number | null>(null);
  const [form, setForm] = useState<FormState | null>(null);

  const courses = useMemo(() => data ?? [], [data]);
  const selected = courses.find((c) => c.courseId === selectedId) ?? null;
  const facts = (catalog.data ?? []).find((c) => c.id === selectedId) ?? null;
  const fees = useApi<FeePlan[]>(staff && selectedId ? `FeePlans?courseId=${selectedId}` : null, { id: `course-fee-${selectedId ?? 0}` });
  const fee = (fees.data ?? []).find((p) => p.courseId === selectedId && !p.classId && !p.termId) ?? null;
  // While switching course the previous course's plans are still cached; do not flash "not set".
  const feePending = fees.isLoading || fees.isFetching;
  const dirty = Boolean(form && selected && snapshot(form) !== snapshot(toForm(selected)));

  const published = courses.filter((c) => c.isPublished).length;
  const drafts = courses.filter((c) => !c.isPublished && c.hasProfile).length;
  const shown = courses.filter((c) => {
    const t = q.trim().toLowerCase();
    return !t || c.courseName.toLowerCase().includes(t) || c.programName.toLowerCase().includes(t) || c.levelCode.toLowerCase().includes(t);
  });
  const highlightsLength = form ? highlightsText(form.highlights).length : 0;

  // ?course=<id> preselects a course (read once on mount; no useSearchParams).
  useEffect(() => {
    const id = Number(new URLSearchParams(window.location.search).get("course"));
    if (Number.isInteger(id) && id > 0) setWanted(id);
  }, []);
  useEffect(() => {
    if (wanted === null || !data) return;
    const c = data.find((x) => x.courseId === wanted);
    if (c) {
      setSelectedId(c.courseId);
      setForm(toForm(c));
    }
    setWanted(null);
  }, [wanted, data]);
  // Warn before leaving the page with unsaved edits.
  useEffect(() => {
    if (!dirty) return;
    const onLeave = (e: BeforeUnloadEvent) => {
      e.preventDefault();
      e.returnValue = "";
    };
    window.addEventListener("beforeunload", onLeave);
    return () => window.removeEventListener("beforeunload", onLeave);
  }, [dirty]);

  function select(c: CoursePublicProfileAdmin | null) {
    if (c?.courseId === selectedId) return;
    if (dirty && !window.confirm("تغییرات ذخیره‌نشده از بین می‌رود. ادامه می‌دهید؟")) return;
    setSelectedId(c?.courseId ?? null);
    setForm(c ? toForm(c) : null);
    try {
      const url = new URL(window.location.href);
      if (c) url.searchParams.set("course", String(c.courseId));
      else url.searchParams.delete("course");
      window.history.replaceState(window.history.state, "", url.toString());
    } catch {
      /* URL sync is a convenience only */
    }
  }

  async function save(e: FormEvent) {
    e.preventDefault();
    if (!form || !selected || busy) return;
    if (!form.language.trim()) return toast("زبان دوره الزامی است.", true);
    if (!validImageUrl(form.imageUrl)) return toast("آدرس تصویر باید با http(s) یا / شروع شود.", true);
    const highlights = highlightsText(form.highlights);
    if (highlights.length > HIGHLIGHTS_MAX) return toast(`ویژگی‌ها روی هم حداکثر ${fa(HIGHLIGHTS_MAX)} نویسه است.`, true);
    const r = await run<CoursePublicProfileAdmin>(
      `PublicCourses/${selected.courseId}/profile`,
      "PUT",
      {
        language: form.language.trim(),
        shortDescription: form.shortDescription.trim() || null,
        description: form.description.trim() || null,
        highlights: highlights || null,
        audience: form.audience.trim() || null,
        imageUrl: form.imageUrl.trim() || null,
        teachingModes: form.teachingModes,
        isPublished: form.isPublished,
        sortOrder: sortNum(form.sortOrder),
      },
      "ذخیره شد"
    );
    if (!r.ok) return;
    // The server trims/normalizes the text; show exactly what was saved so "unsaved" clears.
    if (r.data && r.data.courseId === selected.courseId) setForm(toForm(r.data));
    void refetch();
  }

  const set = <K extends keyof FormState>(key: K, value: FormState[K]) => setForm((f) => (f ? { ...f, [key]: value } : f));
  const setHighlight = (i: number, value: string) => form && set("highlights", form.highlights.map((h, j) => (j === i ? value : h)));
  const moveHighlight = (i: number) => {
    if (!form || i === 0) return;
    const next = [...form.highlights];
    [next[i - 1], next[i]] = [next[i], next[i - 1]];
    set("highlights", next);
  };
  const removeHighlight = (i: number) => form && set("highlights", form.highlights.length > 1 ? form.highlights.filter((_, j) => j !== i) : [""]);
  const toggleMode = (m: TeachingMode) =>
    form && set("teachingModes", form.teachingModes.includes(m) ? form.teachingModes.filter((x) => x !== m) : TEACHING_MODES.filter((x) => x === m || form.teachingModes.includes(x)));

  const listPanel = (
    <aside className={cx("card s col gap-xs", selected && "dt-only")} style={{ maxHeight: "calc(100dvh - 180px)", overflow: "auto" }} aria-label="دوره‌های کاتالوگ">
      <SearchBox value={q} onChange={setQ} placeholder="جستجوی دوره" />
      <span className="xs mut" style={{ padding: "4px 8px" }}>
        {fa(published)} منتشرشده · {fa(drafts)} پیش‌نویس · {fa(courses.length - published - drafts)} بدون معرفی
      </span>
      {shown.map((c) => {
        const [label, tone] = statusOf(c);
        const on = selectedId === c.courseId;
        return (
          <button
            key={c.courseId}
            type="button"
            className="row gap-s"
            onClick={() => select(c)}
            aria-current={on ? "true" : undefined}
            style={{ padding: 10, borderRadius: 10, textAlign: "start", background: on ? "var(--teal-1)" : undefined }}
          >
            <Lvl level={c.levelCode} />
            <span className="col grow" style={{ gap: 0, minWidth: 0 }}>
              <span className={cx("sm m6", isLatin(c.courseName) && "lat ltr")} style={{ textAlign: "right" }}>
                {c.courseName}
              </span>
              <span className="xs mut">
                {c.programName}
                {c.courseIsActive ? "" : " · غیرفعال"}
              </span>
            </span>
            <Pill tone={tone}>{label}</Pill>
          </button>
        );
      })}
      {shown.length === 0 ? <p className="sm mut" style={{ padding: 8 }}>دوره‌ای پیدا نشد.</p> : null}
    </aside>
  );

  return (
    <DashShell title="صفحهٔ دوره‌ها">
      <PageHead
        title="صفحهٔ دوره‌ها"
        sub="متن عمومی هر دورهٔ کاتالوگ؛ فقط دوره‌های فعالِ منتشرشده در سایت دیده می‌شوند."
        actions={
          staff ? (
            <Link className="btn sec" href="/courses" target="_blank" rel="noopener noreferrer">
              <Icon name="ext" size="s" />
              دوره‌ها در سایت
            </Link>
          ) : undefined
        }
      />
      {!staff ? (
        <Empty icon="lock" title="این بخش برای پذیرش و مدیر است" />
      ) : isLoading ? (
        <LoadingCards n={2} h={220} />
      ) : error ? (
        <ErrorNote onRetry={() => void refetch()} />
      ) : courses.length === 0 ? (
        <Empty
          icon="book"
          title="هنوز دوره‌ای در کاتالوگ تعریف نشده است"
          text="اول دوره را در کاتالوگ بسازید؛ بعد متن معرفی‌اش را اینجا بنویسید."
          action={
            <Link className="btn pri sm" href="/dashboard/programs">
              رفتن به کاتالوگ
            </Link>
          }
        />
      ) : (
        <div className="split rev" style={{ ["--aside" as string]: "300px", ["--aside-t" as string]: "240px" }}>
          {listPanel}
          {!selected || !form ? (
            <div className="card dt-only">
              <Empty icon="book" title="یک دوره را از فهرست انتخاب کنید" text="سطح، تعداد جلسات، ظرفیت، شهریه و کلاس‌های باز از اطلاعات خود دوره خوانده می‌شود؛ اینجا فقط متن معرفی را می‌نویسید." />
            </div>
          ) : (
            <form className="card col gap-l" onSubmit={(e) => void save(e)} aria-label={`معرفی ${selected.courseName}`}>
              <button type="button" className="btn ghost sm m-only" style={{ alignSelf: "flex-start" }} onClick={() => select(null)}>
                <Icon name="arrowR" size="s" />
                فهرست دوره‌ها
              </button>
              <div className="row wrap-r gap-s">
                <Lvl level={selected.levelCode} large />
                <span className="col grow" style={{ gap: 0, minWidth: 0 }}>
                  <b className={cx("h3", isLatin(selected.courseName) && "lat ltr")} style={{ textAlign: "right" }}>
                    {selected.courseName}
                  </b>
                  <span className="xs mut">{selected.programName}</span>
                </span>
                {dirty ? <Pill tone="warn">ذخیره‌نشده</Pill> : <Pill tone={statusOf(selected)[1]}>{statusOf(selected)[0]}</Pill>}
              </div>

              <div className="well row wrap-r gap-l sm" aria-label="اطلاعات کاتالوگ (فقط خواندنی)">
                <Lvl level={selected.levelCode} />
                {facts ? (
                  <>
                    {facts.defaultSessionCount ? <span>{fa(facts.defaultSessionCount)} جلسه</span> : null}
                    <span>{fa(facts.defaultDurationMinutes)} دقیقه</span>
                    <span>تا {fa(facts.defaultCapacity)} نفر</span>
                  </>
                ) : catalog.isLoading ? (
                  <span className="mut">در حال دریافت…</span>
                ) : null}
                {fee ? <Money amount={fee.amount} currency={fee.currency} /> : feePending ? null : <span className="mut">شهریهٔ دوره تعیین نشده</span>}
                <span className="xs mut ms-auto row gap-xs">
                  <Icon name="lock" size="s" />
                  از کاتالوگ و شهریه
                </span>
              </div>

              {!selected.courseIsActive ? (
                <div className="note warn">
                  <Icon name="alert" />
                  <span className="sm">این دوره در کاتالوگ غیرفعال است و تا فعال‌سازی در سایت نمایش داده نمی‌شود.</span>
                </div>
              ) : null}

              <div className="fgrid">
                <Field label="زبان" hint="مثلاً انگلیسی؛ برای فیلتر صفحهٔ دوره‌ها">
                  <input className="inp" value={form.language} onChange={(e) => set("language", e.target.value)} maxLength={60} required />
                </Field>
                <Field label="ترتیب نمایش" hint="عدد کوچک‌تر بالاتر نمایش داده می‌شود">
                  <input className="inp ltr num" inputMode="numeric" value={form.sortOrder} onChange={(e) => set("sortOrder", e.target.value)} maxLength={6} />
                </Field>
                <Field
                  label="آدرس تصویر"
                  optional
                  className="full"
                  hint="لینک http(s) یا مسیری در سایت که با / شروع می‌شود"
                  error={validImageUrl(form.imageUrl) ? null : "آدرس تصویر باید با http(s) یا / شروع شود."}
                >
                  <input
                    className={cx("inp ltr", !validImageUrl(form.imageUrl) && "err")}
                    type="text"
                    inputMode="url"
                    dir="ltr"
                    value={form.imageUrl}
                    onChange={(e) => set("imageUrl", e.target.value)}
                    maxLength={500}
                    placeholder="https://…"
                    aria-invalid={!validImageUrl(form.imageUrl) || undefined}
                  />
                </Field>
              </div>

              <Field label="خلاصه" hint="روی کارت دوره در فهرست دوره‌ها نمایش داده می‌شود">
                <textarea className="inp" rows={2} value={form.shortDescription} onChange={(e) => set("shortDescription", e.target.value)} maxLength={500} />
              </Field>
              <Field label="دربارهٔ دوره">
                <textarea className="inp" rows={6} value={form.description} onChange={(e) => set("description", e.target.value)} maxLength={8000} />
              </Field>

              <div className="col gap-s" role="group" aria-labelledby="cp-highlights">
                <span className="lbl" id="cp-highlights">
                  ویژگی‌ها
                </span>
                {form.highlights.map((h, i) => (
                  <div key={i} className="row gap-xs">
                    <label className="grow" style={{ minWidth: 0 }}>
                      <span className="sr">ویژگی {fa(i + 1)}</span>
                      <input className="inp" value={h} onChange={(e) => setHighlight(i, e.target.value)} maxLength={300} />
                    </label>
                    <button type="button" className="btn ghost sm ic" aria-label={`بالا بردن ویژگی ${fa(i + 1)}`} disabled={i === 0} onClick={() => moveHighlight(i)}>
                      <Icon name="chevU" size="s" />
                    </button>
                    <button type="button" className="btn ghost sm ic" aria-label={`حذف ویژگی ${fa(i + 1)}`} onClick={() => removeHighlight(i)}>
                      <Icon name="x" size="s" />
                    </button>
                  </div>
                ))}
                <div className="row between wrap-r gap-s">
                  <button type="button" className="btn ghost sm" onClick={() => set("highlights", [...form.highlights, ""])} disabled={form.highlights.length >= 20}>
                    <Icon name="plus" size="s" />
                    ویژگی تازه
                  </button>
                  <span className={cx("xs", highlightsLength > HIGHLIGHTS_MAX ? "" : "faint")} style={highlightsLength > HIGHLIGHTS_MAX ? { color: "var(--bad)" } : undefined}>
                    {fa(highlightsLength)} از {fa(HIGHLIGHTS_MAX)} نویسه
                  </span>
                </div>
              </div>

              <Field label="مناسب برای" optional hint="چه کسانی این دوره را بردارند">
                <textarea className="inp" rows={2} value={form.audience} onChange={(e) => set("audience", e.target.value)} maxLength={1000} />
              </Field>

              <div className="col gap-s">
                <span className="lbl">نحوهٔ برگزاری</span>
                <Chips<TeachingMode>
                  items={TEACHING_MODES.map((m) => ({ value: m, label: MODE_FA[m], icon: form.teachingModes.includes(m) ? "check" : undefined }))}
                  value={form.teachingModes}
                  onChange={toggleMode}
                  label="نحوهٔ برگزاری"
                />
              </div>

              <div className="row wrap-r gap-s">
                <button type="submit" className="btn pri" disabled={busy}>
                  {busy ? "در حال ذخیره…" : "ذخیره"}
                </button>
                {selected.isPublished && selected.courseIsActive ? (
                  <Link className="btn ghost" href={`/courses/${selected.courseId}`} target="_blank" rel="noopener noreferrer">
                    <Icon name="ext" size="s" />
                    مشاهده در سایت
                  </Link>
                ) : null}
                <span className="ms-auto row gap-s sm m6">
                  منتشرشده
                  <Switch on={form.isPublished} onChange={(v) => set("isPublished", v)} label="نمایش در سایت (منتشرشده)" />
                </span>
              </div>
            </form>
          )}
        </div>
      )}
    </DashShell>
  );
}
