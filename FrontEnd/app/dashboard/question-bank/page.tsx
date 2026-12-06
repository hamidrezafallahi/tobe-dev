"use client";

import ResponsiveList from "@components/ui/ResponsiveList";
import { useMemo, useState, type FormEvent } from "react";

import QuestionEditor, { emptyMcq, questionBody, questionErrorKey, type DraftQuestion } from "@components/learn/QuestionEditor";
import DashShell from "@components/shell/DashShell";
import { Chips, Empty, ErrorNote, Field, Icon, LoadingCards, Lvl, PageHead, SearchBox, cx } from "@components/ui/kit";
import { Drawer } from "@components/ui/overlay";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import { CEFR_LEVELS, isTrueFalseType, type QuestionBankItem } from "@models/index";
import { useAppSelector } from "@store/index";

type Edit = { id?: number; level: string; q: DraftQuestion };
const isLatin = (s: string) => /[A-Za-z]/.test(s) && !/[؀-ۿ]/.test(s);

/** Shared, CEFR-tagged questions reused by class quizzes. */
export default function QuestionBankPage() {
  const { t } = useI18n();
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
    const message = questionErrorKey(edit.q);
    if (message) return setErr(t(message));
    const body = { ...questionBody(edit.q), levelCode: edit.level };
    const r = edit.id ? await run(`QuestionBank/${edit.id}`, "PUT", body, t("qbank.updated")) : await run("QuestionBank", "POST", body, t("qbank.added"));
    if (r.ok) {
      setEdit(null);
      setErr("");
      void refetch();
    }
  }
  async function remove() {
    if (!edit?.id || !window.confirm(t("qbank.confirmDelete"))) return;
    const r = await run(`QuestionBank/${edit.id}`, "DELETE", undefined, t("qbank.deleted"));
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
    <DashShell title={t("qbank.title")}>
      <PageHead
        title={t("qbank.title")}
        sub={t("qbank.sub")}
        actions={
          <button type="button" className="btn pri" onClick={() => { setErr(""); setEdit({ level: level === "all" ? "B1" : level, q: emptyMcq() }); }}>
            <Icon name="plus" size="s" />
            {t("qbank.new")}
          </button>
        }
      />
      {isLoading ? (
        <LoadingCards n={3} h={110} />
      ) : error ? (
        <ErrorNote text={error} onRetry={() => void refetch()} />
      ) : (
        <>
          <div className="toolbar">
            <SearchBox value={q} onChange={setQ} placeholder={t("qbank.search")} className="search" />
            <Chips<string> items={[{ value: "all", label: t("qbank.all"), count: items.length }, ...levels.map((l) => ({ value: l, label: l, count: counts[l] }))]} value={level} onChange={setLevel} scroll label={t("qbank.level")} />
          </div>
          {rows.length === 0 ? (
            <Empty icon="layers" title={items.length ? t("qbank.noneFilter") : t("qbank.emptyT")} text={t("qbank.emptyS")} />
          ) : (
            <div className="flex flex-col gap-2">
              <ResponsiveList resetKey={JSON.stringify([level,q])}>{rows.map((i) => (
                <div key={i.id} className="card s flex items-start gap-4 flex-wrap">
                  <div className="flex flex-col gap-2 min-w-0 flex-1" style={{ minWidth: 240 }}>
                    <span className="flex items-center gap-2">
                      <Lvl level={i.levelCode} />
                      <span className="xs mut">
                        {isTrueFalseType(i.type) ? t("qedit.tf") : t("qedit.mcq")} · {i.usageCount ? t("qbank.usedIn", { count: i.usageCount }) : t("qbank.unused")}
                      </span>
                    </span>
                    <p className={cx(isLatin(i.prompt) && "lat ltr")} style={{ textAlign: isLatin(i.prompt) ? "left" : "start" }}>
                      {i.prompt}
                    </p>
                    <div className="flex items-center flex-wrap gap-1">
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
                      {t("qbank.edit")}
                    </button>
                  ) : null}
                </div>
              ))}</ResponsiveList>
            </div>
          )}
        </>
      )}

      <Drawer
        open={edit !== null}
        onClose={() => setEdit(null)}
        title={edit?.id ? t("qbank.editTitle") : t("qbank.new")}
        footer={
          <>
            {edit?.id ? (
              <button type="button" className="btn bad-o" disabled={busy} onClick={() => void remove()}>
                {t("common.delete")}
              </button>
            ) : null}
            <button type="submit" form="bank-form" className="btn pri min-w-0 flex-1" disabled={busy}>
              {t("common.save")}
            </button>
          </>
        }
      >
        {edit ? (
          <form id="bank-form" className="flex flex-col gap-4" onSubmit={(e) => void save(e)}>
            <Field label={t("qbank.level")}>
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
            {edit.id ? <p className="xs mut">{t("qbank.keepCopy")}</p> : null}
          </form>
        ) : null}
      </Drawer>
    </DashShell>
  );
}
