"use client";

import ResponsiveList from "@components/ui/ResponsiveList";
import Link from "next/link";
import { useMemo, useState } from "react";

import PracticeQuiz from "@/app/grammar/[slug]/PracticeQuiz";
import ContentLanguageSelect, { useContentLanguages } from "@components/ui/ContentLanguageSelect";
import { ENGLISH_LANGUAGE_ID } from "@lib/contentLanguages";
import DashShell from "@components/shell/DashShell";
import { Chips, Empty, ErrorNote, Icon, LoadingCards, Lvl, PageHead, Pill, SearchBox, cx } from "@components/ui/kit";
import { Drawer } from "@components/ui/overlay";
import { renderLesson } from "@lib/grammarMd";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import { CEFR_LEVELS } from "@models/index";
import type { GrammarLessonFull, StudentGrammar } from "@models/redesign";

const isLatin = (s: string) => /[A-Za-z]/.test(s) && !/[؀-ۿ]/.test(s);

/** "My grammar": lessons the teacher pinned in classes the student attended, to read again after class. */
export default function MyGrammarPage() {
  const { t, fmtDayDate } = useI18n();
  const { data, isLoading, error, refetch } = useApi<StudentGrammar[]>("GrammarBank", { id: "grammar-bank" });
  const { run } = useAction();
  const [languageId, setLanguageId] = useState(0);
  const languages = useContentLanguages().data;
  const [q, setQ] = useState("");
  const [level, setLevel] = useState("");
  const [openId, setOpenId] = useState<number | null>(null);
  const lesson = useApi<GrammarLessonFull>(openId ? `GrammarBank/${openId}` : null, { id: `grammar-bank-${openId}` });

  const items = useMemo(() => (data ?? []).filter((g) => !languageId || (g.languageId ?? ENGLISH_LANGUAGE_ID) === languageId), [data, languageId]);
  const rows = useMemo(() => {
    const term = q.trim().toLowerCase();
    return items
      .filter((g) => !level || g.level === level)
      .filter((g) => !term || g.title.toLowerCase().includes(term) || g.summary.toLowerCase().includes(term));
  }, [items, q, level]);
  const chips = useMemo(
    () => [
      { value: "", label: t("myGrammar.all"), count: items.length },
      ...CEFR_LEVELS.filter((l) => items.some((g) => g.level === l)).map((l) => ({ value: l as string, label: l, count: items.filter((g) => g.level === l).length })),
    ],
    [items, t]
  );
  const opened = items.find((g) => g.id === openId) ?? null;
  const html = useMemo(() => (lesson.data?.contentMd ? renderLesson(lesson.data.contentMd).html : ""), [lesson.data]);

  async function remove(g: StudentGrammar) {
    if (!window.confirm(t("myGrammar.confirmDelete", { title: g.title }))) return;
    const r = await run(`GrammarBank/${g.id}`, "DELETE", undefined, t("myGrammar.deleted"));
    if (r.ok) {
      if (openId === g.id) setOpenId(null);
      void refetch();
    }
  }

  return (
    <DashShell title={t("myGrammar.title")}>
      <PageHead
        title={t("myGrammar.title")}
        sub={t("myGrammar.sub")}
        actions={
          <Link className="btn sec" href="/grammar">
            <Icon name="book" size="s" />
            {t("myGrammar.allLessons")}
          </Link>
        }
      />
      {isLoading ? (
        <LoadingCards n={3} />
      ) : error ? (
        <ErrorNote text={error} onRetry={() => void refetch()} />
      ) : !data?.length ? (
        <Empty
          icon="note"
          title={t("myGrammar.emptyT")}
          text={t("myGrammar.emptyS")}
          action={
            <Link className="btn pri" href="/grammar">
              {t("myGrammar.browse")}
            </Link>
          }
        />
      ) : (
        <section className="flex flex-col gap-4">
          <div className="toolbar">
            {chips.length > 2 ? <Chips<string> scroll items={chips} value={level} onChange={setLevel} label={t("myGrammar.level")} /> : null}
            <ContentLanguageSelect value={languageId} onChange={setLanguageId} languages={languages} allowAll />
            <SearchBox value={q} onChange={setQ} placeholder={t("myGrammar.search")} className="search" />
          </div>
          {rows.length === 0 ? <p className="sm mut">{t("myGrammar.noResults")}</p> : null}
          <div className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-2">
            <ResponsiveList resetKey={JSON.stringify([q,level])}>{rows.map((g) => (
              <article key={g.id} className="card flex flex-col gap-2">
                <div className="flex items-center justify-between gap-2">
                  <span className="flex items-center gap-1 flex-wrap" style={{ minWidth: 0 }}>
                    <Lvl level={g.level} />
                    {g.sourceSessionId ? <Pill tone="teal">{t("myGrammar.inClass")}</Pill> : null}
                    {g.isPublished ? null : <Pill>{t("myGrammar.teacherNote")}</Pill>}
                  </span>
                  <span className="xs mut">{fmtDayDate(g.createdAt)}</span>
                </div>
                <b className={cx("h3", isLatin(g.title) && "lat ltr")} style={{ textAlign: "start" }}>
                  {g.title}
                </b>
                <p className="sm mut clamp2">{g.summary}</p>
                <div className="flex items-center gap-2 flex-wrap" style={{ marginTop: "auto" }}>
                  <button type="button" className="btn pri sm" onClick={() => setOpenId(g.id)}>
                    <Icon name="book" size="s" />
                    {t("myGrammar.read")}
                  </button>
                  <span className="xs mut">{t("myGrammar.minutes", { count: g.readMinutes })}</span>
                  <button type="button" className="btn ghost xs ic ms-auto" aria-label={t("myGrammar.delete", { title: g.title })} onClick={() => void remove(g)} style={{ color: "var(--bad)" }}>
                    <Icon name="trash" size="s" />
                  </button>
                </div>
              </article>
            ))}</ResponsiveList>
          </div>
        </section>
      )}

      <Drawer
        open={openId !== null}
        onClose={() => setOpenId(null)}
        title={opened ? <span className={cx(isLatin(opened.title) && "lat ltr")}>{opened.title}</span> : t("myGrammar.lesson")}
        sub={t("myGrammar.title")}
        footer={
          <>
            {opened?.isPublished ? (
              <Link className="btn sec min-w-0 flex-1" href={`/grammar/${opened.slug}`} target="_blank">
                <Icon name="ext" size="s" />
                {t("myGrammar.fullPage")}
              </Link>
            ) : null}
            <button type="button" className="btn pri min-w-0 flex-1" onClick={() => setOpenId(null)}>
              {t("myGrammar.close")}
            </button>
          </>
        }
      >
        {lesson.isLoading ? (
          <LoadingCards n={1} h={240} />
        ) : lesson.error ? (
          <ErrorNote text={lesson.error} onRetry={() => void lesson.refetch()} />
        ) : lesson.data ? (
          <>
            <span className="flex items-center gap-1">
              <Lvl level={lesson.data.level} />
              <span className="xs mut">{t("myGrammar.readMinutes", { count: lesson.data.readMinutes })}</span>
            </span>
            <p className="sm">{lesson.data.summary}</p>
            {html ? <div className="prose" style={{ maxWidth: "none" }} dangerouslySetInnerHTML={{ __html: html }} /> : null}
            {lesson.data.practice?.length ? <PracticeQuiz key={lesson.data.id} questions={lesson.data.practice} /> : null}
          </>
        ) : null}
      </Drawer>
    </DashShell>
  );
}
