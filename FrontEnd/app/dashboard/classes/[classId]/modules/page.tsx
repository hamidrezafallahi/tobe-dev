"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { useEffect, useMemo, useRef, useState, type FormEvent } from "react";

import ClassHead from "@components/shell/ClassHead";
import DashShell from "@components/shell/DashShell";
import { Empty, ErrorNote, Field, Icon, LoadingCards, Pill, SearchBox, Switch, cx, type IconName } from "@components/ui/kit";
import { Modal } from "@components/ui/overlay";
import { fa } from "@lib/fa";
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

function itemMeta(it: ClassModuleContentItem): [IconName, string] {
  if (isModuleGrammar(it.contentType)) return ["note", "درس گرامر"];
  if (isModuleExternal(it.contentType)) return ["ext", "لینک خارجی"];
  const t = String(it.mediaType ?? "").toLowerCase();
  if (t === "audio" || t === "1") return ["audio", "فایل صوتی"];
  if (t === "video" || t === "2") return ["play", "ویدیو"];
  return ["file", "فایل کتابخانه"];
}

function move<T>(list: T[], from: number, to: number): T[] {
  const next = [...list];
  const [x] = next.splice(from, 1);
  next.splice(Math.max(0, Math.min(next.length, to)), 0, x);
  return next;
}

