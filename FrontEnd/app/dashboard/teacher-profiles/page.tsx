"use client";

import Link from "next/link";
import { useEffect, useMemo, useState, useSyncExternalStore, type FormEvent } from "react";

import ResponsiveList from "@components/ui/ResponsiveList";
import DashShell from "@components/shell/DashShell";
import { MODE_KEY, TeacherCard } from "@components/site/blocks";
import DataTable from "@components/ui/DataTable";
import { Av, Chips, Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Ph, Pill, SearchBox, Switch, cx } from "@components/ui/kit";
import { Drawer, useToast } from "@components/ui/overlay";
import { toLatinDigits } from "@lib/fa";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import { CEFR_LEVELS, TEACHING_MODES, type PublicTeacherCard, type TeacherLanguage, type TeacherProfileAdmin, type TeachingMode } from "@models/index";
import { useAppSelector } from "@store/index";

/** Admin DTO also carries the intro video link (not yet in the shared model). */
type Teacher = TeacherProfileAdmin;
type Form = {
  headline: string;
  bio: string;
  teachingStyle: string;
  photoUrl: string;
  introVideoUrl: string;
  yearsOfExperience: string;
  sortOrder: string;
  teachingModes: TeachingMode[];
  languages: TeacherLanguage[];
  isPublished: boolean;
};
type Errors = Partial<Record<"years" | "photo" | "video" | "sort" | "lang", MessageKey>>;
type ListFilter = "all" | "published" | "draft" | "none";
type Edit = { userId: number; form: Form };

const FORM_ID = "teacher-profile-form";
const MAX_LANGS = 10;
const LANG_SUGGEST = ["انگلیسی", "آلمانی", "فرانسوی", "اسپانیایی", "ایتالیایی", "ترکی استانبولی", "عربی", "روسی", "چینی", "ژاپنی", "کره‌ای"];
const EMPTY_LANG: TeacherLanguage = { language: "", levels: [] };

function toForm(t: Teacher): Form {
  return {
    headline: t.headline ?? "",
    bio: t.bio ?? "",
    teachingStyle: t.teachingStyle ?? "",
    photoUrl: t.photoUrl ?? "",
    introVideoUrl: t.introVideoUrl ?? "",
    yearsOfExperience: t.yearsOfExperience != null ? String(t.yearsOfExperience) : "",
    sortOrder: String(t.sortOrder ?? 0),
    teachingModes: t.teachingModes ?? [],
    languages: t.languages.length > 0 ? t.languages.map((l) => ({ language: l.language, levels: [...l.levels] })) : [EMPTY_LANG],
    isPublished: t.isPublished,
  };
}

/** Same rule as the backend (PublicUrl): http(s) link or a site path starting with a single "/". */
function validUrl(raw: string) {
  const u = raw.trim();
  if (u.startsWith("/")) return !u.startsWith("//");
  try {
    const p = new URL(u).protocol;
    return p === "https:" || p === "http:";
  } catch {
    return false;
  }
}

function errorsOf(f: Form): Errors {
  const e: Errors = {};
  const years = toLatinDigits(f.yearsOfExperience.trim());
  if (years && (!/^\d+$/.test(years) || Number(years) > 70)) e.years = "tprof.err.years";
  if (f.photoUrl.trim() && !validUrl(f.photoUrl)) e.photo = "tprof.err.url";
  if (f.introVideoUrl.trim() && !validUrl(f.introVideoUrl)) e.video = "tprof.err.url";
  const sort = toLatinDigits(f.sortOrder.trim());
  if (sort && !/^-?\d+$/.test(sort)) e.sort = "tprof.err.sort";
  if (f.languages.some((l) => !l.language.trim() && l.levels.length > 0)) e.lang = "tprof.err.lang";
  return e;
}

function previewOf(t: Teacher, f: Form): PublicTeacherCard {
  const years = Number(toLatinDigits(f.yearsOfExperience.trim()));
  return {
    id: t.profileId ?? 0,
    fullName: t.fullName,
    headline: f.headline.trim() || null,
    photoUrl: f.photoUrl.trim() && validUrl(f.photoUrl) ? f.photoUrl.trim() : null,
    yearsOfExperience: Number.isInteger(years) && years > 0 ? years : null,
    teachingModes: f.teachingModes,
    languages: f.languages.filter((l) => l.language.trim()).map((l) => ({ language: l.language.trim(), levels: l.levels })),
    rating: { average: 0, count: 0 },
  };
}

