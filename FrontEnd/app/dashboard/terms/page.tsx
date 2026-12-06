"use client";

import ResponsiveList from "@components/ui/ResponsiveList";
import { useState, type FormEvent } from "react";

import DashShell from "@components/shell/DashShell";
import { Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Pill } from "@components/ui/kit";
import { Modal } from "@components/ui/overlay";
import { DateField } from "@components/ui/DateTime";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";

type Term = { id: number; name: string; code: string; startDate: string; endDate: string; status: string };
type ClassRow = { id: number; termId: number; enrollmentCount: number };
type Form = { id?: number; name: string; code: string; startDate: string; endDate: string };

/** Open and close terms safely — closing explains every effect first. */
export default function TermsPage() {
  const { t, num, fmtDayDate } = useI18n();
  const terms = useApi<Term[]>("Terms", { id: "terms" });
  const classes = useApi<ClassRow[]>("Classes", { id: "classes-all" });
  const { run, busy } = useAction();
  const [form, setForm] = useState<Form | null>(null);
  const [closing, setClosing] = useState<Term | null>(null);

  const rows = [...(terms.data ?? [])].sort((a, b) => b.startDate.localeCompare(a.startDate));
  const stats = (id: number) => {
    const list = (classes.data ?? []).filter((c) => c.termId === id);
    return { classes: list.length, enrolled: list.reduce((n, c) => n + c.enrollmentCount, 0) };
  };

  async function save(e: FormEvent) {
    e.preventDefault();
    if (!form) return;
    if (form.endDate < form.startDate) return;
    const body = { name: form.name.trim(), code: form.code.trim(), startDate: form.startDate, endDate: form.endDate };
    const r = form.id ? await run(`Terms/${form.id}`, "PUT", body, t("terms.updated")) : await run("Terms", "POST", body, t("terms.created"));
    if (r.ok) {
      setForm(null);
      void terms.refetch();
    }
  }
  async function setOpen(term: Term, open: boolean) {
    const r = await run(`Terms/${term.id}/${open ? "open" : "close"}`, "POST", {}, open ? t("terms.opened") : t("terms.closed"));
    if (r.ok) {
      setClosing(null);
      void terms.refetch();
    }
  }

  return (
    <DashShell title={t("terms.title")}>
      <PageHead
        title={t("terms.title")}
        sub={t("terms.sub")}
        actions={
          <button type="button" className="btn pri" onClick={() => setForm({ name: "", code: "", startDate: "", endDate: "" })}>
            <Icon name="plus" size="s" />
            {t("terms.new")}
          </button>
        }
      />
      {terms.isLoading ? (
        <LoadingCards n={3} h={170} />
      ) : terms.error ? (
        <ErrorNote text={terms.error} onRetry={() => void terms.refetch()} />
      ) : rows.length === 0 ? (
        <Empty icon="flag" title={t("terms.empty")} action={<button type="button" className="btn pri" onClick={() => setForm({ name: "", code: "", startDate: "", endDate: "" })}>{t("terms.new")}</button>} />
      ) : (
        <div className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-2 desktop:grid-cols-3">
          <ResponsiveList>{rows.map((term) => {
            const open = term.status === "Open";
            const s = stats(term.id);
            return (
              <div key={term.id} className="card flex flex-col gap-4">
                <div className="flex items-center gap-3 justify-between">
                  {open ? (
                    <Pill tone="ok" dot>
                      {t("terms.open")}
                    </Pill>
                  ) : (
                    <Pill tone="out">{t("terms.closedPill")}</Pill>
                  )}
                  <span className="xs mut ltr">{term.code}</span>
                </div>
                <b className="h2">{term.name}</b>
                <span className="sm mut">
                  {t("fmt.range", { from: fmtDayDate(term.startDate), to: fmtDayDate(term.endDate) })}
                </span>
                <div className="flex items-center gap-6 sm">
                  <span>
                    <b className="tabular-nums">{num(s.classes)}</b> {t("terms.classes")}
                  </span>
                  <span>
                    <b className="tabular-nums">{num(s.enrolled)}</b> {t("terms.enrolled")}
                  </span>
                </div>
                <div className="flex items-center gap-2">
                  {open ? (
                    <button type="button" className="btn bad-o sm" onClick={() => setClosing(term)}>
                      {t("terms.close")}
                    </button>
                  ) : (
                    <button type="button" className="btn sec sm" disabled={busy} onClick={() => void setOpen(term, true)}>
                      {t("terms.reopen")}
                    </button>
                  )}
                  <button type="button" className="btn ghost sm" onClick={() => setForm({ id: term.id, name: term.name, code: term.code, startDate: term.startDate.slice(0, 10), endDate: term.endDate.slice(0, 10) })}>
                    {t("terms.edit")}
                  </button>
                </div>
              </div>
            );
          })}</ResponsiveList>
        </div>
      )}

      <Modal
        open={closing !== null}
        onClose={() => setClosing(null)}
        title={t("terms.closeTitle", { name: closing?.name ?? "" })}
        footer={
          <>
            <button type="button" className="btn sec min-w-0 flex-1" onClick={() => setClosing(null)}>
              {t("common.cancel")}
            </button>
            <button type="button" className="btn bad min-w-0 flex-1" disabled={busy} onClick={() => closing && void setOpen(closing, false)}>
              {t("terms.close")}
            </button>
          </>
        }
      >
        <ul className="flex flex-col gap-2 sm">
          {(["terms.effect1", "terms.effect2", "terms.effect3"] as MessageKey[]).map((x) => (
            <li key={x} className="flex items-start gap-2">
              <Icon name="info" size="s" />
              {t(x)}
            </li>
          ))}
        </ul>
      </Modal>

      <Modal
        open={form !== null}
        onClose={() => setForm(null)}
        title={form?.id ? t("terms.editTitle") : t("terms.new")}
        footer={
          <>
            <button type="button" className="btn ghost" onClick={() => setForm(null)}>
              {t("common.cancel")}
            </button>
            <button type="submit" form="term-form" className="btn pri" disabled={busy}>
              {t("common.save")}
            </button>
          </>
        }
      >
        {form ? (
          <form id="term-form" className="flex flex-col gap-4" onSubmit={(e) => void save(e)}>
            <div className="fgrid">
              <Field label={t("terms.name")}>
                <input className="inp" value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} placeholder={t("terms.namePh")} maxLength={100} required />
              </Field>
              <Field label={t("terms.code")}>
                <input className="inp ltr" value={form.code} onChange={(e) => setForm({ ...form, code: e.target.value.toUpperCase() })} placeholder="FALL-1405" maxLength={30} required />
              </Field>
              <Field label={t("terms.start")}>
                <DateField value={form.startDate} onChange={(v) => setForm({ ...form, startDate: v })} required />
              </Field>
              <Field label={t("terms.end")} error={form.endDate && form.startDate && form.endDate < form.startDate ? t("terms.endAfterStart") : undefined}>
                <DateField value={form.endDate} onChange={(v) => setForm({ ...form, endDate: v })} required />
              </Field>
            </div>
          </form>
        ) : null}
      </Modal>
    </DashShell>
  );
}