/** Teacher: build the class learning path — modules and their items, ordered and published. */
export default function ClassModulesPage() {
  const params = useParams<{ classId: string }>();
  const classId = Number(params?.classId ?? 0);
  const role = useAppSelector((s) => s.auth.role);
  const canManage = hasStaffAccess(role) || role === "Teacher";
  const path = useApi<ClassLearningPathModule[]>(classId && canManage ? `Modules/learning-path?classId=${classId}` : null, { id: `path-${classId}` });
  const library = useApi<LibraryItemApi[]>(canManage ? "Library" : null, { id: "library-all" });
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
    const r = await run("Modules", "POST", { classId, title: newTitle.trim() }, "ماژول ساخته شد");
    if (r.ok) {
      setNewTitle("");
      setCreating(false);
      refresh();
    }
  }
  async function save(m: ClassLearningPathModule, patch: { title?: string; isPublished?: boolean }) {
    const body = { title: patch.title ?? m.title, isPublished: patch.isPublished ?? m.isPublished };
    setModules((list) => list.map((x) => (x.id === m.id ? { ...x, ...body } : x)));
    const r = await run(`Modules/${m.id}`, "PUT", body, patch.isPublished === undefined ? "ذخیره شد" : body.isPublished ? "ماژول منتشر شد" : "ماژول به پیش‌نویس برگشت");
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
    if (!window.confirm(`ماژول «${m.title}» و آیتم‌هایش حذف شود؟`)) return;
    const r = await run(`Modules/${m.id}`, "DELETE", undefined, "ماژول حذف شد");
    if (r.ok) refresh();
  }
  async function removeItem(it: ClassModuleContentItem) {
    const r = await run(`Modules/items/${it.id}`, "DELETE", undefined, "آیتم برداشته شد");
    if (r.ok) refresh();
  }
  async function submitAdd(e: FormEvent) {
    e.preventDefault();
    if (!add) return;
    const r =
      add.kind === "library"
        ? await run(`Modules/${add.moduleId}/items/library`, "POST", { libraryItemId: Number(add.pick) }, "فایل اضافه شد")
        : add.kind === "grammar"
          ? await run(`Modules/${add.moduleId}/items/grammar`, "POST", { grammarLessonId: Number(add.pick) }, "درس گرامر اضافه شد")
          : await run(`Modules/${add.moduleId}/items/external`, "POST", { title: add.title.trim(), url: add.url.trim() }, "لینک اضافه شد");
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
          ? (grammar.data ?? []).map((g) => ({ id: g.id, title: g.title, sub: [g.level, g.isPublished === false ? "منتشر نشده" : null].filter(Boolean).join(" · ") }))
          : [];
    return list.filter((o) => !q || o.title.toLowerCase().includes(q));
  }, [add, library.data, grammar.data]);

  return (
    <DashShell title="ماژول‌ها" back="/dashboard">
      <ClassHead classId={classId} active="modules" />
      {!canManage ? (
        <Empty icon="lock" title="فقط استاد و پذیرش به این بخش دسترسی دارند" action={<Link className="btn sec" href={`/dashboard/classes/${classId}/learn`}>مسیر یادگیری</Link>} />
      ) : (
        <>
          <div className="row between wrap-r gap-s">
            <h2 className="h2">ماژول‌ها</h2>
            <div className="row gap-s">
              <Link className="btn sec" href={`/dashboard/classes/${classId}/learn`}>
                <Icon name="eye" size="s" />
                پیش‌نمایش زبان‌آموز
              </Link>
              <button type="button" className="btn pri" onClick={() => setCreating(true)}>
                <Icon name="plus" size="s" />
                ماژول تازه
              </button>
            </div>
          </div>
          {creating ? (
            <form className="card s row gap-s wrap-r" onSubmit={(e) => void create(e)}>
              <label className="grow" style={{ minWidth: 220 }}>
                <span className="sr">عنوان ماژول</span>
                <input className="inp" value={newTitle} onChange={(e) => setNewTitle(e.target.value)} placeholder="مثلاً Unit 3 · Travel" maxLength={200} autoFocus />
              </label>
              <button type="submit" className="btn pri" disabled={busy || !newTitle.trim()}>
                ساخت
              </button>
              <button type="button" className="btn ghost" onClick={() => setCreating(false)}>
                انصراف
              </button>
            </form>
          ) : null}

          {path.isLoading ? (
            <LoadingCards n={3} />
          ) : path.error ? (
            <ErrorNote onRetry={refresh} />
          ) : modules.length === 0 ? (
            <Empty icon="layers" title="هنوز ماژولی نساخته‌اید" text="هر ماژول معمولاً یک واحد کتاب است؛ فایل، درس گرامر و لینک را داخلش بگذارید و وقتی آماده شد منتشر کنید." action={<button type="button" className="btn pri" onClick={() => setCreating(true)}>ماژول تازه</button>} />
          ) : (
            <div className="col gap-m">
              {modules.map((m, i) => (
                <section
                  key={m.id}
                  className="card col gap-m"
                  onDragOver={(e) => {
                    if (drag.current?.kind === "module") e.preventDefault();
                  }}
                  onDrop={() => {
                    const d = drag.current;
                    if (d?.kind === "module" && d.index !== i) void reorderModules(move(modules, d.index, i));
                    drag.current = null;
                  }}
                >
                  <div className="row gap-m wrap-r">
                    <span className="faint" style={{ cursor: "grab" }} draggable onDragStart={() => (drag.current = { kind: "module", index: i })} aria-hidden="true">
                      <Icon name="drag" />
                    </span>
                    <span className="num" style={{ color: "var(--faint)", fontSize: 18 }}>
                      {fa(i + 1)}
                    </span>
                    {editing?.id === m.id ? (
                      <form
                        className="row gap-s grow"
                        onSubmit={(e) => {
                          e.preventDefault();
                          if (editing.title.trim()) void save(m, { title: editing.title.trim() });
                          setEditing(null);
                        }}
                      >
                        <input className="inp grow" value={editing.title} onChange={(e) => setEditing({ ...editing, title: e.target.value })} maxLength={200} autoFocus aria-label="عنوان ماژول" />
                        <button type="submit" className="btn pri sm">
                          ذخیره
                        </button>
                      </form>
                    ) : (
                      <b className={cx("h3 grow", isLatin(m.title) && "lat ltr")} style={{ textAlign: "start", minWidth: 0 }}>
                        {m.title}
                      </b>
                    )}
                    {m.isPublished ? <Pill tone="ok">منتشرشده</Pill> : <Pill>پیش‌نویس</Pill>}
                    <Switch on={m.isPublished} onChange={(v) => void save(m, { isPublished: v })} label={`انتشار ماژول ${m.title}`} />
                    <span style={{ position: "relative" }}>
                      <button type="button" className="btn ghost sm ic" aria-label="گزینه‌های ماژول" aria-expanded={menu === m.id} onClick={() => setMenu(menu === m.id ? null : m.id)}>
                        <Icon name="moreV" size="s" />
                      </button>
                      {menu === m.id ? (
                        <span className="pop" role="menu" style={{ top: "calc(100% + 6px)", bottom: "auto", insetInlineStart: "auto", insetInlineEnd: 0, translate: "none", flexDirection: "column", alignItems: "stretch" }}>
                          <button type="button" role="menuitem" onClick={() => { setMenu(null); setEditing({ id: m.id, title: m.title }); }}>
                            <Icon name="edit" size="s" />
                            تغییر عنوان
                          </button>
                          <button type="button" role="menuitem" disabled={i === 0} onClick={() => { setMenu(null); void reorderModules(move(modules, i, i - 1)); }}>
                            <Icon name="chevU" size="s" />
                            بالاتر
                          </button>
                          <button type="button" role="menuitem" disabled={i === modules.length - 1} onClick={() => { setMenu(null); void reorderModules(move(modules, i, i + 1)); }}>
                            <Icon name="chevD" size="s" />
                            پایین‌تر
                          </button>
                          <button type="button" role="menuitem" style={{ color: "var(--bad)" }} onClick={() => { setMenu(null); void removeModule(m); }}>
                            <Icon name="trash" size="s" />
                            حذف ماژول
                          </button>
                        </span>
                      ) : null}
                    </span>
                  </div>

                  {m.items.length ? (
                    <ul className="col gap-xs">
                      {m.items.map((it, j) => {
                        const [icon, label] = itemMeta(it);
                        return (
                          <li
                            key={it.id}
                            className="row gap-m"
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
                            <span className={cx("sm m6 grow", isLatin(it.title) && "lat ltr")} style={{ textAlign: "start", minWidth: 0 }}>
                              {it.title}
                            </span>
                            <span className="xs mut dt-only">{label}</span>
                            {it.isPublished === false ? <Pill tone="warn">درس منتشر نشده</Pill> : null}
                            <span className="row gap-xs">
                              <button type="button" className="btn ghost xs ic" aria-label="بالاتر" disabled={j === 0} onClick={() => void reorderItems(m.id, move(m.items, j, j - 1))}>
                                <Icon name="chevU" size="s" />
                              </button>
                              <button type="button" className="btn ghost xs ic" aria-label="پایین‌تر" disabled={j === m.items.length - 1} onClick={() => void reorderItems(m.id, move(m.items, j, j + 1))}>
                                <Icon name="chevD" size="s" />
                              </button>
                              <button type="button" className="btn ghost xs ic" aria-label={`برداشتن ${it.title}`} style={{ color: "var(--bad)" }} onClick={() => void removeItem(it)}>
                                <Icon name="x" size="s" />
                              </button>
                            </span>
                          </li>
                        );
                      })}
                    </ul>
                  ) : (
                    <p className="sm mut">این ماژول هنوز آیتمی ندارد.</p>
                  )}
                  <div className="row wrap-r gap-s">
                    <button type="button" className="btn ghost sm" onClick={() => setAdd({ moduleId: m.id, kind: "library", pick: "", title: "", url: "", q: "" })}>
                      <Icon name="folder" size="s" />
                      فایل از کتابخانه
                    </button>
                    <button type="button" className="btn ghost sm" onClick={() => setAdd({ moduleId: m.id, kind: "grammar", pick: "", title: "", url: "", q: "" })}>
                      <Icon name="note" size="s" />
                      درس گرامر
                    </button>
                    <button type="button" className="btn ghost sm" onClick={() => setAdd({ moduleId: m.id, kind: "external", pick: "", title: "", url: "", q: "" })}>
                      <Icon name="link" size="s" />
                      لینک
                    </button>
                  </div>
                </section>
              ))}
            </div>
          )}
        </>
      )}

      <Modal
        open={add !== null}
        onClose={() => setAdd(null)}
        title={add?.kind === "library" ? "افزودن فایل از کتابخانه" : add?.kind === "grammar" ? "افزودن درس گرامر" : "افزودن لینک"}
        footer={
          <>
            <button type="button" className="btn ghost" onClick={() => setAdd(null)}>
              انصراف
            </button>
            <button type="submit" form="add-item" className="btn pri" disabled={busy || (add?.kind === "external" ? !add.title.trim() || !add.url.trim() : !add?.pick)}>
              افزودن
            </button>
          </>
        }
      >
        {add ? (
          <form id="add-item" className="col gap-m" onSubmit={(e) => void submitAdd(e)}>
            {add.kind === "external" ? (
              <>
                <Field label="عنوان">
                  <input className="inp" value={add.title} onChange={(e) => setAdd({ ...add, title: e.target.value })} maxLength={200} required />
                </Field>
                <Field label="نشانی">
                  <input className="inp ltr" type="url" value={add.url} onChange={(e) => setAdd({ ...add, url: e.target.value })} placeholder="https://" required />
                </Field>
              </>
            ) : (
              <>
                <SearchBox value={add.q} onChange={(q) => setAdd({ ...add, q })} placeholder="جستجو…" autoFocus />
                <div className="col gap-xs" style={{ maxHeight: 320, overflow: "auto" }} role="radiogroup" aria-label="انتخاب">
                  {options.length === 0 ? <p className="sm mut">موردی پیدا نشد.</p> : null}
                  {options.map((o) => (
                    <button key={o.id} type="button" role="radio" aria-checked={add.pick === String(o.id)} className={cx("opt-c", add.pick === String(o.id) && "on")} style={{ minHeight: 48 }} onClick={() => setAdd({ ...add, pick: String(o.id) })}>
                      <span className="rad" />
                      <span className="col grow" style={{ gap: 0 }}>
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
                    فایل تازه را در کتابخانه آپلود کنید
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