const stateOf = (t: Teacher): Exclude<ListFilter, "all"> => (t.isPublished ? "published" : t.profileId ? "draft" : "none");

function StatePill({ t: teacher }: { t: Teacher }) {
  const { t } = useI18n();
  const s = stateOf(teacher);
  if (s === "published")
    return (
      <Pill tone="ok" dot>
        {t("tprof.published")}
      </Pill>
    );
  return s === "draft" ? <Pill>{t("tprof.draft")}</Pill> : <Pill tone="out">{t("tprof.none")}</Pill>;
}

function useMedia(query: string) {
  return useSyncExternalStore(
    (cb) => {
      const m = window.matchMedia(query);
      m.addEventListener("change", cb);
      return () => m.removeEventListener("change", cb);
    },
    () => window.matchMedia(query).matches,
    () => false
  );
}

/** One public profile per teacher: list with publish state beside the editor (drawer on narrow screens). */
export default function TeacherProfilesPage() {
  const { t } = useI18n();
  const role = useAppSelector((s) => s.auth.role);
  const staff = hasStaffAccess(role);
  const toast = useToast();
  const { data, isLoading, error, refetch } = useApi<Teacher[]>(staff ? "Teachers/admin" : null, { id: "teacher-profiles-admin" });
  const { run, busy } = useAction();
  const narrow = useMedia("(max-width: 899px)");
  const [q, setQ] = useState("");
  const [filter, setFilter] = useState<ListFilter>("all");
  const [selId, setSelId] = useState<number | null>(null);
  const [drawer, setDrawer] = useState(false);
  const [edit, setEdit] = useState<Edit | null>(null);
  const [tried, setTried] = useState(false);

  const teachers = useMemo(() => data ?? [], [data]);
  const count = (s: ListFilter) => (s === "all" ? teachers.length : teachers.filter((tc) => stateOf(tc) === s).length);
  const term = toLatinDigits(q.trim()).toLowerCase();
  const list = teachers
    .filter((tc) => filter === "all" || stateOf(tc) === filter)
    .filter((tc) => !term || tc.fullName.toLowerCase().includes(term) || tc.email.toLowerCase().includes(term) || (tc.headline ?? "").toLowerCase().includes(term));

  // Desktop shows the first teacher until one is picked; narrow screens open the editor in a drawer.
  const activeId = selId ?? (narrow ? null : teachers[0]?.userId ?? null);
  const active = teachers.find((tc) => tc.userId === activeId) ?? null;
  const baseline = useMemo(() => (active ? toForm(active) : null), [active]);
  const form = active ? (edit?.userId === active.userId ? edit.form : baseline) : null;
  const dirty = Boolean(form && baseline && JSON.stringify(form) !== JSON.stringify(baseline));
  const errors = form ? errorsOf(form) : {};
  const shownErrors: Errors = tried ? errors : {};
  const suggestions = useMemo(() => [...new Set([...LANG_SUGGEST, ...teachers.flatMap((tc) => tc.languages.map((l) => l.language))])], [teachers]);

  useEffect(() => {
    if (!dirty) return;
    const warn = (e: BeforeUnloadEvent) => e.preventDefault();
    window.addEventListener("beforeunload", warn);
    return () => window.removeEventListener("beforeunload", warn);
  }, [dirty]);

  function setForm(next: Form) {
    if (active) setEdit({ userId: active.userId, form: next });
  }
  function confirmDiscard() {
    return !dirty || window.confirm(t("tprof.discard"));
  }
  function pick(tc: Teacher) {
    if (tc.userId === activeId) {
      if (narrow) setDrawer(true);
      return;
    }
    if (!confirmDiscard()) return;
    setEdit(null);
    setTried(false);
    setSelId(tc.userId);
    if (narrow) setDrawer(true);
  }
  function closeDrawer() {
    if (!confirmDiscard()) return;
    setEdit(null);
    setTried(false);
    setDrawer(false);
  }

  async function save(e: FormEvent) {
    e.preventDefault();
    if (!active || !form) return;
    setTried(true);
    if (Object.keys(errors).length) {
      toast(t("tprof.fixErrors"), true);
      return;
    }
    const years = toLatinDigits(form.yearsOfExperience.trim());
    const r = await run<Teacher>(
      `Teachers/admin/${active.userId}`,
      "PUT",
      {
        headline: form.headline.trim() || null,
        bio: form.bio.trim() || null,
        teachingStyle: form.teachingStyle.trim() || null,
        photoUrl: form.photoUrl.trim() || null,
        yearsOfExperience: years === "" ? null : Number(years),
        teachingModes: form.teachingModes,
        languages: form.languages.filter((l) => l.language.trim()).map((l) => ({ language: l.language.trim(), levels: l.levels })),
        isPublished: form.isPublished,
        sortOrder: Number(toLatinDigits(form.sortOrder.trim())) || 0,
        introVideoUrl: form.introVideoUrl.trim() || null,
      },
      form.isPublished ? t("tprof.savedPublic") : t("tprof.saved")
    );
    if (!r.ok) return;
    setTried(false);
    setEdit(r.data ? { userId: active.userId, form: toForm(r.data) } : null);
    void refetch();
    if (narrow) setDrawer(false);
  }

  const actions = active ? (
    <>
      <button type="submit" form={FORM_ID} className={cx("btn pri", narrow && "min-w-0 flex-1")} disabled={busy}>
        {busy ? t("common.saving") : t("common.save")}
      </button>
      {dirty ? (
        <button type="button" className={cx("btn ghost", narrow && "min-w-0 flex-1")} onClick={() => setEdit(null)}>
          <Icon name="undo" size="s" />
          {t("tprof.revert")}
        </button>
      ) : null}
      {!narrow && active.profileId && active.isPublished ? (
        <Link className="btn ghost" href={`/teachers/${active.profileId}`} target="_blank" rel="noopener noreferrer">
          <Icon name="ext" size="s" />
          {t("tprof.viewOnSite")}
        </Link>
      ) : null}
      {!narrow && dirty ? <span className="xs ms-auto" style={{ color: "var(--warn)" }}>{t("tprof.unsaved")}</span> : null}
    </>
  ) : null;

  const preview =
    active && form ? (
      <div className="flex flex-col gap-2">
        <div className="flex items-center justify-between flex-wrap gap-2">
          <span className="lbl">{t("tprof.cardPreview")}</span>
          {!form.isPublished ? <span className="xs faint">{t("tprof.notOnSite")}</span> : null}
        </div>
        <div inert style={{ maxWidth: 320 }}>
          <TeacherCard t={previewOf(active, form)} />
        </div>
      </div>
    ) : null;

  const listCard = (
    <aside className="card s flex flex-col gap-2" aria-label={t("tprof.list")}>
      <SearchBox value={q} onChange={setQ} placeholder={t("tprof.search")} />
      <Chips<ListFilter>
        items={[
          { value: "all", label: t("tprof.all"), count: count("all") },
          { value: "published", label: t("tprof.published"), count: count("published") },
          { value: "draft", label: t("tprof.draft"), count: count("draft") },
          { value: "none", label: t("tprof.none"), count: count("none") },
        ]}
        value={filter}
        onChange={setFilter}
        scroll
        label={t("tprof.profileState")}
      />
      <div className="flex flex-col gap-1" style={narrow ? undefined : { maxHeight: "min(60vh, 560px)", overflowY: "auto" }}>
        {list.length === 0 ? (
          <p className="xs faint" style={{ padding: 8 }}>
            {t("tprof.noneFilter")}
          </p>
        ) : (
          <ResponsiveList resetKey={JSON.stringify([filter, q])}>{list.map((tc) => {
            const on = !narrow && tc.userId === activeId;
            return (
              <button
                key={tc.userId}
                type="button"
                className="flex items-center gap-2"
                aria-current={on ? "true" : undefined}
                onClick={() => pick(tc)}
                style={{ padding: 8, borderRadius: 10, textAlign: "start", width: "100%", background: on ? "var(--teal-1)" : undefined }}
              >
                <Av name={tc.fullName} size="s" src={tc.photoUrl} />
                <span className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 0 }}>
                  <span className="sm m6" style={{ overflow: "hidden", textOverflow: "ellipsis", whiteSpace: "nowrap" }}>
                    {tc.fullName}
                  </span>
                  <span className="xs faint ltr" style={{ textAlign: "start", overflow: "hidden", textOverflow: "ellipsis", whiteSpace: "nowrap" }}>
                    {tc.email}
                  </span>
                </span>
                <StatePill t={tc} />
                {narrow ? <Icon name="chevL" size="s" /> : null}
              </button>
            );
          })}</ResponsiveList>
        )}
      </div>
    </aside>
  );

  const editor =
    active && form ? (
      <ProfileForm
        teacher={active}
        form={form}
        onChange={setForm}
        onSubmit={(e) => void save(e)}
        errors={shownErrors}
        suggestions={suggestions}
        showName={!narrow}
      />
    ) : null;

  return (
    <DashShell title={t("tprof.title")}>
      <PageHead
        title={t("tprof.title")}
        sub={t("tprof.sub")}
        actions={
          <Link className="btn sec" href="/teachers" target="_blank" rel="noopener noreferrer">
            <Icon name="ext" size="s" />
            {t("tprof.sitePage")}
          </Link>
        }
      />
      {!staff ? (
        <Empty icon="lock" title={t("abar.staffOnlyT")} text={t("abar.staffOnlyS")} />
      ) : isLoading ? (
        <LoadingCards n={2} h={200} />
      ) : error ? (
        <ErrorNote text={error} onRetry={() => void refetch()} />
      ) : teachers.length === 0 ? (
        <Empty
          icon="users"
          title={t("tprof.emptyT")}
          text={t("tprof.emptyS")}
          action={
            <Link className="btn sec sm" href="/dashboard/users">
              {t("tprof.toUsers")}
            </Link>
          }
        />
      ) : narrow ? (
        <>
          {listCard}
          <Drawer
            open={drawer && active !== null}
            onClose={closeDrawer}
            title={active?.fullName ?? ""}
            sub={t("tprof.publicPage")}
            footer={actions}
          >
            {editor}
            {preview}
            {active?.profileId && active.isPublished ? (
              <Link className="lnk sm" href={`/teachers/${active.profileId}`} target="_blank" rel="noopener noreferrer">
                <Icon name="ext" size="s" />
                {t("tprof.viewPage")}
              </Link>
            ) : null}
          </Drawer>
        </>
      ) : (
        <div className="grid grid-cols-1 items-start gap-5 sm:gap-6 desktop:gap-8 desktop:grid-cols-[var(--aside,360px)_minmax(0,1fr)] sm:grid-cols-[var(--aside-t,300px)_minmax(0,1fr)]" style={{ ["--aside" as string]: "280px", ["--aside-t" as string]: "240px" }}>
          <div className="flex flex-col gap-4">
            {listCard}
            {preview ? <div className="card s">{preview}</div> : null}
          </div>
          <section className="card flex flex-col gap-6" aria-label={t("tprof.editProfile")}>
            {editor}
            <div className="flex items-center flex-wrap gap-2">{actions}</div>
          </section>
        </div>
      )}
    </DashShell>
  );
}

