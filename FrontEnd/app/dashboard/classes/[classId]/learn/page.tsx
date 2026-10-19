"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { useEffect, useState } from "react";

import Flashcards from "@components/learn/Flashcards";
import DashShell from "@components/shell/DashShell";
import { Empty, ErrorNote, Icon, LoadingCards, PageHead, Pill, cx, type IconName } from "@components/ui/kit";
import { fa } from "@lib/fa";
import { useAction, useApi } from "@lib/useApi";
import { isModuleExternal, isModuleGrammar, isModuleLibrary, type ClassLearningPathModule, type ClassModuleContentItem, type ClassQuizSummary } from "@models/index";
import type { WordBank } from "@models/redesign";

type ClassInfo = { id: number; title: string; level?: string; courseName?: string | null; termName?: string | null };

function itemHref(item: ClassModuleContentItem) {
  if (isModuleGrammar(item.contentType) && item.slug) return `/grammar/${item.slug}`;
  if (isModuleExternal(item.contentType) && item.externalUrl) return item.externalUrl;
  if (isModuleLibrary(item.contentType) && item.filePath) return item.filePath;
  return null;
}

function itemMeta(item: ClassModuleContentItem): [IconName, string] {
  if (isModuleGrammar(item.contentType)) return ["note", "درس گرامر"];
  if (isModuleExternal(item.contentType)) return ["ext", "لینک خارجی"];
  const t = String(item.mediaType ?? "").toLowerCase();
  if (t === "audio" || t === "1") return ["audio", "صوت"];
  if (t === "video" || t === "2") return ["play", "ویدیو"];
  if (t === "pdf" || t === "0") return ["file", "PDF"];
  return ["file", "فایل کتابخانه"];
}

const isLatin = (s: string) => /[A-Za-z]/.test(s) && !/[؀-ۿ]/.test(s);

