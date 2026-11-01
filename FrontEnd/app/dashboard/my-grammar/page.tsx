"use client";

import Link from "next/link";
import { useMemo, useState } from "react";

import PracticeQuiz from "@/app/grammar/[slug]/PracticeQuiz";
import DashShell from "@components/shell/DashShell";
import { Chips, Empty, ErrorNote, Icon, LoadingCards, Lvl, PageHead, Pill, SearchBox, cx } from "@components/ui/kit";
import { Drawer } from "@components/ui/overlay";
import { dayDateFa, fa } from "@lib/fa";
import { renderLesson } from "@lib/grammarMd";
import { useAction, useApi } from "@lib/useApi";
import { CEFR_LEVELS } from "@models/index";
import type { GrammarLessonFull, StudentGrammar } from "@models/redesign";

const isLatin = (s: string) => /[A-Za-z]/.test(s) && !/[؀-ۿ]/.test(s);

/** "My grammar": lessons the teacher pinned in classes the student attended, to read again after class. */
export default function MyGrammarPage() {
  const { data, isLoading, error, refetch } = useApi<StudentGrammar[]>("GrammarBank", { id: "grammar-bank" });
  const { run } = useAction();
  const [q, setQ] = useState("");
  const [level, setLevel] = useState("");
  const [openId, setOpenId] = useState<number | null>(null);
  const lesson = useApi<GrammarLessonFull>(openId ? `GrammarBank/${openId}` : null, { id: `grammar-bank-${openId}` });

  const items = useMemo(() => data ?? [], [data]);
  const rows = useMemo(() => {
    const term = q.trim().toLowerCase();
    return items
      .filter((g) => !level || g.level === level)
      .filter((g) => !term || g.title.toLowerCase().includes(term) || g.summary.toLowerCase().includes(term));
  }, [items, q, level]);
  const chips = useMemo(
    () => [
      { value: "", label: "همه", count: items.length },
      ...CEFR_LEVELS.filter((l) => items.some((g) => g.level === l)).map((l) => ({ value: l as string, label: l, count: items.filter((g) => g.level === l).length })),
    ],
    [items]
  );
  const opened = items.find((g) => g.id === openId) ?? null;
  const html = useMemo(() => (lesson.data?.contentMd ? renderLesson(lesson.data.contentMd).html : ""), [lesson.data]);

  async function remove(g: StudentGrammar) {
    if (!window.confirm(`«${g.title}» از گرامر من حذف شود؟`)) return;
    const r = await run(`GrammarBank/${g.id}`, "DELETE", undefined, "درس از گرامر من حذف شد");
    if (r.ok) {
      if (openId === g.id) setOpenId(null);
      void refetch();
    }
  }

  return (
    <DashShell title="گرامر من">
      <PageHead
        title="گرامر من"
        sub="درس‌های گرامری که استاد سر کلاس سنجاق می‌کند خودکار اینجا ذخیره می‌شوند تا بعد از کلاس دوباره بخوانید و تمرین کنید."
        actions={
          <Link className="btn sec" href="/grammar">
            <Icon name="book" size="s" />
            همهٔ درس‌های گرامر
          </Link>
        }
      />
      {isLoading ? (
        <LoadingCards n={3} />
      ) : error ? (
        <ErrorNote onRetry={() => void refetch()} />
      ) : items.length === 0 ? (
        <Empty
          icon="note"
          title="هنوز درس گرامری ندارید"
          text="سر کلاس، درس‌های گرامری که استاد سنجاق می‌کند خودکار اینجا می‌آیند."
          action={
            <Link className="btn pri" href="/grammar">
              دیدن درس‌های گرامر
            </Link>
          }
        />
      ) : (
        <section className="col gap-m">
          <div className="toolbar">
            {chips.length > 2 ? <Chips<string> scroll items={chips} value={level} onChange={setLevel} label="سطح" /> : null}
            <SearchBox value={q} onChange={setQ} placeholder="جستجوی درس…" className="search" />
          </div>
          {rows.length === 0 ? <p className="sm mut">درسی با این جستجو پیدا نشد.</p> : null}
          <div className="g" style={{ ["--c" as string]: 2, ["--ct" as string]: 2, ["--cm" as string]: 1 }}>
            {rows.map((g) => (
              <article key={g.id} className="card col gap-s">
                <div className="row between gap-s">
                  <span className="row gap-xs wrap-r" style={{ minWidth: 0 }}>
                    <Lvl level={g.level} />
                    {g.sourceSessionId ? <Pill tone="teal">سر کلاس</Pill> : null}
                    {g.isPublished ? null : <Pill>یادداشت استاد</Pill>}
                  </span>
                  <span className="xs mut">{dayDateFa(g.createdAt)}</span>
                </div>
                <b className={cx("h3", isLatin(g.title) && "lat ltr")} style={{ textAlign: "start" }}>
                  {g.title}
                </b>
                <p className="sm mut clamp2">{g.summary}</p>
                <div className="row gap-s wrap-r" style={{ marginTop: "auto" }}>
                  <button type="button" className="btn pri sm" onClick={() => setOpenId(g.id)}>
                    <Icon name="book" size="s" />
                    خواندن و تمرین
                  </button>
                  <span className="xs mut">{fa(g.readMinutes)} دقیقه</span>
                  <button type="button" className="btn ghost xs ic ms-auto" aria-label={`حذف ${g.title}`} onClick={() => void remove(g)} style={{ color: "var(--bad)" }}>
                    <Icon name="trash" size="s" />
                  </button>
                </div>
              </article>
            ))}
          </div>
        </section>
      )}

      <Drawer
        open={openId !== null}
        onClose={() => setOpenId(null)}
        title={opened ? <span className={cx(isLatin(opened.title) && "lat ltr")}>{opened.title}</span> : "درس گرامر"}
        sub="گرامر من"
        footer={
          <>
            {opened?.isPublished ? (
              <Link className="btn sec grow" href={`/grammar/${opened.slug}`} target="_blank">
                <Icon name="ext" size="s" />
                صفحهٔ کامل درس
              </Link>
            ) : null}
            <button type="button" className="btn pri grow" onClick={() => setOpenId(null)}>
              بستن
            </button>
          </>
        }
      >
        {lesson.isLoading ? (
          <LoadingCards n={1} h={240} />
        ) : lesson.error ? (
          <ErrorNote onRetry={() => void lesson.refetch()} />
        ) : lesson.data ? (
          <>
            <span className="row gap-xs">
              <Lvl level={lesson.data.level} />
              <span className="xs mut">{fa(lesson.data.readMinutes)} دقیقه مطالعه</span>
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
