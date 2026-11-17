"use client";

import { useEffect, useMemo, useState, type FormEvent } from "react";

import DashShell from "@components/shell/DashShell";
import { Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Pill, Seg, Switch, cx } from "@components/ui/kit";
import { useToast } from "@components/ui/overlay";
import { renderLesson } from "@lib/grammarMd";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import { articleHref, type Article, type ArticleInput, type ArticleSummary } from "@models/articles";
import { useAppSelector } from "@store/index";

type Form = ArticleInput & { id?: number };

const blank = (): Form => ({
  title: "",
  slug: "",
  summary: "",
  contentMd: "## \n\n",
  metaDescription: "",
  coverImageUrl: "",
  authorName: "",
  tags: "",
  isPublished: false,
});

/** Mirrors Article.NormalizeSlug (backend): Latin or Persian letters, digits and single dashes. */
const slugify = (s: string) =>
  s
    .toLowerCase()
    .replace(/‌/g, "-")
    .replace(/[^a-z0-9؀-ۿ\s-]/g, "")
    .replace(/[ً-ٰٟ]/g, "")
    .trim()
    .replace(/\s+/g, "-")
    .replace(/-+/g, "-")
    .slice(0, 120);

/** Write, preview and publish blog articles (staff and director). */
export default function ArticlesAdminPage() {
  const { t } = useI18n();
  const role = useAppSelector((s) => s.auth.role);
  const staff = hasStaffAccess(role);
  const toast = useToast();
  const list = useApi<ArticleSummary[]>(staff ? "Articles/admin/all" : null, { id: "articles-admin" });
  const { run, busy } = useAction();
  const [selectedId, setSelectedId] = useState<number | "new" | null>(null);
  const full = useApi<Article>(typeof selectedId === "number" ? `Articles/admin/${selectedId}` : null, { id: `article-edit-${selectedId}` });
  const [form, setForm] = useState<Form | null>(null);
  const [slugTouched, setSlugTouched] = useState(false);
  const [mode, setMode] = useState<"w" | "p">("w");

  const articles = list.data ?? [];

  useEffect(() => {
    if (selectedId === "new") {
      setSlugTouched(false);
      setForm(blank());
      setMode("w");
    }
  }, [selectedId]);
  useEffect(() => {
    const a = full.data;
    if (!a || selectedId !== a.id) return;
    setSlugTouched(true);
    setForm({
      id: a.id,
      title: a.title,
      slug: a.slug,
      summary: a.summary,
      contentMd: a.contentMd,
      metaDescription: a.metaDescription ?? "",
      coverImageUrl: a.coverImageUrl ?? "",
      authorName: a.authorName ?? "",
      tags: a.tags ?? "",
      isPublished: a.isPublished,
    });
  }, [full.data, selectedId]);

  const preview = useMemo(() => (form && mode === "p" ? renderLesson(form.contentMd).html : ""), [form, mode]);

  async function save(e: FormEvent) {
    e.preventDefault();
    if (!form) return;
    const body: ArticleInput = {
      title: form.title.trim(),
      slug: form.slug.trim(),
      summary: form.summary.trim(),
      contentMd: form.contentMd,
      metaDescription: form.metaDescription.trim(),
      coverImageUrl: form.coverImageUrl.trim(),
      authorName: form.authorName.trim(),
      tags: form.tags.trim(),
      isPublished: form.isPublished,
    };
    const r = form.id
      ? await run<Article>(`Articles/${form.id}`, "PUT", body, t("articlesAdmin.saved"))
      : await run<Article>("Articles", "POST", body, t("articlesAdmin.saved"));
    if (r.ok) {
      void list.refetch();
      if (!form.id && r.data?.id) setSelectedId(r.data.id);
      else void full.refetch();
    }
  }

  async function remove() {
    if (!form?.id || !window.confirm(t("articlesAdmin.removeQ", { title: form.title }))) return;
    const r = await run(`Articles/${form.id}`, "DELETE", undefined, t("articlesAdmin.removed"));
    if (r.ok) {
      setSelectedId(null);
      setForm(null);
      void list.refetch();
    }
  }

  const listPanel = (
    <aside className={cx("card s col gap-xs", form && "dt-only")} style={{ maxHeight: "calc(100dvh - 180px)", overflow: "auto" }}>
      {articles.map((a) => (
        <button
          key={a.id}
          type="button"
          className="row gap-s"
          onClick={() => setSelectedId(a.id)}
          style={{ padding: 10, borderRadius: 10, textAlign: "start", background: selectedId === a.id ? "var(--teal-1)" : undefined }}
          aria-current={selectedId === a.id ? "true" : undefined}
        >
          <span className="sm m6 grow" style={{ textAlign: "start", minWidth: 0 }}>
            {a.title}
          </span>
          {a.isPublished ? <Pill tone="ok">{t("articlesAdmin.published")}</Pill> : <Pill>{t("articlesAdmin.draft")}</Pill>}
        </button>
      ))}
      {articles.length === 0 ? (
        <p className="sm mut" style={{ padding: 8 }}>
          {t("articlesAdmin.empty")}
        </p>
      ) : null}
    </aside>
  );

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
        <div className="split rev t-stack" style={{ ["--aside" as string]: "300px" }}>
          {listPanel}
          {!form ? (
            full.isLoading ? (
              <LoadingCards n={1} h={320} />
            ) : (
              <Empty icon="note" title={t("articlesAdmin.add")} text={t("articlesAdmin.sub")} />
            )
          ) : (
            <form className="card col gap-m" onSubmit={(e) => void save(e)}>
              <div className="row between wrap-r gap-s">
                <button type="button" className="btn ghost sm m-only" onClick={() => { setSelectedId(null); setForm(null); }}>
                  <Icon name="arrowR" size="s" />
                  {t("articlesAdmin.cancel")}
                </button>
                <b className="h3">{form.id ? t("articlesAdmin.edit") : t("articlesAdmin.add")}</b>
                {form.id && full.data?.isPublished ? (
                  <a className="btn ghost sm" href={articleHref(full.data.slug)} target="_blank" rel="noopener noreferrer">
                    <Icon name="ext" size="s" />
                    {t("articlesAdmin.view")}
                  </a>
                ) : null}
              </div>
              <div className="fgrid" style={{ ["--c" as string]: 2 }}>
                <Field label={t("articlesAdmin.titleLbl")}>
                  <input
                    className="inp"
                    value={form.title}
                    maxLength={200}
                    required
                    onChange={(e) => setForm({ ...form, title: e.target.value, slug: slugTouched ? form.slug : slugify(e.target.value) })}
                  />
                </Field>
                <Field label={t("articlesAdmin.slug")} hint={t("articlesAdmin.slugHint")}>
                  <input
                    className="inp"
                    dir="auto"
                    value={form.slug}
                    maxLength={220}
                    onChange={(e) => {
                      setSlugTouched(true);
                      setForm({ ...form, slug: slugify(e.target.value) });
                    }}
                  />
                </Field>
              </div>
              <Field label={t("articlesAdmin.summary")} hint={t("articlesAdmin.summaryHint")}>
                <textarea className="inp" rows={2} value={form.summary} maxLength={1000} required onChange={(e) => setForm({ ...form, summary: e.target.value })} />
              </Field>
              <div className="row between wrap-r gap-s">
                <b className="sm">{t("articlesAdmin.body")}</b>
                <Seg<"w" | "p">
                  items={[
                    { value: "w", label: t("articlesAdmin.edit") },
                    { value: "p", label: t("articlesAdmin.preview") },
                  ]}
                  value={mode}
                  onChange={setMode}
                  label={t("articlesAdmin.body")}
                />
              </div>
              {mode === "w" ? (
                <>
                  <textarea
                    className="inp"
                    rows={18}
                    dir="auto"
                    value={form.contentMd}
                    onChange={(e) => setForm({ ...form, contentMd: e.target.value })}
                    style={{ lineHeight: 1.9 }}
                    aria-label={t("articlesAdmin.body")}
                  />
                  <span className="xs mut">{t("articlesAdmin.bodyHint")}</span>
                </>
              ) : (
                <div className="well prose" style={{ maxWidth: "none" }} dangerouslySetInnerHTML={{ __html: preview }} />
              )}
              <div className="fgrid" style={{ ["--c" as string]: 2 }}>
                <Field label={t("articlesAdmin.meta")} hint={t("articlesAdmin.metaHint")}>
                  <textarea className="inp" rows={2} value={form.metaDescription} maxLength={320} onChange={(e) => setForm({ ...form, metaDescription: e.target.value })} />
                </Field>
                <Field label={t("articlesAdmin.cover")} hint={t("articlesAdmin.coverHint")}>
                  <input className="inp ltr" value={form.coverImageUrl} maxLength={500} onChange={(e) => setForm({ ...form, coverImageUrl: e.target.value })} />
                </Field>
                <Field label={t("articlesAdmin.author")}>
                  <input className="inp" value={form.authorName} maxLength={120} onChange={(e) => setForm({ ...form, authorName: e.target.value })} />
                </Field>
                <Field label={t("articlesAdmin.tags")} hint={t("articlesAdmin.tagsHint")}>
                  <input className="inp" value={form.tags} maxLength={300} onChange={(e) => setForm({ ...form, tags: e.target.value })} />
                </Field>
              </div>
              <div className="row between wrap-r gap-m">
                <div className="row gap-s">
                  <Switch on={form.isPublished} onChange={(v) => setForm({ ...form, isPublished: v })} label={t("articlesAdmin.publish")} />
                  <span className="sm">{t("articlesAdmin.publish")}</span>
                </div>
                <div className="row gap-s">
                  {form.id ? (
                    <button type="button" className="btn ghost danger" onClick={() => void remove()} disabled={busy}>
                      <Icon name="trash" size="s" />
                      {t("articlesAdmin.remove")}
                    </button>
                  ) : null}
                  <button type="submit" className="btn pri" disabled={busy}>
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
