"use client";

import ResponsiveList from "@components/ui/ResponsiveList";
import Link from "next/link";
import { useParams } from "next/navigation";
import { useEffect, useState } from "react";

import Flashcards from "@components/learn/Flashcards";
import DashShell from "@components/shell/DashShell";
import { Empty, ErrorNote, Icon, LoadingCards, PageHead, Pill, cx, type IconName } from "@components/ui/kit";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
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

function itemMeta(item: ClassModuleContentItem): [IconName, MessageKey] {
  if (isModuleGrammar(item.contentType)) return ["note", "classLearn.kind.grammar"];
  if (isModuleExternal(item.contentType)) return ["ext", "classLearn.kind.external"];
  const t = String(item.mediaType ?? "").toLowerCase();
  if (t === "audio" || t === "1") return ["audio", "classLearn.kind.audio"];
  if (t === "video" || t === "2") return ["play", "classLearn.kind.video"];
  if (t === "pdf" || t === "0") return ["file", "classLearn.kind.pdf"];
  return ["file", "classLearn.kind.file"];
}

const isLatin = (s: string) => /[A-Za-z]/.test(s) && !/[؀-ۿ]/.test(s);

export default function ClassLearnPage() {
  const { t, num } = useI18n();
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
  const title = cls?.courseName ?? cls?.title ?? t("classLearn.title");

  return (
    <DashShell title={t("classLearn.title")} back="/dashboard/learn">
      <PageHead
        title={t("classLearn.title")}
        sub={[cls?.courseName, cls?.title, t("classLearn.subTail")].filter(Boolean).join(" · ")}
        crumbs={[[t("classLearn.myClasses"), "/dashboard/learn"], [title]]}
        actions={
          <Link className="btn sec" href={`/dashboard/classes/${classId}/assignments`}>
            <Icon name="inbox" size="s" />
            {t("classLearn.assignments")}
          </Link>
        }
      />
      <div className="grid grid-cols-1 items-start gap-5 sm:gap-6 desktop:gap-8 desktop:grid-cols-[minmax(0,1fr)_var(--aside,360px)] max-desktop:[&>[data-sticky-aside]]:static" style={{ ["--aside" as string]: "340px" }}>
        <div className="flex flex-col gap-4">
          {path.isLoading ? (
            <LoadingCards n={3} />
          ) : path.error ? (
            <ErrorNote text={path.error} onRetry={() => void path.refetch()} />
          ) : modules.length === 0 ? (
            <Empty icon="route" title={t("classLearn.emptyT")} text={t("classLearn.emptyS")} />
          ) : (
            modules.map((m, i) => {
              const count = m.items.filter((it) => done[it.id]).length;
              const complete = m.items.length > 0 && count === m.items.length;
              const state = complete ? "done" : i === firstOpen ? "now" : firstOpen >= 0 && i > firstOpen ? "next" : "now";
              return (
                <section key={m.id} className="card flex flex-col gap-4" style={state === "next" ? { opacity: 0.8 } : undefined}>
                  <div className="flex items-center gap-4">
                    <span className={cx("ico", state === "done" ? "ok" : state === "next" && "navy")}>{state === "done" ? <Icon name="check" /> : <b className="tabular-nums">{num(i + 1)}</b>}</span>
                    <div className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 0, minWidth: 0 }}>
                      <b className={cx("h3", isLatin(m.title) && "lat ltr")} style={isLatin(m.title) ? { textAlign: "start" } : undefined}>
                        {m.title}
                      </b>
                      <span className="xs mut">
                        {t("classLearn.moduleProgress", { n: i + 1, done: count, total: m.items.length })}
                      </span>
                    </div>
                    {state === "done" ? <Pill tone="ok">{t("classLearn.complete")}</Pill> : state === "now" ? <Pill tone="teal">{t("classLearn.learning")}</Pill> : <Pill tone="out">{t("classLearn.next")}</Pill>}
                  </div>
                  {m.items.length ? (
                    <ul className="list">
                      <ResponsiveList inList>{m.items.map((it) => {
                        const href = itemHref(it);
                        const [icon, label] = itemMeta(it);
                        const external = !isModuleGrammar(it.contentType);
                        return (
                          <li key={it.id} className="flex items-center gap-4">
                            <button type="button" className="btn ghost sm ic" onClick={() => void toggle(it.id)} aria-pressed={Boolean(done[it.id])} aria-label={done[it.id] ? t("classLearn.untick", { title: it.title }) : t("classLearn.tick", { title: it.title })} style={{ color: done[it.id] ? "var(--ok)" : "var(--faint)" }}>
                              <Icon name={done[it.id] ? "checkC" : "rec"} size="s" />
                            </button>
                            <span className="ico navy" style={{ width: 32, height: 32, borderRadius: 9 }}>
                              <Icon name={icon} size="s" />
                            </span>
                            <span className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 0, minWidth: 0 }}>
                              <span className={cx("sm m6", isLatin(it.title) && "lat ltr")} style={{ textAlign: "start", textDecoration: done[it.id] ? "line-through" : undefined, textDecorationColor: "var(--faint)" }}>
                                {it.title}
                              </span>
                              <span className="xs mut">{t(label)}</span>
                            </span>
                            {href ? (
                              <Link className="btn ghost sm" href={href} target={external ? "_blank" : undefined} rel={external ? "noopener noreferrer" : undefined}>
                                {t("classLearn.view")}
                              </Link>
                            ) : (
                              <span className="xs faint">{t("classLearn.noLink")}</span>
                            )}
                          </li>
                        );
                      })}</ResponsiveList>
                    </ul>
                  ) : (
                    <p className="sm mut">{t("classLearn.noItems")}</p>
                  )}
                </section>
              );
            })
          )}
        </div>
        <aside data-sticky-aside className="flex flex-col gap-4 sm:sticky sm:top-24">
          {(bank.data?.items ?? []).length ? (
            <Flashcards words={bank.data?.items ?? []} title={t("classLearn.wordsDue", { count: bank.data?.stats.dueCount ?? 0 })} onReviewed={() => undefined} />
          ) : (
            <div className="card flex flex-col gap-2">
              <b className="h3">{t("classLearn.myWords")}</b>
              <span className="sm mut">{bank.data?.stats.total ? t("classLearn.noneDue") : t("classLearn.wordsHint")}</span>
              <Link className="lnk sm" href="/dashboard/words">
                {t("classLearn.allWords")}
              </Link>
            </div>
          )}
          <div className="card flex flex-col gap-2">
            <div className="flex items-center gap-3 justify-between">
              <b className="h4">{t("classLearn.quizzes")}</b>
              <Link className="lnk xs" href={`/dashboard/classes/${classId}/quizzes`}>
                {t("classLearn.all")}
              </Link>
            </div>
            {published.length ? (
              published.map((q) => (
                <Link key={q.id} className="flex items-center gap-3 justify-between sm" href={`/dashboard/classes/${classId}/quizzes?quiz=${q.id}`}>
                  <span className={cx(isLatin(q.title) && "lat ltr")}>{q.title}</span>
                  <Pill tone="teal">{t("classLearn.questions", { count: q.questionCount })}</Pill>
                </Link>
              ))
            ) : (
              <span className="sm mut">{t("classLearn.noQuizzes")}</span>
            )}
          </div>
        </aside>
      </div>
    </DashShell>
  );
}
