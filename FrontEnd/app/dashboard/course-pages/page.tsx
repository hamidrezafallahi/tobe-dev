"use client";

import ResponsiveList from "@components/ui/ResponsiveList";
import Link from "next/link";
import { useEffect, useMemo, useState, type FormEvent } from "react";

import DashShell from "@components/shell/DashShell";
import { Chips, Empty, ErrorNote, Field, Icon, LoadingCards, Lvl, Money, PageHead, Pill, SearchBox, Switch, cx, type Tone } from "@components/ui/kit";
import { useToast } from "@components/ui/overlay";
import { MODE_KEY } from "@components/site/levels";
import { toLatinDigits } from "@lib/fa";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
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

function statusOf(c: CoursePublicProfileAdmin): [MessageKey, Tone] {
  if (c.isPublished) return ["cpages.published", "ok"];
  if (c.hasProfile) return ["cpages.draft", "warn"];
  return ["cpages.noIntro", "out"];
}

/** Public text of each catalog course (only active + published courses appear on /courses). */
export default function CoursePagesDashboardPage() {
  const { t, num } = useI18n();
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
    const term = q.trim().toLowerCase();
    return !term || c.courseName.toLowerCase().includes(term) || c.programName.toLowerCase().includes(term) || c.levelCode.toLowerCase().includes(term);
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
    if (dirty && !window.confirm(t("cpages.discard"))) return;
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
    if (!form.language.trim()) return toast(t("cpages.langRequired"), true);
    if (!validImageUrl(form.imageUrl)) return toast(t("cpages.imageUrl"), true);
    const highlights = highlightsText(form.highlights);
    if (highlights.length > HIGHLIGHTS_MAX) return toast(t("cpages.highlightsMax", { max: HIGHLIGHTS_MAX }), true);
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
      t("cpages.saved")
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
    <aside className={cx("card s flex flex-col gap-1", selected && "dt-only")} style={{ maxHeight: "calc(100dvh - 180px)", overflow: "auto" }} aria-label={t("cpages.catalog")}>
      <SearchBox value={q} onChange={setQ} placeholder={t("cpages.search")} />
      <span className="xs mut" style={{ padding: "4px 8px" }}>
        {t("cpages.counts", { published, drafts, none: courses.length - published - drafts })}
      </span>
      <ResponsiveList>{shown.map((c) => {
        const [label, tone] = statusOf(c);
        const on = selectedId === c.courseId;
        return (
          <button
            key={c.courseId}
            type="button"
            className="flex items-center gap-2"
            onClick={() => select(c)}
            aria-current={on ? "true" : undefined}
            style={{ padding: 10, borderRadius: 10, textAlign: "start", background: on ? "var(--teal-1)" : undefined }}
          >
            <Lvl level={c.levelCode} />
            <span className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 0, minWidth: 0 }}>
              <span className={cx("sm m6", isLatin(c.courseName) && "lat ltr")} style={{ textAlign: "start" }}>
                {c.courseName}
              </span>
              <span className="xs mut">
                {c.programName}
                {c.courseIsActive ? "" : t("cpages.inactive")}
              </span>
            </span>
            <Pill tone={tone}>{t(label)}</Pill>
          </button>
        );
      })}</ResponsiveList>
      {shown.length === 0 ? <p className="sm mut" style={{ padding: 8 }}>{t("cpages.notFound")}</p> : null}
    </aside>
  );

  return (
    <DashShell title={t("cpages.title")}>
      <PageHead
        title={t("cpages.title")}
        sub={t("cpages.sub")}
        actions={
          staff ? (
            <Link className="btn sec" href="/courses" target="_blank" rel="noopener noreferrer">
              <Icon name="ext" size="s" />
              {t("cpages.onSite")}
            </Link>
          ) : undefined
        }
      />
      {!staff ? (
        <Empty icon="lock" title={t("cpages.staffOnly")} />
      ) : isLoading ? (
        <LoadingCards n={2} h={220} />
      ) : error ? (
        <ErrorNote text={error} onRetry={() => void refetch()} />
      ) : courses.length === 0 ? (
        <Empty
          icon="book"
          title={t("cpages.emptyT")}
          text={t("cpages.emptyS")}
          action={
            <Link className="btn pri sm" href="/dashboard/programs">
              {t("cpages.toCatalog")}
            </Link>
          }
        />
      ) : (
        <div className="grid grid-cols-1 items-start gap-5 sm:gap-6 desktop:gap-8 desktop:grid-cols-[var(--aside,360px)_minmax(0,1fr)] sm:grid-cols-[var(--aside-t,300px)_minmax(0,1fr)]" style={{ ["--aside" as string]: "300px", ["--aside-t" as string]: "240px" }}>
          {listPanel}
          {!selected || !form ? (
            <div className="card dt-only">
              <Empty icon="book" title={t("cpages.pickT")} text={t("cpages.pickS")} />
            </div>
          ) : (
            <form className="card flex flex-col gap-6" onSubmit={(e) => void save(e)} aria-label={t("cpages.introOf", { name: selected.courseName })}>
              <button type="button" className="btn ghost sm m-only" style={{ alignSelf: "flex-start" }} onClick={() => select(null)}>
                <Icon name="arrowR" size="s" />
                {t("cpages.backList")}
              </button>
              <div className="flex items-center flex-wrap gap-2">
                <Lvl level={selected.levelCode} large />
                <span className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 0, minWidth: 0 }}>
                  <b className={cx("h3", isLatin(selected.courseName) && "lat ltr")} style={{ textAlign: "start" }}>
                    {selected.courseName}
                  </b>
                  <span className="xs mut">{selected.programName}</span>
                </span>
                {dirty ? <Pill tone="warn">{t("cpages.unsaved")}</Pill> : <Pill tone={statusOf(selected)[1]}>{t(statusOf(selected)[0])}</Pill>}
              </div>

              <div className="well flex items-center flex-wrap gap-6 sm" aria-label={t("cpages.facts")}>
                <Lvl level={selected.levelCode} />
                {facts ? (
                  <>
                    {facts.defaultSessionCount ? <span>{t("cpages.sessions", { count: facts.defaultSessionCount })}</span> : null}
                    <span>{t("cpages.minutes", { count: facts.defaultDurationMinutes })}</span>
                    <span>{t("cpages.upTo", { count: facts.defaultCapacity })}</span>
                  </>
                ) : catalog.isLoading ? (
                  <span className="mut">{t("cpages.fetching")}</span>
                ) : null}
                {fee ? <Money amount={fee.amount} currency={fee.currency} /> : feePending ? null : <span className="mut">{t("cpages.noFee")}</span>}
                <span className="xs mut ms-auto flex items-center gap-1">
                  <Icon name="lock" size="s" />
                  {t("cpages.fromCatalog")}
                </span>
              </div>

              {!selected.courseIsActive ? (
                <div className="note warn">
                  <Icon name="alert" />
                  <span className="sm">{t("cpages.inactiveNote")}</span>
                </div>
              ) : null}

              <div className="fgrid">
                <Field label={t("cpages.language")} hint={t("cpages.languageHint")}>
                  <input className="inp" value={form.language} onChange={(e) => set("language", e.target.value)} maxLength={60} required />
                </Field>
                <Field label={t("cpages.order")} hint={t("cpages.orderHint")}>
                  <input className="inp ltr tabular-nums" inputMode="numeric" value={form.sortOrder} onChange={(e) => set("sortOrder", e.target.value)} maxLength={6} />
                </Field>
                <Field
                  label={t("cpages.image")}
                  optional
                  className="full"
                  hint={t("cpages.imageHint")}
                  error={validImageUrl(form.imageUrl) ? null : t("cpages.imageUrl")}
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

              <Field label={t("cpages.summary")} hint={t("cpages.summaryHint")}>
                <textarea className="inp" rows={2} value={form.shortDescription} onChange={(e) => set("shortDescription", e.target.value)} maxLength={500} />
              </Field>
              <Field label={t("cpages.about")}>
                <textarea className="inp" rows={6} value={form.description} onChange={(e) => set("description", e.target.value)} maxLength={8000} />
              </Field>

              <div className="flex flex-col gap-2" role="group" aria-labelledby="cp-highlights">
                <span className="lbl" id="cp-highlights">
                  {t("cpages.highlights")}
                </span>
                {form.highlights.map((h, i) => (
                  <div key={i} className="flex items-center gap-1">
                    <label className="min-w-0 flex-1" style={{ minWidth: 0 }}>
                      <span className="sr-only">{t("cpages.highlightN", { n: i + 1 })}</span>
                      <input className="inp" value={h} onChange={(e) => setHighlight(i, e.target.value)} maxLength={300} />
                    </label>
                    <button type="button" className="btn ghost sm ic" aria-label={t("cpages.moveUp", { n: i + 1 })} disabled={i === 0} onClick={() => moveHighlight(i)}>
                      <Icon name="chevU" size="s" />
                    </button>
                    <button type="button" className="btn ghost sm ic" aria-label={t("cpages.remove", { n: i + 1 })} onClick={() => removeHighlight(i)}>
                      <Icon name="x" size="s" />
                    </button>
                  </div>
                ))}
                <div className="flex items-center justify-between flex-wrap gap-2">
                  <button type="button" className="btn ghost sm" onClick={() => set("highlights", [...form.highlights, ""])} disabled={form.highlights.length >= 20}>
                    <Icon name="plus" size="s" />
                    {t("cpages.newHighlight")}
                  </button>
                  <span className={cx("xs", highlightsLength > HIGHLIGHTS_MAX ? "" : "faint")} style={highlightsLength > HIGHLIGHTS_MAX ? { color: "var(--bad)" } : undefined}>
                    {t("cpages.chars", { count: highlightsLength, max: num(HIGHLIGHTS_MAX) })}
                  </span>
                </div>
              </div>

              <Field label={t("cpages.audience")} optional hint={t("cpages.audienceHint")}>
                <textarea className="inp" rows={2} value={form.audience} onChange={(e) => set("audience", e.target.value)} maxLength={1000} />
              </Field>

              <div className="flex flex-col gap-2">
                <span className="lbl">{t("cpages.modes")}</span>
                <Chips<TeachingMode>
                  items={TEACHING_MODES.map((m) => ({ value: m, label: MODE_KEY[m] ? t(MODE_KEY[m]) : m, icon: form.teachingModes.includes(m) ? "check" : undefined }))}
                  value={form.teachingModes}
                  onChange={toggleMode}
                  label={t("cpages.modes")}
                />
              </div>

              <div className="flex items-center flex-wrap gap-2">
                <button type="submit" className="btn pri" disabled={busy}>
                  {busy ? t("common.saving") : t("common.save")}
                </button>
                {selected.isPublished && selected.courseIsActive ? (
                  <Link className="btn ghost" href={`/courses/${selected.courseId}`} target="_blank" rel="noopener noreferrer">
                    <Icon name="ext" size="s" />
                    {t("cpages.viewOnSite")}
                  </Link>
                ) : null}
                <span className="ms-auto flex items-center gap-2 sm m6">
                  {t("cpages.published")}
                  <Switch on={form.isPublished} onChange={(v) => set("isPublished", v)} label={t("cpages.publishSwitch")} />
                </span>
              </div>
            </form>
          )}
        </div>
      )}
    </DashShell>
  );
}
