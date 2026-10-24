"use client";

import Link from "next/link";
import { useEffect, useMemo, useState, useSyncExternalStore, type FormEvent } from "react";

import DashShell from "@components/shell/DashShell";
import { MODE_FA, TeacherCard } from "@components/site/blocks";
import DataTable from "@components/ui/DataTable";
import { Av, Chips, Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Ph, Pill, SearchBox, Switch, cx } from "@components/ui/kit";
import { Drawer, useToast } from "@components/ui/overlay";
import { fa, toLatinDigits } from "@lib/fa";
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
type Errors = Partial<Record<"years" | "photo" | "video" | "sort" | "lang", string>>;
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
  if (years && (!/^\d+$/.test(years) || Number(years) > 70)) e.years = "عددی بین ۰ تا ۷۰ بنویسید.";
  if (f.photoUrl.trim() && !validUrl(f.photoUrl)) e.photo = "باید با https:// یا / شروع شود.";
  if (f.introVideoUrl.trim() && !validUrl(f.introVideoUrl)) e.video = "باید با https:// یا / شروع شود.";
  const sort = toLatinDigits(f.sortOrder.trim());
  if (sort && !/^-?\d+$/.test(sort)) e.sort = "یک عدد صحیح بنویسید.";
  if (f.languages.some((l) => !l.language.trim() && l.levels.length > 0)) e.lang = "برای ردیف‌هایی که سطح دارند نام زبان را بنویسید.";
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

