"use client";

import ResponsiveList from "@components/ui/ResponsiveList";
import { useEffect, useMemo, useRef, useState, type FormEvent, type KeyboardEvent } from "react";

import DashShell from "@components/shell/DashShell";
import { Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Pill, Seg, Switch, cx } from "@components/ui/kit";
import { useToast } from "@components/ui/overlay";
import { siteBaseUrl } from "@lib/api";
import { renderLesson } from "@lib/grammarMd";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import {
  ARTICLE_LIMITS as L,
  articleHref,
  splitKeywords,
  type Article,
  type ArticleAuthorOption,
  type ArticleInput,
  type ArticleSummary,
  type ArticleTag,
} from "@models/articles";
import { useAppSelector } from "@store/index";

type Form = ArticleInput & { id?: number };
type Lang = "fa" | "en";

const blank = (): Form => ({
  titleFa: "",
  introFa: "",
  contentFa: "## \n\n",
  conclusionFa: "",
  excerptFa: "",
  metaDescriptionFa: "",
  metaKeywordsFa: "",
  titleEn: "",
  introEn: "",
  contentEn: "",
  conclusionEn: "",
  excerptEn: "",
  metaDescriptionEn: "",
  metaKeywordsEn: "",
  slug: "",
  thumbnailFile: "",
  authorId: null,
  tags: [],
  isPublished: false,
});

const fromArticle = (a: Article): Form => ({
  id: a.id,
  titleFa: a.titleFa,
  introFa: a.introFa,
  contentFa: a.contentFa,
  conclusionFa: a.conclusionFa ?? "",
  excerptFa: a.excerptFa ?? "",
  metaDescriptionFa: a.metaDescriptionFa ?? "",
  metaKeywordsFa: a.metaKeywordsFa ?? "",
  titleEn: a.titleEn ?? "",
  introEn: a.introEn ?? "",
  contentEn: a.contentEn ?? "",
  conclusionEn: a.conclusionEn ?? "",
  excerptEn: a.excerptEn ?? "",
  metaDescriptionEn: a.metaDescriptionEn ?? "",
  metaKeywordsEn: a.metaKeywordsEn ?? "",
  slug: a.slug,
  thumbnailFile: a.thumbnailFile ?? "",
  authorId: a.authorId ?? null,
  tags: a.blogTags.map((x) => x.name),
  isPublished: a.isPublished,
});

/** Mirrors Article.NormalizeSlug (backend): Latin or Persian letters, digits and single dashes. */
const slugify = (s: string) =>
  s
    .toLowerCase()
    .replace(/‌/g, "-")
    .replace(/ي/g, "ی")
    .replace(/ك/g, "ک")
    .replace(/[^a-z0-9؀-ۿ\s-]/g, "")
    .replace(/[ً-ٰٟ]/g, "")
    .trim()
    .replace(/\s+/g, "-")
    .replace(/-+/g, "-")
    .slice(0, L.slug);

const IMAGE_TYPES = ["image/jpeg", "image/png", "image/webp", "image/gif"];
const IMAGE_MAX = 2 * 1024 * 1024;

/** Character counter shown next to length-limited SEO fields (turns red past the limit). */
function Counter({ value, max }: { value: string; max: number }) {
  const { t } = useI18n();
  return (
    <span className={cx("xs", value.length > max ? "danger" : "mut")} style={value.length > max ? { color: "var(--err, #c0392b)" } : undefined}>
      {t("articlesAdmin.counter", { count: value.length, max })}
    </span>
  );
}

