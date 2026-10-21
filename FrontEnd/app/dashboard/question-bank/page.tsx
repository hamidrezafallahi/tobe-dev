"use client";

import { useMemo, useState, type FormEvent } from "react";

import QuestionEditor, { emptyMcq, questionBody, questionError, type DraftQuestion } from "@components/learn/QuestionEditor";
import DashShell from "@components/shell/DashShell";
import { Chips, Empty, ErrorNote, Field, Icon, LoadingCards, Lvl, PageHead, SearchBox, cx } from "@components/ui/kit";
import { Drawer } from "@components/ui/overlay";
import { fa } from "@lib/fa";
import { useAction, useApi } from "@lib/useApi";
import { CEFR_LEVELS, isTrueFalseType, type QuestionBankItem } from "@models/index";
import { useAppSelector } from "@store/index";

type Edit = { id?: number; level: string; q: DraftQuestion };
const isLatin = (s: string) => /[A-Za-z]/.test(s) && !/[؀-ۿ]/.test(s);

/** Shared, CEFR-tagged questions reused by class quizzes. */
export default function QuestionBankPage() {
  const user = useAppSelector((s) => s.auth.user);
  const role = useAppSelector((s) => s.auth.role);
  const staff = role === "Director" || role === "Staff" || role === "Developer";
  const { data, isLoading, error, refetch } = useApi<Array<QuestionBankItem & { usageCount?: number }>>("QuestionBank", { id: "bank-all" });
  const { run, busy } = useAction();
  const [level, setLevel] = useState("all");
  const [q, setQ] = useState("");
  const [edit, setEdit] = useState<Edit | null>(null);
  const [err, setErr] = useState("");

  const items = data ?? [];
  const counts = useMemo(() => items.reduce<Record<string, number>>((m, i) => ({ ...m, [i.levelCode]: (m[i.levelCode] ?? 0) + 1 }), {}), [items]);
  const levels = CEFR_LEVELS.filter((l) => counts[l]);
  const rows = items.filter((i) => (level === "all" || i.levelCode === level) && (!q.trim() || i.prompt.toLowerCase().includes(q.trim().toLowerCase())));

  async function save(e: FormEvent) {
    e.preventDefault();
    if (!edit) return;
    const message = questionError(edit.q);
    if (message) return setErr(message);
    const body = { ...questionBody(edit.q), levelCode: edit.level };
    const r = edit.id ? await run(`QuestionBank/${edit.id}`, "PUT", body, "سؤال به‌روز شد") : await run("QuestionBank", "POST", body, "سؤال به بانک اضافه شد");
    if (r.ok) {
      setEdit(null);
      setErr("");
      void refetch();
    }
  }
  async function remove() {
    if (!edit?.id || !window.confirm("این سؤال از بانک حذف شود؟ آزمون‌هایی که قبلاً از آن استفاده کرده‌اند تغییری نمی‌کنند.")) return;
    const r = await run(`QuestionBank/${edit.id}`, "DELETE", undefined, "سؤال حذف شد");
    if (r.ok) {
      setEdit(null);
      void refetch();
    }
  }
  const open = (i: QuestionBankItem) =>
    setEdit({
      id: i.id,
      level: i.levelCode,
      q: { type: isTrueFalseType(i.type) ? 1 : 0, prompt: i.prompt, choices: i.choices.map((c) => ({ text: c.text, isCorrect: c.isCorrect })) },
    });
  const canEdit = (i: QuestionBankItem) => staff || Number(user?.id) === i.createdByUserId;

  return (
    <DashShell title="بانک سؤال">
      <PageHead
        title="بانک سؤال"
        sub="سؤال‌های مشترک آموزشگاه برای آزمون‌های کلاس"
        actions={
          <button type="button" className="btn pri" onClick={() => { setErr(""); setEdit({ level: level === "all" ? "B1" : level, q: emptyMcq() }); }}>
            <Icon name="plus" size="s" />
            سؤال تازه
          </button>
        }
      />
      {isLoading ? (
        <LoadingCards n={3} h={110} />
      ) : error ? (
        <ErrorNote onRetry={() => void refetch()} />
      ) : (
        <>
          <div className="toolbar">
            <SearchBox value={q} onChange={setQ} placeholder="جستجو در صورت سؤال" className="search" />
            <Chips<string> items={[{ value: "all", label: "همه", count: items.length }, ...levels.map((l) => ({ value: l, label: l, count: counts[l] }))]} value={level} onChange={setLevel} scroll label="سطح" />
          </div>
          {rows.length === 0 ? (
            <Empty icon="layers" title={items.length ? "سؤالی با این فیلتر نیست" : "بانک سؤال خالی است"} text="سؤال‌های چندگزینه‌ای و درست/نادرست را با سطح CEFR ذخیره کنید تا در آزمون‌های همه کلاس‌ها استفاده شوند." />
          ) : (
            <div className="col gap-s">
              {rows.map((i) => (
                <div key={i.id} className="card s row top gap-m wrap-r">
                  <div className="col gap-s grow" style={{ minWidth: 240 }}>
                    <span className="row gap-s">
                      <Lvl level={i.levelCode} />
                      <span className="xs mut">
                        {isTrueFalseType(i.type) ? "درست / نادرست" : "چندگزینه‌ای"} · {i.usageCount ? `در ${fa(i.usageCount)} آزمون` : "هنوز استفاده نشده"}
                      </span>
                    </span>
                    <p className={cx(isLatin(i.prompt) && "lat ltr")} style={{ textAlign: isLatin(i.prompt) ? "left" : "start" }}>
                      {i.prompt}
                    </p>
                    <div className="row wrap-r gap-xs">
                      {i.choices.map((c) => (
                        <span key={c.id} className={cx("pill", c.isCorrect ? "ok" : "out")}>
                          {c.isCorrect ? <Icon name="check" size="s" /> : null}
                          <span className={cx(isLatin(c.text) && "lat")}>{c.text}</span>
                        </span>
                      ))}
                    </div>
                  </div>
                  {canEdit(i) ? (
                    <button type="button" className="btn ghost sm" onClick={() => { setErr(""); open(i); }}>
                      <Icon name="edit" size="s" />
                      ویرایش
                    </button>
                  ) : null}
                </div>
              ))}
            </div>
          )}
        </>
      )}

      <Drawer
        open={edit !== null}
        onClose={() => setEdit(null)}
        title={edit?.id ? "ویرایش سؤال" : "سؤال تازه"}
        footer={
          <>
            {edit?.id ? (
              <button type="button" className="btn bad-o" disabled={busy} onClick={() => void remove()}>
                حذف
              </button>
            ) : null}
            <button type="submit" form="bank-form" className="btn pri grow" disabled={busy}>
              ذخیره
            </button>
          </>
        }
      >
        {edit ? (
          <form id="bank-form" className="col gap-m" onSubmit={(e) => void save(e)}>
            <Field label="سطح">
              <select className="inp" value={edit.level} onChange={(e) => setEdit({ ...edit, level: e.target.value })}>
                {CEFR_LEVELS.map((l) => (
                  <option key={l} value={l}>
                    {l}
                  </option>
                ))}
              </select>
            </Field>
            <QuestionEditor value={edit.q} onChange={(qq) => setEdit({ ...edit, q: qq })} />
            {err ? <span className="errmsg">{err}</span> : null}
            {edit.id ? <p className="xs mut">آزمون‌هایی که قبلاً این سؤال را برداشته‌اند نسخهٔ خودشان را نگه می‌دارند.</p> : null}
          </form>
        ) : null}
      </Drawer>
    </DashShell>
  );
}