function StatePill({ t }: { t: Teacher }) {
  const s = stateOf(t);
  if (s === "published")
    return (
      <Pill tone="ok" dot>
        منتشرشده
      </Pill>
    );
  return s === "draft" ? <Pill>پیش‌نویس</Pill> : <Pill tone="out">بدون پروفایل</Pill>;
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
  const count = (s: ListFilter) => (s === "all" ? teachers.length : teachers.filter((t) => stateOf(t) === s).length);
  const term = toLatinDigits(q.trim()).toLowerCase();
  const list = teachers
    .filter((t) => filter === "all" || stateOf(t) === filter)
    .filter((t) => !term || t.fullName.toLowerCase().includes(term) || t.email.toLowerCase().includes(term) || (t.headline ?? "").toLowerCase().includes(term));

  // Desktop shows the first teacher until one is picked; narrow screens open the editor in a drawer.
  const activeId = selId ?? (narrow ? null : teachers[0]?.userId ?? null);
  const active = teachers.find((t) => t.userId === activeId) ?? null;
  const baseline = useMemo(() => (active ? toForm(active) : null), [active]);
  const form = active ? (edit?.userId === active.userId ? edit.form : baseline) : null;
  const dirty = Boolean(form && baseline && JSON.stringify(form) !== JSON.stringify(baseline));
  const errors = form ? errorsOf(form) : {};
  const shownErrors: Errors = tried ? errors : {};
  const suggestions = useMemo(() => [...new Set([...LANG_SUGGEST, ...teachers.flatMap((t) => t.languages.map((l) => l.language))])], [teachers]);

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
    return !dirty || window.confirm("تغییرات ذخیره‌نشدهٔ این استاد از بین می‌رود. ادامه می‌دهید؟");
  }
  function pick(t: Teacher) {
    if (t.userId === activeId) {
      if (narrow) setDrawer(true);
      return;
    }
    if (!confirmDiscard()) return;
    setEdit(null);
    setTried(false);
    setSelId(t.userId);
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
      toast("خطاهای فرم را برطرف کنید.", true);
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
      form.isPublished ? "پروفایل ذخیره شد و در سایت دیده می‌شود" : "پروفایل ذخیره شد"
    );
    if (!r.ok) return;
    setTried(false);
    setEdit(r.data ? { userId: active.userId, form: toForm(r.data) } : null);
    void refetch();
    if (narrow) setDrawer(false);
  }

  const actions = active ? (
    <>
      <button type="submit" form={FORM_ID} className={cx("btn pri", narrow && "grow")} disabled={busy}>
        {busy ? "در حال ذخیره…" : "ذخیره"}
      </button>
      {dirty ? (
        <button type="button" className={cx("btn ghost", narrow && "grow")} onClick={() => setEdit(null)}>
          <Icon name="undo" size="s" />
          بازگردانی
        </button>
      ) : null}
      {!narrow && active.profileId && active.isPublished ? (
        <Link className="btn ghost" href={`/teachers/${active.profileId}`} target="_blank" rel="noopener noreferrer">
          <Icon name="ext" size="s" />
          مشاهده در سایت
        </Link>
      ) : null}
      {!narrow && dirty ? <span className="xs ms-auto" style={{ color: "var(--warn)" }}>تغییرات ذخیره نشده</span> : null}
    </>
  ) : null;

  const preview =
    active && form ? (
      <div className="col gap-s">
        <div className="row between wrap-r gap-s">
          <span className="lbl">پیش‌نمایش کارت</span>
          {!form.isPublished ? <span className="xs faint">فعلاً در سایت دیده نمی‌شود</span> : null}
        </div>
        <div inert style={{ maxWidth: 320 }}>
          <TeacherCard t={previewOf(active, form)} />
        </div>
      </div>
    ) : null;

  const listCard = (
    <aside className="card s col gap-s" aria-label="فهرست اساتید">
      <SearchBox value={q} onChange={setQ} placeholder="جستجوی استاد" />
      <Chips<ListFilter>
        items={[
          { value: "all", label: "همه", count: count("all") },
          { value: "published", label: "منتشرشده", count: count("published") },
          { value: "draft", label: "پیش‌نویس", count: count("draft") },
          { value: "none", label: "بدون پروفایل", count: count("none") },
        ]}
        value={filter}
        onChange={setFilter}
        scroll
        label="وضعیت پروفایل"
      />
      <div className="col gap-xs" style={narrow ? undefined : { maxHeight: "min(60vh, 560px)", overflowY: "auto" }}>
        {list.length === 0 ? (
          <p className="xs faint" style={{ padding: 8 }}>
            استادی با این فیلتر نیست.
          </p>
        ) : (
          list.map((t) => {
            const on = !narrow && t.userId === activeId;
            return (
              <button
                key={t.userId}
                type="button"
                className="row gap-s"
                aria-current={on ? "true" : undefined}
                onClick={() => pick(t)}
                style={{ padding: 8, borderRadius: 10, textAlign: "start", width: "100%", background: on ? "var(--teal-1)" : undefined }}
              >
                <Av name={t.fullName} size="s" src={t.photoUrl} />
                <span className="col grow" style={{ gap: 0 }}>
                  <span className="sm m6" style={{ overflow: "hidden", textOverflow: "ellipsis", whiteSpace: "nowrap" }}>
                    {t.fullName}
                  </span>
                  <span className="xs faint ltr" style={{ textAlign: "start", overflow: "hidden", textOverflow: "ellipsis", whiteSpace: "nowrap" }}>
                    {t.email}
                  </span>
                </span>
                <StatePill t={t} />
                {narrow ? <Icon name="chevL" size="s" /> : null}
              </button>
            );
          })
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
    <DashShell title="صفحهٔ اساتید">
      <PageHead
        title="صفحهٔ اساتید"
        sub="فقط پروفایل‌های منتشرشده در سایت دیده می‌شوند. دوره‌های هر استاد خودکار از کلاس‌هایش خوانده می‌شود."
        actions={
          <Link className="btn sec" href="/teachers" target="_blank" rel="noopener noreferrer">
            <Icon name="ext" size="s" />
            صفحهٔ اساتید سایت
          </Link>
        }
      />
      {!staff ? (
        <Empty icon="lock" title="این بخش برای پذیرش و مدیر است" text="این صفحه فقط برای مدیر و کارمندان مؤسسه است." />
      ) : isLoading ? (
        <LoadingCards n={2} h={200} />
      ) : error ? (
        <ErrorNote text="دریافت فهرست اساتید ممکن نشد. دوباره تلاش کنید." onRetry={() => void refetch()} />
      ) : teachers.length === 0 ? (
        <Empty
          icon="users"
          title="هنوز استادی ثبت نشده است"
          text="ابتدا از بخش کاربران، حسابی با نقش «استاد» بسازید."
          action={
            <Link className="btn sec sm" href="/dashboard/users">
              رفتن به کاربران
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
            sub="صفحهٔ عمومی استاد"
            footer={actions}
          >
            {editor}
            {preview}
            {active?.profileId && active.isPublished ? (
              <Link className="lnk sm" href={`/teachers/${active.profileId}`} target="_blank" rel="noopener noreferrer">
                <Icon name="ext" size="s" />
                مشاهدهٔ صفحه در سایت
              </Link>
            ) : null}
          </Drawer>
        </>
      ) : (
        <div className="split rev" style={{ ["--aside" as string]: "280px", ["--aside-t" as string]: "240px" }}>
          <div className="col gap-m">
            {listCard}
            {preview ? <div className="card s">{preview}</div> : null}
          </div>
          <section className="card col gap-l" aria-label="ویرایش پروفایل">
            {editor}
            <div className="row wrap-r gap-s">{actions}</div>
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
  const missing = [!photo && "عکس", !form.headline.trim() && "عنوان کوتاه", !form.bio.trim() && "دربارهٔ استاد"].filter(Boolean) as string[];

  return (
    <form id={FORM_ID} className="col gap-l" onSubmit={onSubmit} noValidate>
      <div className="row gap-l wrap-r">
        <Ph src={photo} alt={`عکس ${teacher.fullName}`} icon="user" style={{ width: 96, height: 96, borderRadius: "50%", flex: "none" }} />
        <div className="col gap-xs grow" style={{ minWidth: 160 }}>
          {showName ? <b className="h2">{teacher.fullName}</b> : null}
          <span className="xs mut ltr" style={{ textAlign: "start", overflowWrap: "anywhere" }}>
            {teacher.email}
          </span>
          <span className="row wrap-r gap-xs">
            <StatePill t={teacher} />
            {!teacher.userIsActive ? <Pill tone="bad">حساب کاربری غیرفعال</Pill> : null}
          </span>
        </div>
        <span className="row gap-s sm m6">
          منتشرشده
          <Switch on={form.isPublished} onChange={(v) => set("isPublished", v)} label="انتشار در صفحهٔ اساتید سایت" />
        </span>
      </div>

      {form.isPublished && missing.length ? (
        <div className="note warn">
          <Icon name="info" />
          <span className="sm">برای کارت کامل‌تر در سایت، {missing.join("، ")} را هم پر کنید.</span>
        </div>
      ) : null}

      <div className="fgrid">
        <Field label="عنوان کوتاه" optional hint="زیر نام روی کارت؛ مثلاً «مدرس آیلتس و مکالمه»">
          <input className="inp" value={form.headline} onChange={(e) => set("headline", e.target.value)} maxLength={200} />
        </Field>
        <Field label="سال سابقه" optional error={errors.years}>
          <input
            className={cx("inp ltr num", errors.years && "err")}
            value={form.yearsOfExperience}
            onChange={(e) => set("yearsOfExperience", e.target.value)}
            inputMode="numeric"
            placeholder="9"
            maxLength={2}
          />
        </Field>
        <Field label="آدرس عکس" optional error={errors.photo} hint="https://… یا /uploads/…؛ عکس مربعی بهتر دیده می‌شود">
          <input className={cx("inp ltr", errors.photo && "err")} value={form.photoUrl} onChange={(e) => set("photoUrl", e.target.value)} maxLength={500} placeholder="https://" inputMode="url" />
        </Field>
        <Field label="ترتیب نمایش" error={errors.sort} hint="عدد کوچک‌تر بالاتر نمایش داده می‌شود">
          <input className={cx("inp ltr num", errors.sort && "err")} value={form.sortOrder} onChange={(e) => set("sortOrder", e.target.value)} inputMode="numeric" maxLength={6} />
        </Field>
        <div className="col gap-xs full">
          <Field label="ویدیوی معرفی" optional error={errors.video} hint="لینک یوتیوب یا آپارات، یا فایل ویدیو (https://… یا /uploads/…)؛ حدود یک دقیقه">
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
              پیش‌نمایش ویدیو
            </a>
          ) : null}
        </div>
      </div>

      <Field label="دربارهٔ استاد" optional hint={`${fa(form.bio.length)} از ${fa(4000)} نویسه`}>
        <textarea className="inp" rows={5} value={form.bio} onChange={(e) => set("bio", e.target.value)} maxLength={4000} placeholder="تحصیلات، مدرک‌ها، تجربهٔ تدریس…" />
      </Field>
      <Field label="روش تدریس" optional hint={`${fa(form.teachingStyle.length)} از ${fa(2000)} نویسه`}>
        <textarea className="inp" rows={3} value={form.teachingStyle} onChange={(e) => set("teachingStyle", e.target.value)} maxLength={2000} />
      </Field>

      <div className="col gap-s">
        <span className="lbl">زبان‌ها و سطح‌ها</span>
        <datalist id="teacher-lang-suggest">
          {suggestions.map((s) => (
            <option key={s} value={s} />
          ))}
        </datalist>
        <DataTable
          rows={rows}
          rowKey={(r) => r.index}
          scroll={820}
          caption="زبان‌ها و سطح‌های تدریس"
          columns={[
            {
              header: "زبان",
              cell: ({ lang, index }) => (
                <input
                  className={cx("inp", errors.lang && !lang.language.trim() && lang.levels.length > 0 && "err")}
                  style={{ height: 38, minWidth: 130 }}
                  value={lang.language}
                  onChange={(e) => setLang(index, { ...lang, language: e.target.value })}
                  maxLength={60}
                  list="teacher-lang-suggest"
                  placeholder="مثلاً انگلیسی"
                  aria-label={`نام زبان ${fa(index + 1)}`}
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
                  aria-label={`${lang.language.trim() || `زبان ${fa(index + 1)}`} ${level}`}
                  style={{ width: 18, height: 18, accentColor: "var(--teal)", margin: 0 }}
                />
              ),
            })),
            {
              header: "",
              end: true,
              cell: ({ lang, index }) => (
                <button type="button" className="btn ghost xs ic" aria-label={`حذف ${lang.language.trim() || `زبان ${fa(index + 1)}`}`} onClick={() => removeLang(index)}>
                  <Icon name="x" size="s" />
                </button>
              ),
            },
          ]}
        />
        {errors.lang ? (
          <span className="errmsg">
            <Icon name="alert" size="s" />
            {errors.lang}
          </span>
        ) : null}
        <div className="row wrap-r gap-s">
          <button
            type="button"
            className="btn ghost sm"
            disabled={form.languages.length >= MAX_LANGS}
            onClick={() => set("languages", [...form.languages, EMPTY_LANG])}
          >
            <Icon name="plus" size="s" />
            افزودن زبان
          </button>
          <span className="xs mut">حداکثر {fa(MAX_LANGS)} زبان؛ ردیف‌های بدون نام ذخیره نمی‌شوند.</span>
        </div>
      </div>

      <div className="col gap-s">
        <span className="lbl">نحوهٔ تدریس</span>
        <Chips<TeachingMode>
          items={TEACHING_MODES.map((m) => ({ value: m, label: MODE_FA[m] ?? m, icon: form.teachingModes.includes(m) ? "check" : undefined }))}
          value={form.teachingModes}
          onChange={toggleMode}
          label="نحوهٔ تدریس"
        />
      </div>
    </form>
  );
}