export default function ClassLearnPage() {
  const params = useParams<{ classId: string }>();
  const classId = String(params?.classId ?? "");
  const { data: cls } = useApi<ClassInfo>(classId ? `Classes/${classId}` : null, { id: `class-${classId}` });
  const path = useApi<ClassLearningPathModule[]>(classId ? `Modules/learning-path?classId=${encodeURIComponent(classId)}` : null, { id: `learn-${classId}` });
  const quizzes = useApi<ClassQuizSummary[]>(classId ? `Quizzes?classId=${encodeURIComponent(classId)}` : null, { id: `quizzes-${classId}` });
  const bank = useApi<WordBank>("WordBank?due=true&take=30", { id: "wordbank-due" });
  const { run } = useAction();
  const [done, setDone] = useState<Record<number, boolean>>({});

  useEffect(() => {
    const map: Record<number, boolean> = {};
    for (const m of path.data ?? []) for (const it of m.items) map[it.id] = Boolean(it.isCompleted);
    setDone(map);
  }, [path.data]);

  async function toggle(id: number) {
    const next = !done[id];
    setDone((d) => ({ ...d, [id]: next }));
    const r = await run(`Modules/items/${id}/complete`, next ? "POST" : "DELETE", undefined, undefined);
    if (!r.ok) setDone((d) => ({ ...d, [id]: !next }));
  }

  const modules = path.data ?? [];
  const firstOpen = modules.findIndex((m) => m.items.some((it) => !done[it.id]));
  const published = (quizzes.data ?? []).filter((q) => q.isPublished);
  const title = cls?.courseName ?? cls?.title ?? "مسیر یادگیری";

  return (
    <DashShell title="مسیر یادگیری" back="/dashboard/learn">
      <PageHead
        title="مسیر یادگیری"
        sub={`${[cls?.courseName, cls?.title].filter(Boolean).join(" · ")}${cls ? " · " : ""}محتوای منتشرشده به ترتیب ماژول`}
        crumbs={[["کلاس‌های من", "/dashboard/learn"], [title]]}
        actions={
          <Link className="btn sec" href={`/dashboard/classes/${classId}/assignments`}>
            <Icon name="inbox" size="s" />
            تکالیف کلاس
          </Link>
        }
      />
      <div className="split t-stack" style={{ ["--aside" as string]: "340px" }}>
        <div className="col gap-m">
          {path.isLoading ? (
            <LoadingCards n={3} />
          ) : path.error ? (
            <ErrorNote text="دریافت مسیر یادگیری ممکن نشد. ممکن است در این کلاس ثبت‌نام نکرده باشید." onRetry={() => void path.refetch()} />
          ) : modules.length === 0 ? (
            <Empty icon="route" title="هنوز محتوایی منتشر نشده است" text="استاد به‌زودی ماژول‌های این کلاس را منتشر می‌کند." />
          ) : (
            modules.map((m, i) => {
              const count = m.items.filter((it) => done[it.id]).length;
              const complete = m.items.length > 0 && count === m.items.length;
              const state = complete ? "done" : i === firstOpen ? "now" : firstOpen >= 0 && i > firstOpen ? "next" : "now";
              return (
                <section key={m.id} className="card col gap-m" style={state === "next" ? { opacity: 0.8 } : undefined}>
                  <div className="row gap-m">
                    <span className={cx("ico", state === "done" ? "ok" : state === "next" && "navy")}>{state === "done" ? <Icon name="check" /> : <b className="num">{fa(i + 1)}</b>}</span>
                    <div className="col grow" style={{ gap: 0, minWidth: 0 }}>
                      <b className={cx("h3", isLatin(m.title) && "lat ltr")} style={isLatin(m.title) ? { textAlign: "start" } : undefined}>
                        {m.title}
                      </b>
                      <span className="xs mut">
                        ماژول {fa(i + 1)} · {fa(count)} از {fa(m.items.length)} انجام شد
                      </span>
                    </div>
                    {state === "done" ? <Pill tone="ok">کامل</Pill> : state === "now" ? <Pill tone="teal">در حال یادگیری</Pill> : <Pill tone="out">بعدی</Pill>}
                  </div>
                  {m.items.length ? (
                    <ul className="list">
                      {m.items.map((it) => {
                        const href = itemHref(it);
                        const [icon, label] = itemMeta(it);
                        const external = !isModuleGrammar(it.contentType);
                        return (
                          <li key={it.id} className="row gap-m">
                            <button type="button" className="btn ghost sm ic" onClick={() => void toggle(it.id)} aria-pressed={Boolean(done[it.id])} aria-label={done[it.id] ? `برداشتن تیک ${it.title}` : `علامت انجام‌شده برای ${it.title}`} style={{ color: done[it.id] ? "var(--ok)" : "var(--faint)" }}>
                              <Icon name={done[it.id] ? "checkC" : "rec"} size="s" />
                            </button>
                            <span className="ico navy" style={{ width: 32, height: 32, borderRadius: 9 }}>
                              <Icon name={icon} size="s" />
                            </span>
                            <span className="col grow" style={{ gap: 0, minWidth: 0 }}>
                              <span className={cx("sm m6", isLatin(it.title) && "lat ltr")} style={{ textAlign: "start", textDecoration: done[it.id] ? "line-through" : undefined, textDecorationColor: "var(--faint)" }}>
                                {it.title}
                              </span>
                              <span className="xs mut">{label}</span>
                            </span>
                            {href ? (
                              <Link className="btn ghost sm" href={href} target={external ? "_blank" : undefined} rel={external ? "noopener noreferrer" : undefined}>
                                مشاهده
                              </Link>
                            ) : (
                              <span className="xs faint">بدون لینک</span>
                            )}
                          </li>
                        );
                      })}
                    </ul>
                  ) : (
                    <p className="sm mut">این ماژول هنوز آیتمی ندارد.</p>
                  )}
                </section>
              );
            })
          )}
        </div>
        <aside className="col gap-m sticky">
          {(bank.data?.items ?? []).length ? (
            <Flashcards words={bank.data?.items ?? []} title={`واژه‌های من · ${fa(bank.data?.stats.dueCount ?? 0)} کارت امروز`} onReviewed={() => undefined} />
          ) : (
            <div className="card col gap-s">
              <b className="h3">واژه‌های من</b>
              <span className="sm mut">{bank.data?.stats.total ? "امروز کارتی برای مرور ندارید." : "واژه‌هایی که استاد سر کلاس سنجاق می‌کند اینجا جمع می‌شوند."}</span>
              <Link className="lnk sm" href="/dashboard/words">
                همهٔ واژه‌ها
              </Link>
            </div>
          )}
          <div className="card col gap-s">
            <div className="row between">
              <b className="h4">آزمون‌های این کلاس</b>
              <Link className="lnk xs" href={`/dashboard/classes/${classId}/quizzes`}>
                همه
              </Link>
            </div>
            {published.length ? (
              published.map((q) => (
                <Link key={q.id} className="row between sm" href={`/dashboard/classes/${classId}/quizzes?quiz=${q.id}`}>
                  <span className={cx(isLatin(q.title) && "lat ltr")}>{q.title}</span>
                  <Pill tone="teal">{fa(q.questionCount)} سؤال</Pill>
                </Link>
              ))
            ) : (
              <span className="sm mut">آزمون منتشرشده‌ای نیست.</span>
            )}
          </div>
        </aside>
      </div>
    </DashShell>
  );
}
