"use client";

import ResponsiveList from "@components/ui/ResponsiveList";
import Link from "next/link";
import { useParams } from "next/navigation";
import { useEffect, useMemo, useRef, useState, type FormEvent } from "react";

import ClassHead from "@components/shell/ClassHead";
import ContentLanguageSelect, { useContentLanguages } from "@components/ui/ContentLanguageSelect";
import { ENGLISH_LANGUAGE_ID, languageName } from "@lib/contentLanguages";
import DashShell from "@components/shell/DashShell";
import { Empty, ErrorNote, Field, Icon, LoadingCards, Pill, SearchBox, Switch, cx, type IconName } from "@components/ui/kit";
import { Modal } from "@components/ui/overlay";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import {
  isModuleExternal,
  isModuleGrammar,
  type ClassLearningPathModule,
  type ClassModuleContentItem,
  type GrammarLessonApi,
  type LibraryItemApi,
} from "@models/index";
import { useAppSelector } from "@store/index";

type AddKind = "library" | "grammar" | "external";
type AddState = { moduleId: number; kind: AddKind; pick: string; title: string; url: string; q: string };

const isLatin = (s: string) => /[A-Za-z]/.test(s) && !/[؀-ۿ]/.test(s);

function itemMeta(it: ClassModuleContentItem): [IconName, MessageKey] {
  if (isModuleGrammar(it.contentType)) return ["note", "modules.kind.grammar"];
  if (isModuleExternal(it.contentType)) return ["ext", "modules.kind.external"];
  const type = String(it.mediaType ?? "").toLowerCase();
  if (type === "audio" || type === "1") return ["audio", "modules.kind.audio"];
  if (type === "video" || type === "2") return ["play", "modules.kind.video"];
  return ["file", "modules.kind.file"];
}

function move<T>(list: T[], from: number, to: number): T[] {
  const next = [...list];
  const [x] = next.splice(from, 1);
  next.splice(Math.max(0, Math.min(next.length, to)), 0, x);
  return next;
}