function ProfileForm({
  teacher,
  form,
  onChange,
  onSubmit,
  errors,
  suggestions,
  showName,
}: {
  teacher: Teacher;
  form: Form;
  onChange: (f: Form) => void;
  onSubmit: (e: FormEvent) => void;
  errors: Errors;
  suggestions: string[];
  showName: boolean;
}) {
  const { t, num } = useI18n();
  const set = <K extends keyof Form>(key: K, value: Form[K]) => onChange({ ...form, [key]: value });
  const photo = form.photoUrl.trim() && validUrl(form.photoUrl) ? form.photoUrl.trim() : null;
  const video = form.introVideoUrl.trim() && validUrl(form.introVideoUrl) ? form.introVideoUrl.trim() : null;
  const rows = form.languages.map((lang, index) => ({ lang, index }));

  function setLang(index: number, next: TeacherLanguage) {
    set(
      "languages",
      form.languages.map((l, i) => (i === index ? next : l))
    );
  }
  function toggleLevel(index: number, level: string) {
    const lang = form.languages[index];
    const levels = lang.levels.includes(level) ? lang.levels.filter((l) => l !== level) : CEFR_LEVELS.filter((l) => l === level || lang.levels.includes(l));
    setLang(index, { ...lang, levels: [...levels] });
  }
  function removeLang(index: number) {
    set("languages", form.languages.length > 1 ? form.languages.filter((_, i) => i !== index) : [EMPTY_LANG]);
  }
  function toggleMode(mode: TeachingMode) {
    set("teachingModes", form.teachingModes.includes(mode) ? form.teachingModes.filter((m) => m !== mode) : TEACHING_MODES.filter((m) => m === mode || form.teachingModes.includes(m)));
  }
  const missing = [!photo && t("tprof.missPhoto"), !form.headline.trim() && t("tprof.missHeadline"), !form.bio.trim() && t("tprof.missBio")].filter(Boolean) as string[];

  return (
    <form id={FORM_ID} className="flex flex-col gap-6" onSubmit={onSubmit} noValidate>
      <div className="flex items-center gap-6 flex-wrap">
        <Ph src={photo} alt={t("tprof.photoOf", { name: teacher.fullName })} icon="user" style={{ width: 96, height: 96, borderRadius: "50%", flex: "none" }} />
        <div className="flex flex-col gap-1 min-w-0 flex-1" style={{ minWidth: 160 }}>
          {showName ? <b className="h2">{teacher.fullName}</b> : null}
          <span className="xs mut ltr" style={{ textAlign: "start", overflowWrap: "anywhere" }}>
            {teacher.email}
          </span>
          <span className="flex items-center flex-wrap gap-1">
            <StatePill t={teacher} />
            {!teacher.userIsActive ? <Pill tone="bad">{t("tprof.inactiveUser")}</Pill> : null}
          </span>
        </div>
        <span className="flex items-center gap-2 sm m6">
          {t("tprof.published")}
          <Switch on={form.isPublished} onChange={(v) => set("isPublished", v)} label={t("tprof.publishSwitch")} />
        </span>
      </div>

      {form.isPublished && missing.length ? (
        <div className="note warn">
          <Icon name="info" />
          <span className="sm">{t("tprof.fillMore", { items: missing.join(t("fmt.listSep")) })}</span>
        </div>
      ) : null}

      <div className="fgrid">
        <Field label={t("tprof.headline")} optional hint={t("tprof.headlineHint")}>
          <input className="inp" value={form.headline} onChange={(e) => set("headline", e.target.value)} maxLength={200} />
        </Field>
        <Field label={t("tprof.years")} optional error={errors.years ? t(errors.years) : null}>
          <input
            className={cx("inp ltr tabular-nums", errors.years && "err")}
            value={form.yearsOfExperience}
            onChange={(e) => set("yearsOfExperience", e.target.value)}
            inputMode="numeric"
            placeholder="9"
            maxLength={2}
          />
        </Field>
        <Field label={t("tprof.photoUrl")} optional error={errors.photo ? t(errors.photo) : null} hint={t("tprof.photoHint")}>
          <input className={cx("inp ltr", errors.photo && "err")} value={form.photoUrl} onChange={(e) => set("photoUrl", e.target.value)} maxLength={500} placeholder="https://" inputMode="url" />
        </Field>
        <Field label={t("tprof.sortOrder")} error={errors.sort ? t(errors.sort) : null} hint={t("tprof.sortHint")}>
          <input className={cx("inp ltr tabular-nums", errors.sort && "err")} value={form.sortOrder} onChange={(e) => set("sortOrder", e.target.value)} inputMode="numeric" maxLength={6} />
        </Field>
        <div className="flex flex-col gap-1 full">
          <Field label={t("tprof.video")} optional error={errors.video ? t(errors.video) : null} hint={t("tprof.videoHint")}>
            <input
              className={cx("inp ltr", errors.video && "err")}
              value={form.introVideoUrl}
              onChange={(e) => set("introVideoUrl", e.target.value)}
              maxLength={500}
              placeholder="https://www.aparat.com/v/…"
              inputMode="url"
            />
          </Field>
          {video ? (
            <a className="lnk sm" href={video} target="_blank" rel="noopener noreferrer" style={{ alignSelf: "flex-start" }}>
              <Icon name="play" size="s" />
              {t("tprof.videoPreview")}
            </a>
          ) : null}
        </div>
      </div>

      <Field label={t("tprof.bio")} optional hint={t("tprof.chars", { count: form.bio.length, max: 4000 })}>
        <textarea className="inp" rows={5} value={form.bio} onChange={(e) => set("bio", e.target.value)} maxLength={4000} placeholder={t("tprof.bioPlaceholder")} />
      </Field>
      <Field label={t("tprof.style")} optional hint={t("tprof.chars", { count: form.teachingStyle.length, max: 2000 })}>
        <textarea className="inp" rows={3} value={form.teachingStyle} onChange={(e) => set("teachingStyle", e.target.value)} maxLength={2000} />
      </Field>

      <div className="flex flex-col gap-2">
        <span className="lbl">{t("tprof.langs")}</span>
        <datalist id="teacher-lang-suggest">
          {suggestions.map((s) => (
            <option key={s} value={s} />
          ))}
        </datalist>
        <DataTable
          rows={rows}
          rowKey={(r) => r.index}
          scroll={820}
          caption={t("tprof.langsCaption")}
          columns={[
            {
              header: t("tprof.lang"),
              cell: ({ lang, index }) => (
                <input
                  className={cx("inp", errors.lang && !lang.language.trim() && lang.levels.length > 0 && "err")}
                  style={{ height: 38, minWidth: 130 }}
                  value={lang.language}
                  onChange={(e) => setLang(index, { ...lang, language: e.target.value })}
                  maxLength={60}
                  list="teacher-lang-suggest"
                  placeholder={t("tprof.langPlaceholder")}
                  aria-label={t("tprof.langName", { n: index + 1 })}
                />
              ),
            },
            ...CEFR_LEVELS.map((level) => ({
              header: <span className="lat">{level}</span>,
              cell: ({ lang, index }: { lang: TeacherLanguage; index: number }) => (
                <input
                  type="checkbox"
                  checked={lang.levels.includes(level)}
                  onChange={() => toggleLevel(index, level)}
                  aria-label={`${lang.language.trim() || t("tprof.langN", { n: index + 1 })} ${level}`}
                  style={{ width: 18, height: 18, accentColor: "var(--teal)", margin: 0 }}
                />
              ),
            })),
            {
              header: "",
              end: true,
              cell: ({ lang, index }) => (
                <button type="button" className="btn ghost xs ic" aria-label={t("tprof.remove", { name: lang.language.trim() || t("tprof.langN", { n: index + 1 }) })} onClick={() => removeLang(index)}>
                  <Icon name="x" size="s" />
                </button>
              ),
            },
          ]}
        />
        {errors.lang ? (
          <span className="errmsg">
            <Icon name="alert" size="s" />
            {t(errors.lang)}
          </span>
        ) : null}
        <div className="flex items-center flex-wrap gap-2">
          <button
            type="button"
            className="btn ghost sm"
            disabled={form.languages.length >= MAX_LANGS}
            onClick={() => set("languages", [...form.languages, EMPTY_LANG])}
          >
            <Icon name="plus" size="s" />
            {t("tprof.addLang")}
          </button>
          <span className="xs mut">{t("tprof.maxLangs", { count: num(MAX_LANGS) })}</span>
        </div>
      </div>

      <div className="flex flex-col gap-2">
        <span className="lbl">{t("tprof.modes")}</span>
        <Chips<TeachingMode>
          items={TEACHING_MODES.map((m) => ({ value: m, label: MODE_KEY[m] ? t(MODE_KEY[m]) : m, icon: form.teachingModes.includes(m) ? "check" : undefined }))}
          value={form.teachingModes}
          onChange={toggleMode}
          label={t("tprof.modes")}
        />
      </div>
    </form>
  );
}