/** Write, preview and publish blog articles (staff and director). Fields match luca-dev's blog form. */
export default function ArticlesAdminPage() {
  const { t } = useI18n();
  const role = useAppSelector((s) => s.auth.role);
  const staff = hasStaffAccess(role);
  const toast = useToast();
  const list = useApi<ArticleSummary[]>(staff ? "Articles/admin/all" : null, { id: "articles-admin" });
  const authors = useApi<ArticleAuthorOption[]>(staff ? "Articles/admin/authors" : null, { id: "articles-authors" });
  const knownTags = useApi<ArticleTag[]>(staff ? "Articles/admin/tags" : null, { id: "articles-tags" });
  const { run, busy } = useAction();
  const [selectedId, setSelectedId] = useState<number | "new" | null>(null);
  const full = useApi<Article>(typeof selectedId === "number" ? `Articles/admin/${selectedId}` : null, { id: `article-edit-${selectedId}` });
  const [form, setForm] = useState<Form | null>(null);
  const [slugTouched, setSlugTouched] = useState(false);
  const [lang, setLang] = useState<Lang>("fa");
  const [mode, setMode] = useState<"w" | "p">("w");
  const [tagDraft, setTagDraft] = useState("");
  const [uploading, setUploading] = useState(false);
  const fileRef = useRef<HTMLInputElement>(null);

  const articles = list.data ?? [];

  useEffect(() => {
    if (selectedId === "new") {
      setSlugTouched(false);
      setForm(blank());
      setMode("w");
      setLang("fa");
    }
  }, [selectedId]);
  useEffect(() => {
    const a = full.data;
    if (!a || selectedId !== a.id) return;
    setSlugTouched(true);
    setForm(fromArticle(a));
  }, [full.data, selectedId]);

  const bodyKey = lang === "fa" ? "contentFa" : "contentEn";
  const preview = useMemo(() => (form && mode === "p" ? renderLesson(form[bodyKey]).html : ""), [form, mode, bodyKey]);

  function set<K extends keyof Form>(key: K, value: Form[K]) {
    setForm((f) => (f ? { ...f, [key]: value } : f));
  }

  function addTags(raw: string) {
    if (!form) return;
    const next = [...form.tags];
    for (const name of splitKeywords(raw)) {
      if (next.length >= L.tags) break;
      if (!next.some((x) => x.toLowerCase() === name.toLowerCase())) next.push(name);
    }
    set("tags", next);
    setTagDraft("");
  }

  function onTagKey(e: KeyboardEvent<HTMLInputElement>) {
    if (e.key === "Enter" || e.key === "," || e.key === "،") {
      e.preventDefault();
      addTags(tagDraft);
    } else if (e.key === "Backspace" && !tagDraft && form?.tags.length) {
      set("tags", form.tags.slice(0, -1));
    }
  }

  async function uploadThumbnail(file: File | null) {
    if (!file) return;
    if (!IMAGE_TYPES.includes(file.type) || file.size > IMAGE_MAX) {
      toast(t("articlesAdmin.thumbnailHint"), true);
      return;
    }
    const fd = new FormData();
    fd.append("file", file);
    setUploading(true);
    const r = await run<{ thumbnailFile: string }>("Articles/admin/thumbnail", "POST", fd, t("articlesAdmin.thumbnailUploaded"));
    setUploading(false);
    if (r.ok && r.data?.thumbnailFile) set("thumbnailFile", r.data.thumbnailFile);
  }

  async function save(e: FormEvent) {
    e.preventDefault();
    if (!form) return;
    if (!form.titleFa.trim() || !form.introFa.trim() || !form.contentFa.trim() || !form.authorId) {
      setLang("fa");
      toast(t("articlesAdmin.errRequired"), true);
      return;
    }
    const pending = splitKeywords(tagDraft);
    const tags = [...form.tags, ...pending.filter((p) => !form.tags.includes(p))].slice(0, L.tags);
    const body: ArticleInput = {
      titleFa: form.titleFa.trim(),
      introFa: form.introFa.trim(),
      contentFa: form.contentFa,
      conclusionFa: form.conclusionFa.trim(),
      excerptFa: form.excerptFa.trim(),
      metaDescriptionFa: form.metaDescriptionFa.trim(),
      metaKeywordsFa: form.metaKeywordsFa.trim(),
      titleEn: form.titleEn.trim(),
      introEn: form.introEn.trim(),
      contentEn: form.contentEn,
      conclusionEn: form.conclusionEn.trim(),
      excerptEn: form.excerptEn.trim(),
      metaDescriptionEn: form.metaDescriptionEn.trim(),
      metaKeywordsEn: form.metaKeywordsEn.trim(),
      slug: form.slug.trim(),
      thumbnailFile: form.thumbnailFile.trim(),
      authorId: form.authorId,
      tags,
      isPublished: form.isPublished,
    };
    const r = form.id
      ? await run<Article>(`Articles/${form.id}`, "PUT", body, t("articlesAdmin.saved"))
      : await run<Article>("Articles", "POST", body, t("articlesAdmin.saved"));
    if (r.ok) {
      setTagDraft("");
      void list.refetch();
      void knownTags.refetch();
      if (!form.id && r.data?.id) setSelectedId(r.data.id);
      else void full.refetch();
    }
  }

  async function remove() {
    if (!form?.id || !window.confirm(t("articlesAdmin.removeQ", { title: form.titleFa }))) return;
    const r = await run(`Articles/${form.id}`, "DELETE", undefined, t("articlesAdmin.removed"));
    if (r.ok) {
      setSelectedId(null);
      setForm(null);
      void list.refetch();
    }
  }

  const listPanel = (
    <aside className={cx("card s flex flex-col gap-1", form && "dt-only")} style={{ maxHeight: "calc(100dvh - 180px)", overflow: "auto" }}>
      <ResponsiveList>{articles.map((a) => (
        <button
          key={a.id}
          type="button"
          className="flex items-center gap-2"
          onClick={() => setSelectedId(a.id)}
          style={{ padding: 10, borderRadius: 10, textAlign: "start", background: selectedId === a.id ? "var(--teal-1)" : undefined }}
          aria-current={selectedId === a.id ? "true" : undefined}
        >
          <span className="sm m6 min-w-0 flex-1" style={{ textAlign: "start", minWidth: 0 }}>
            {a.titleFa || a.titleEn}
          </span>
          {a.isPublished ? <Pill tone="ok">{t("articlesAdmin.published")}</Pill> : <Pill>{t("articlesAdmin.draft")}</Pill>}
        </button>
      ))}</ResponsiveList>
      {articles.length === 0 ? (
        <p className="sm mut" style={{ padding: 8 }}>
          {t("articlesAdmin.empty")}
        </p>
      ) : null}
    </aside>
  );

  // Per-language field keys of the tab being edited.
  const k = (base: "title" | "intro" | "conclusion" | "excerpt" | "metaDescription" | "metaKeywords") =>
    `${base}${lang === "fa" ? "Fa" : "En"}` as const;
  const dir = lang === "fa" ? "rtl" : "ltr";
  const serpTitle = form ? (lang === "fa" ? form.titleFa : form.titleEn || form.titleFa) : "";
  const serpDesc = form
    ? (form[k("metaDescription")] || form[k("excerpt")] || form[k("intro")]).replace(/[#*_`>[\]]/g, "").slice(0, 160)
    : "";

  return (
    <DashShell title={t("articlesAdmin.title")}>
      <PageHead
        title={t("articlesAdmin.title")}
        sub={t("articlesAdmin.sub")}
        actions={
          staff ? (
            <button type="button" className="btn pri" onClick={() => setSelectedId("new")}>
              <Icon name="plus" size="s" />
              {t("articlesAdmin.add")}
            </button>
          ) : null
        }
      />
      {!staff ? null : list.isLoading ? (
        <LoadingCards n={2} h={200} />
      ) : list.error ? (
        <ErrorNote text={t("articlesAdmin.loadError")} onRetry={() => void list.refetch()} />
      ) : (
        <div className="grid grid-cols-1 items-start gap-5 sm:gap-6 desktop:gap-8 desktop:grid-cols-[var(--aside,360px)_minmax(0,1fr)] max-desktop:[&>[data-sticky-aside]]:static" style={{ ["--aside" as string]: "300px" }}>
          {listPanel}
          {!form ? (
            full.isLoading ? (
              <LoadingCards n={1} h={320} />
            ) : (
              <Empty icon="note" title={t("articlesAdmin.add")} text={t("articlesAdmin.sub")} />
            )
          ) : (
            <form className="card flex flex-col gap-4" onSubmit={(e) => void save(e)} noValidate>
              <div className="flex items-center justify-between flex-wrap gap-2">
                <button type="button" className="btn ghost sm m-only" onClick={() => { setSelectedId(null); setForm(null); }}>
                  <Icon name="arrowR" size="s" />
                  {t("articlesAdmin.cancel")}
                </button>
                <b className="h3">{form.id ? t("articlesAdmin.edit") : t("articlesAdmin.add")}</b>
                <div className="flex items-center gap-2">
                  <Seg<Lang>
                    items={[
                      { value: "fa", label: t("articlesAdmin.langFa") },
                      { value: "en", label: t("articlesAdmin.langEn") },
                    ]}
                    value={lang}
                    onChange={(v) => { setLang(v); setMode("w"); }}
                    label={t("articlesAdmin.langLabel")}
                  />
                  {form.id && full.data?.isPublished ? (
                    <a className="btn ghost sm" href={articleHref(full.data.slug)} target="_blank" rel="noopener noreferrer">
                      <Icon name="ext" size="s" />
                      {t("articlesAdmin.view")}
                    </a>
                  ) : null}
                </div>
              </div>

              {/* ===== Content (per language) ===== */}
              <b className="sm">{t("articlesAdmin.secContent")}</b>
              <Field label={t(lang === "fa" ? "articlesAdmin.titleFa" : "articlesAdmin.titleEn")} hint={t("articlesAdmin.titleHint")} optional={lang === "en"}>
                <input
                  className="inp"
                  dir={dir}
                  value={form[k("title")]}
                  maxLength={L.title}
                  required={lang === "fa"}
                  onChange={(e) => {
                    const v = e.target.value;
                    setForm({ ...form, [k("title")]: v, ...(lang === "fa" && !slugTouched ? { slug: slugify(v) } : {}) });
                  }}
                />
              </Field>
              <Field label={t(lang === "fa" ? "articlesAdmin.introFa" : "articlesAdmin.introEn")} hint={t("articlesAdmin.introHint")} optional={lang === "en"}>
                <textarea className="inp" dir={dir} rows={3} value={form[k("intro")]} maxLength={L.intro} onChange={(e) => set(k("intro"), e.target.value)} />
              </Field>
              <div className="flex items-center justify-between flex-wrap gap-2">
                <b className="sm">{t(lang === "fa" ? "articlesAdmin.contentFa" : "articlesAdmin.contentEn")}</b>
                <Seg<"w" | "p">
                  items={[
                    { value: "w", label: t("articlesAdmin.write") },
                    { value: "p", label: t("articlesAdmin.preview") },
                  ]}
                  value={mode}
                  onChange={setMode}
                  label={t(lang === "fa" ? "articlesAdmin.contentFa" : "articlesAdmin.contentEn")}
                />
              </div>
              {mode === "w" ? (
                <>
                  <textarea
                    className="inp"
                    rows={18}
                    dir={dir}
                    value={form[bodyKey]}
                    onChange={(e) => set(bodyKey, e.target.value)}
                    style={{ lineHeight: 1.9 }}
                    aria-label={t(lang === "fa" ? "articlesAdmin.contentFa" : "articlesAdmin.contentEn")}
                  />
                  <span className="xs mut">{t("articlesAdmin.bodyHint")}</span>
                </>
              ) : (
                <div className="well prose" dir={dir} style={{ maxWidth: "none" }} dangerouslySetInnerHTML={{ __html: preview }} />
              )}
              <Field label={t(lang === "fa" ? "articlesAdmin.conclusionFa" : "articlesAdmin.conclusionEn")} optional>
                <textarea className="inp" dir={dir} rows={3} value={form[k("conclusion")]} maxLength={L.conclusion} onChange={(e) => set(k("conclusion"), e.target.value)} />
              </Field>

              {/* ===== SEO (per language) ===== */}
              <b className="sm">{t("articlesAdmin.secSeo")}</b>
              <div className="fgrid" style={{ ["--c" as string]: 2 }}>
                <Field label={t(lang === "fa" ? "articlesAdmin.excerptFa" : "articlesAdmin.excerptEn")} hint={t("articlesAdmin.excerptHint")} optional>
                  <textarea className="inp" dir={dir} rows={2} value={form[k("excerpt")]} maxLength={L.excerpt} onChange={(e) => set(k("excerpt"), e.target.value)} />
                  <Counter value={form[k("excerpt")]} max={L.excerpt} />
                </Field>
                <Field label={t(lang === "fa" ? "articlesAdmin.metaDescriptionFa" : "articlesAdmin.metaDescriptionEn")} hint={t("articlesAdmin.metaHint")} optional>
                  <textarea className="inp" dir={dir} rows={2} value={form[k("metaDescription")]} maxLength={L.metaDescription} onChange={(e) => set(k("metaDescription"), e.target.value)} />
                  <Counter value={form[k("metaDescription")]} max={L.metaDescription} />
                </Field>
                <Field label={t(lang === "fa" ? "articlesAdmin.metaKeywordsFa" : "articlesAdmin.metaKeywordsEn")} hint={t("articlesAdmin.keywordsHint")} optional>
                  <input className="inp" dir={dir} value={form[k("metaKeywords")]} maxLength={L.metaKeywords} onChange={(e) => set(k("metaKeywords"), e.target.value)} />
                </Field>
                <Field label={t("articlesAdmin.slug")} hint={t("articlesAdmin.slugHint")}>
                  <input
                    className="inp"
                    dir="auto"
                    value={form.slug}
                    maxLength={L.slug}
                    onChange={(e) => {
                      setSlugTouched(true);
                      set("slug", slugify(e.target.value));
                    }}
                  />
                </Field>
              </div>
              <div className="well flex flex-col gap-1" dir={dir} aria-label={t("articlesAdmin.seoPreview")}>
                <span className="xs mut">{t("articlesAdmin.seoPreview")}</span>
                <span className="xs mut ltr" style={{ overflowWrap: "anywhere" }}>
                  {siteBaseUrl}/articles/{form.slug || "…"}
                </span>
                <b style={{ color: "#1a0dab" }}>{serpTitle || "…"}</b>
                <span className="sm mut">{serpDesc || "…"}</span>
              </div>

              {/* ===== Author, thumbnail, tags ===== */}
              <b className="sm">{t("articlesAdmin.secOther")}</b>
              <div className="fgrid" style={{ ["--c" as string]: 2 }}>
                <Field label={t("articlesAdmin.author")} hint={t("articlesAdmin.authorHint")}>
                  <select
                    className="inp"
                    value={form.authorId ?? ""}
                    required
                    onChange={(e) => set("authorId", e.target.value ? Number(e.target.value) : null)}
                  >
                    <option value="">{t("articlesAdmin.authorPick")}</option>
                    {(authors.data ?? []).map((u) => (
                      <option key={u.id} value={u.id}>
                        {u.fullName}
                      </option>
                    ))}
                  </select>
                </Field>
                <div className="fld">
                  <span className="lbl">{t("articlesAdmin.thumbnail")}</span>
                  <div className="flex items-center gap-2 flex-wrap">
                    <button type="button" className="btn sec sm" onClick={() => fileRef.current?.click()} disabled={uploading || busy}>
                      <Icon name="upload" size="s" />
                      {uploading ? t("articlesAdmin.thumbnailUploading") : t("articlesAdmin.thumbnailPick")}
                    </button>
                    {form.thumbnailFile ? (
                      <button type="button" className="btn ghost sm" onClick={() => set("thumbnailFile", "")}>
                        <Icon name="x" size="s" />
                        {t("articlesAdmin.thumbnailRemove")}
                      </button>
                    ) : null}
                  </div>
                  <input
                    ref={fileRef}
                    type="file"
                    hidden
                    accept={IMAGE_TYPES.join(",")}
                    onChange={(e) => {
                      void uploadThumbnail(e.target.files?.[0] ?? null);
                      e.target.value = "";
                    }}
                  />
                  <input
                    className="inp ltr"
                    value={form.thumbnailFile}
                    maxLength={L.thumbnail}
                    placeholder="/uploads/site/articles/…"
                    aria-label={t("articlesAdmin.thumbnail")}
                    onChange={(e) => set("thumbnailFile", e.target.value)}
                  />
                  {form.thumbnailFile && (form.thumbnailFile.startsWith("/") || form.thumbnailFile.startsWith("https://")) ? (
                    // eslint-disable-next-line @next/next/no-img-element
                    <img src={form.thumbnailFile} alt="" style={{ width: "100%", maxHeight: 160, objectFit: "cover", borderRadius: "var(--r)" }} />
                  ) : null}
                  <span className="hint xs mut">{t("articlesAdmin.thumbnailHint")}</span>
                </div>
              </div>
              <div className="fld">
                <span className="lbl">{t("articlesAdmin.tags")}</span>
                <div className="flex items-center flex-wrap gap-1">
                  {form.tags.map((name) => (
                    <span key={name} className="chip flex items-center gap-1">
                      {name}
                      <button
                        type="button"
                        className="btn ghost xs"
                        aria-label={t("articlesAdmin.tagRemove", { name })}
                        onClick={() => set("tags", form.tags.filter((x) => x !== name))}
                        style={{ padding: 0, minHeight: 0 }}
                      >
                        <Icon name="x" size="s" />
                      </button>
                    </span>
                  ))}
                </div>
                <div className="flex items-center gap-2">
                  <input
                    className="inp min-w-0 flex-1"
                    list="article-tag-options"
                    value={tagDraft}
                    disabled={form.tags.length >= L.tags}
                    aria-label={t("articlesAdmin.tags")}
                    onChange={(e) => setTagDraft(e.target.value)}
                    onKeyDown={onTagKey}
                  />
                  <button type="button" className="btn sec sm" onClick={() => addTags(tagDraft)} disabled={!tagDraft.trim()}>
                    <Icon name="plus" size="s" />
                    {t("articlesAdmin.tagsAdd")}
                  </button>
                </div>
                <datalist id="article-tag-options">
                  {(knownTags.data ?? []).filter((x) => !form.tags.includes(x.name)).map((x) => (
                    <option key={x.id} value={x.name} />
                  ))}
                </datalist>
                <span className="hint xs mut">{t("articlesAdmin.tagsHint")}</span>
              </div>

              <div className="flex items-center justify-between flex-wrap gap-4">
                <div className="flex items-center gap-2">
                  <Switch on={form.isPublished} onChange={(v) => set("isPublished", v)} label={t("articlesAdmin.publish")} />
                  <span className="sm">{t("articlesAdmin.publish")}</span>
                </div>
                <div className="flex items-center gap-2">
                  {form.id ? (
                    <button type="button" className="btn ghost danger" onClick={() => void remove()} disabled={busy}>
                      <Icon name="trash" size="s" />
                      {t("articlesAdmin.remove")}
                    </button>
                  ) : null}
                  <button type="submit" className="btn pri" disabled={busy || uploading}>
                    {t("articlesAdmin.save")}
                  </button>
                </div>
              </div>
            </form>
          )}
        </div>
      )}
    </DashShell>
  );
}