/** Teacher: build the class learning path — modules and their items, ordered and published. */
export default function ClassModulesPage() {
  const { t, num } = useI18n();
  const params = useParams<{ classId: string }>();
  const classId = Number(params?.classId ?? 0);
  const role = useAppSelector((s) => s.auth.role);
  const canManage = hasStaffAccess(role) || role === "Teacher";
  const path = useApi<ClassLearningPathModule[]>(classId && canManage ? `Modules/learning-path?classId=${classId}` : null, { id: `path-${classId}` });
  const library = useApi<LibraryItemApi[]>(canManage ? "Library" : null, { id: "library-all" });
  const [grammarLanguageId, setGrammarLanguageId] = useState(ENGLISH_LANGUAGE_ID);
  const languages = useContentLanguages(canManage).data;
  const grammarUrl = hasStaffAccess(role) ? "Grammar/admin/all" : "Grammar";
  const grammar = useApi<GrammarLessonApi[]>(canManage ? grammarUrl : null, { id: `grammar-${grammarUrl}` });
  const { run, busy } = useAction();
  const [modules, setModules] = useState<ClassLearningPathModule[]>([]);
  const [newTitle, setNewTitle] = useState("");
  const [creating, setCreating] = useState(false);
  const [editing, setEditing] = useState<{ id: number; title: string } | null>(null);
  const [add, setAdd] = useState<AddState | null>(null);
  const [menu, setMenu] = useState<number | null>(null);
  const drag = useRef<{ kind: "module" | "item"; moduleId?: number; index: number } | null>(null);

  useEffect(() => {
    if (path.data) setModules(path.data);
  }, [path.data]);

  const refresh = () => void path.refetch();

  async function create(e: FormEvent) {
    e.preventDefault();
    if (!newTitle.trim()) return;
    const r = await run("Modules", "POST", { classId, title: newTitle.trim() }, t("modules.created"));
    if (r.ok) {
      setNewTitle("");
      setCreating(false);
      refresh();
    }
  }
  async function save(m: ClassLearningPathModule, patch: { title?: string; isPublished?: boolean }) {
    const body = { title: patch.title ?? m.title, isPublished: patch.isPublished ?? m.isPublished };
    setModules((list) => list.map((x) => (x.id === m.id ? { ...x, ...body } : x)));
    const r = await run(`Modules/${m.id}`, "PUT", body, patch.isPublished === undefined ? t("modules.saved") : body.isPublished ? t("modules.published") : t("modules.unpublished"));
    if (!r.ok) refresh();
  }
  async function reorderModules(next: ClassLearningPathModule[]) {
    setModules(next);
    const r = await run("Modules/reorder", "PUT", { classId, moduleIds: next.map((m) => m.id) }, undefined);
    if (!r.ok) refresh();
  }
  async function reorderItems(moduleId: number, items: ClassModuleContentItem[]) {
    setModules((list) => list.map((m) => (m.id === moduleId ? { ...m, items } : m)));
    const r = await run(`Modules/${moduleId}/items/reorder`, "PUT", { itemIds: items.map((i) => i.id) }, undefined);
    if (!r.ok) refresh();
  }
  async function removeModule(m: ClassLearningPathModule) {
    if (!window.confirm(t("modules.confirmDelete", { title: m.title }))) return;
    const r = await run(`Modules/${m.id}`, "DELETE", undefined, t("modules.deleted"));
    if (r.ok) refresh();
  }
  async function removeItem(it: ClassModuleContentItem) {
    const r = await run(`Modules/items/${it.id}`, "DELETE", undefined, t("modules.itemRemoved"));
    if (r.ok) refresh();
  }
  async function submitAdd(e: FormEvent) {
    e.preventDefault();
    if (!add) return;
    const r =
      add.kind === "library"
        ? await run(`Modules/${add.moduleId}/items/library`, "POST", { libraryItemId: Number(add.pick) }, t("modules.fileAdded"))
        : add.kind === "grammar"
          ? await run(`Modules/${add.moduleId}/items/grammar`, "POST", { grammarLessonId: Number(add.pick) }, t("modules.grammarAdded"))
          : await run(`Modules/${add.moduleId}/items/external`, "POST", { title: add.title.trim(), url: add.url.trim() }, t("modules.linkAdded"));
    if (r.ok) {
      setAdd(null);
      refresh();
    }
  }

  const options = useMemo(() => {
    if (!add) return [] as Array<{ id: number; title: string; sub?: string }>;
    const q = add.q.trim().toLowerCase();
    const list =
      add.kind === "library"
        ? (library.data ?? []).map((l) => ({ id: l.id, title: l.title, sub: l.mediaType }))
        : add.kind === "grammar"
          ? (grammar.data ?? []).filter((g) => !grammarLanguageId || (g.languageId ?? ENGLISH_LANGUAGE_ID) === grammarLanguageId).map((g) => ({ id: g.id, title: g.title, sub: [languageName(languages ?? [], g.languageId), g.level, g.isPublished === false ? t("modules.notPublished") : null].filter(Boolean).join(" · ") }))
          : [];
    return list.filter((o) => !q || o.title.toLowerCase().includes(q));
  }, [add, library.data, grammar.data, grammarLanguageId, languages, t]);

  return (
    <DashShell title={t("modules.title")} back="/dashboard">
      <ClassHead classId={classId} active="modules" />
      {!canManage ? (
        <Empty icon="lock" title={t("modules.teacherOnly")} action={<Link className="btn sec" href={`/dashboard/classes/${classId}/learn`}>{t("modules.learningPath")}</Link>} />
      ) : (
        <>
          <div className="flex items-center justify-between flex-wrap gap-2">
            <h2 className="h2">{t("modules.title")}</h2>
            <div className="flex items-center gap-2">
              <Link className="btn sec" href={`/dashboard/classes/${classId}/learn`}>
                <Icon name="eye" size="s" />
                {t("modules.studentPreview")}
              </Link>
              <button type="button" className="btn pri" onClick={() => setCreating(true)}>
                <Icon name="plus" size="s" />
                {t("modules.new")}
              </button>
            </div>
          </div>
          {creating ? (
            <form className="card s flex items-center gap-2 flex-wrap" onSubmit={(e) => void create(e)}>
              <label className="min-w-0 flex-1" style={{ minWidth: 220 }}>
                <span className="sr-only">{t("modules.moduleTitle")}</span>
                <input className="inp" value={newTitle} onChange={(e) => setNewTitle(e.target.value)} placeholder={t("modules.titlePlaceholder")} maxLength={200} autoFocus />
              </label>
              <button type="submit" className="btn pri" disabled={busy || !newTitle.trim()}>
                {t("modules.create")}
              </button>
              <button type="button" className="btn ghost" onClick={() => setCreating(false)}>
                {t("common.cancel")}
              </button>
            </form>
          ) : null}

          {path.isLoading ? (
            <LoadingCards n={3} />
          ) : path.error ? (
            <ErrorNote text={path.error} onRetry={refresh} />
          ) : modules.length === 0 ? (
            <Empty icon="layers" title={t("modules.emptyT")} text={t("modules.emptyS")} action={<button type="button" className="btn pri" onClick={() => setCreating(true)}>{t("modules.new")}</button>} />
          ) : (
            <div className="flex flex-col gap-4">
              <ResponsiveList>{modules.map((m, i) => (
                <section
                  key={m.id}
                  className="card flex flex-col gap-4"
                  onDragOver={(e) => {
                    if (drag.current?.kind === "module") e.preventDefault();
                  }}
                  onDrop={() => {
                    const d = drag.current;
                    if (d?.kind === "module" && d.index !== i) void reorderModules(move(modules, d.index, i));
                    drag.current = null;
                  }}
                >
                  <div className="flex items-center gap-4 flex-wrap">
                    <span className="faint" style={{ cursor: "grab" }} draggable onDragStart={() => (drag.current = { kind: "module", index: i })} aria-hidden="true">
                      <Icon name="drag" />
                    </span>
                    <span className="tabular-nums" style={{ color: "var(--faint)", fontSize: 18 }}>
                      {num(i + 1)}
                    </span>
                    {editing?.id === m.id ? (
                      <form
                        className="flex items-center gap-2 min-w-0 flex-1"
                        onSubmit={(e) => {
                          e.preventDefault();
                          if (editing.title.trim()) void save(m, { title: editing.title.trim() });
                          setEditing(null);
                        }}
                      >
                        <input className="inp min-w-0 flex-1" value={editing.title} onChange={(e) => setEditing({ ...editing, title: e.target.value })} maxLength={200} autoFocus aria-label={t("modules.moduleTitle")} />
                        <button type="submit" className="btn pri sm">
                          {t("common.save")}
                        </button>
                      </form>
                    ) : (
                      <b className={cx("h3 min-w-0 flex-1", isLatin(m.title) && "lat ltr")} style={{ textAlign: "start", minWidth: 0 }}>
                        {m.title}
                      </b>
                    )}
                    {m.isPublished ? <Pill tone="ok">{t("modules.publishedPill")}</Pill> : <Pill>{t("modules.draftPill")}</Pill>}
                    <Switch on={m.isPublished} onChange={(v) => void save(m, { isPublished: v })} label={t("modules.publishModule", { title: m.title })} />
                    <span style={{ position: "relative" }}>
                      <button type="button" className="btn ghost sm ic" aria-label={t("modules.options")} aria-expanded={menu === m.id} onClick={() => setMenu(menu === m.id ? null : m.id)}>
                        <Icon name="moreV" size="s" />
                      </button>
                      {menu === m.id ? (
                        <span className="pop" role="menu" style={{ top: "calc(100% + 6px)", bottom: "auto", insetInlineStart: "auto", insetInlineEnd: 0, translate: "none", flexDirection: "column", alignItems: "stretch" }}>
                          <button type="button" role="menuitem" onClick={() => { setMenu(null); setEditing({ id: m.id, title: m.title }); }}>
                            <Icon name="edit" size="s" />
                            {t("modules.rename")}
                          </button>
                          <button type="button" role="menuitem" disabled={i === 0} onClick={() => { setMenu(null); void reorderModules(move(modules, i, i - 1)); }}>
                            <Icon name="chevU" size="s" />
                            {t("modules.up")}
                          </button>
                          <button type="button" role="menuitem" disabled={i === modules.length - 1} onClick={() => { setMenu(null); void reorderModules(move(modules, i, i + 1)); }}>
                            <Icon name="chevD" size="s" />
                            {t("modules.down")}
                          </button>
                          <button type="button" role="menuitem" style={{ color: "var(--bad)" }} onClick={() => { setMenu(null); void removeModule(m); }}>
                            <Icon name="trash" size="s" />
                            {t("modules.deleteModule")}
                          </button>
                        </span>
                      ) : null}
                    </span>
                  </div>

                  {m.items.length ? (
                    <ul className="flex flex-col gap-1">
                      <ResponsiveList inList>{m.items.map((it, j) => {
                        const [icon, label] = itemMeta(it);
                        return (
                          <li
                            key={it.id}
                            className="flex items-center gap-4"
                            style={{ padding: "10px 12px", borderRadius: 10, background: "var(--paper)" }}
                            onDragOver={(e) => {
                              if (drag.current?.kind === "item" && drag.current.moduleId === m.id) e.preventDefault();
                            }}
                            onDrop={(e) => {
                              e.stopPropagation();
                              const d = drag.current;
                              if (d?.kind === "item" && d.moduleId === m.id && d.index !== j) void reorderItems(m.id, move(m.items, d.index, j));
                              drag.current = null;
                            }}
                          >
                            <span className="faint" style={{ cursor: "grab" }} draggable onDragStart={(e) => { e.stopPropagation(); drag.current = { kind: "item", moduleId: m.id, index: j }; }} aria-hidden="true">
                              <Icon name="drag" size="s" />
                            </span>
                            <span className="ico navy" style={{ width: 30, height: 30, borderRadius: 8 }}>
                              <Icon name={icon} size="s" />
                            </span>
                            <span className={cx("sm m6 min-w-0 flex-1", isLatin(it.title) && "lat ltr")} style={{ textAlign: "start", minWidth: 0 }}>
                              {it.title}
                            </span>
                            <span className="xs mut dt-only">{t(label)}</span>
                            {it.isPublished === false ? <Pill tone="warn">{t("modules.lessonUnpublished")}</Pill> : null}
                            <span className="flex items-center gap-1">
                              <button type="button" className="btn ghost xs ic" aria-label={t("modules.up")} disabled={j === 0} onClick={() => void reorderItems(m.id, move(m.items, j, j - 1))}>
                                <Icon name="chevU" size="s" />
                              </button>
                              <button type="button" className="btn ghost xs ic" aria-label={t("modules.down")} disabled={j === m.items.length - 1} onClick={() => void reorderItems(m.id, move(m.items, j, j + 1))}>
                                <Icon name="chevD" size="s" />
                              </button>
                              <button type="button" className="btn ghost xs ic" aria-label={t("modules.removeItem", { title: it.title })} style={{ color: "var(--bad)" }} onClick={() => void removeItem(it)}>
                                <Icon name="x" size="s" />
                              </button>
                            </span>
                          </li>
                        );
                      })}</ResponsiveList>
                    </ul>
                  ) : (
                    <p className="sm mut">{t("modules.noItems")}</p>
                  )}
                  <div className="flex items-center flex-wrap gap-2">
                    <button type="button" className="btn ghost sm" onClick={() => setAdd({ moduleId: m.id, kind: "library", pick: "", title: "", url: "", q: "" })}>
                      <Icon name="folder" size="s" />
                      {t("modules.fromLibrary")}
                    </button>
                    <button type="button" className="btn ghost sm" onClick={() => setAdd({ moduleId: m.id, kind: "grammar", pick: "", title: "", url: "", q: "" })}>
                      <Icon name="note" size="s" />
                      {t("modules.grammar")}
                    </button>
                    <button type="button" className="btn ghost sm" onClick={() => setAdd({ moduleId: m.id, kind: "external", pick: "", title: "", url: "", q: "" })}>
                      <Icon name="link" size="s" />
                      {t("modules.link")}
                    </button>
                  </div>
                </section>
              ))}</ResponsiveList>
            </div>
          )}
        </>
      )}

      <Modal
        open={add !== null}
        onClose={() => setAdd(null)}
        title={add?.kind === "library" ? t("modules.addFile") : add?.kind === "grammar" ? t("modules.addGrammar") : t("modules.addLink")}
        footer={
          <>
            <button type="button" className="btn ghost" onClick={() => setAdd(null)}>
              {t("common.cancel")}
            </button>
            <button type="submit" form="add-item" className="btn pri" disabled={busy || (add?.kind === "external" ? !add.title.trim() || !add.url.trim() : !add?.pick)}>
              {t("modules.add")}
            </button>
          </>
        }
      >
        {add ? (
          <form id="add-item" className="flex flex-col gap-4" onSubmit={(e) => void submitAdd(e)}>
            {add.kind === "external" ? (
              <>
                <Field label={t("modules.titleLabel")}>
                  <input className="inp" value={add.title} onChange={(e) => setAdd({ ...add, title: e.target.value })} maxLength={200} required />
                </Field>
                <Field label={t("modules.url")}>
                  <input className="inp ltr" type="url" value={add.url} onChange={(e) => setAdd({ ...add, url: e.target.value })} placeholder="https://" required />
                </Field>
              </>
            ) : (
              <>
                {add.kind === "grammar" ? (
                  <ContentLanguageSelect value={grammarLanguageId} onChange={(id) => { setGrammarLanguageId(id); setAdd({ ...add, pick: "" }); }} languages={languages} allowAll />
                ) : null}
                <SearchBox value={add.q} onChange={(q) => setAdd({ ...add, q })} placeholder={t("modules.search")} autoFocus />
                <div className="flex flex-col gap-1" style={{ maxHeight: 320, overflow: "auto" }} role="radiogroup" aria-label={t("modules.pick")}>
                  {options.length === 0 ? <p className="sm mut">{t("modules.noneFound")}</p> : null}
                  {options.map((o) => (
                    <button key={o.id} type="button" role="radio" aria-checked={add.pick === String(o.id)} className={cx("opt-c", add.pick === String(o.id) && "on")} style={{ minHeight: 48 }} onClick={() => setAdd({ ...add, pick: String(o.id) })}>
                      <span className="rad" />
                      <span className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 0 }}>
                        <span className={cx("sm", isLatin(o.title) && "lat ltr")} style={{ textAlign: "start" }}>
                          {o.title}
                        </span>
                        {o.sub ? <span className="xs mut">{o.sub}</span> : null}
                      </span>
                    </button>
                  ))}
                </div>
                {add.kind === "library" ? (
                  <Link className="lnk xs" href="/dashboard/library">
                    {t("modules.uploadNew")}
                  </Link>
                ) : null}
              </>
            )}
          </form>
        ) : null}
      </Modal>
    </DashShell>
  );
}
