"use client";

import { useState, type FormEvent } from "react";

import DashShell from "@components/shell/DashShell";
import { Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Pill } from "@components/ui/kit";
import { Modal } from "@components/ui/overlay";
import { dayDateFa, fa } from "@lib/fa";
import { useAction, useApi } from "@lib/useApi";

type Term = { id: number; name: string; code: string; startDate: string; endDate: string; status: string };
type ClassRow = { id: number; termId: number; enrollmentCount: number };
type Form = { id?: number; name: string; code: string; startDate: string; endDate: string };

/** Open and close terms safely — closing explains every effect first. */
export default function TermsPage() {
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
    const r = form.id ? await run(`Terms/${form.id}`, "PUT", body, "ترم به‌روز شد") : await run("Terms", "POST", body, "ترم ساخته شد");
    if (r.ok) {
      setForm(null);
      void terms.refetch();
    }
  }
  async function setOpen(t: Term, open: boolean) {
    const r = await run(`Terms/${t.id}/${open ? "open" : "close"}`, "POST", {}, open ? "ترم باز شد" : "ترم بسته شد");
    if (r.ok) {
      setClosing(null);
      void terms.refetch();
    }
  }

  return (
    <DashShell title="ترم‌ها">
      <PageHead
        title="ترم‌ها"
        sub="ثبت‌نام و انتقال فقط در ترم باز ممکن است."
        actions={
          <button type="button" className="btn pri" onClick={() => setForm({ name: "", code: "", startDate: "", endDate: "" })}>
            <Icon name="plus" size="s" />
            ترم تازه
          </button>
        }
      />
      {terms.isLoading ? (
        <LoadingCards n={3} h={170} />
      ) : terms.error ? (
        <ErrorNote onRetry={() => void terms.refetch()} />
      ) : rows.length === 0 ? (
        <Empty icon="flag" title="هنوز ترمی نساخته‌اید" action={<button type="button" className="btn pri" onClick={() => setForm({ name: "", code: "", startDate: "", endDate: "" })}>ترم تازه</button>} />
      ) : (
        <div className="g" style={{ ["--c" as string]: 3, ["--ct" as string]: 2, ["--cm" as string]: 1 }}>
          {rows.map((t) => {
            const open = t.status === "Open";
            const s = stats(t.id);
            return (
              <div key={t.id} className="card col gap-m">
                <div className="row between">
                  {open ? (
                    <Pill tone="ok" dot>
                      باز
                    </Pill>
                  ) : (
                    <Pill tone="out">بسته</Pill>
                  )}
                  <span className="xs mut ltr">{t.code}</span>
                </div>
                <b className="h2">{t.name}</b>
                <span className="sm mut">
                  {dayDateFa(t.startDate)} تا {dayDateFa(t.endDate)}
                </span>
                <div className="row gap-l sm">
                  <span>
                    <b className="num">{fa(s.classes)}</b> کلاس
                  </span>
                  <span>
                    <b className="num">{fa(s.enrolled)}</b> ثبت‌نام فعال
                  </span>
                </div>
                <div className="row gap-s">
                  {open ? (
                    <button type="button" className="btn bad-o sm" onClick={() => setClosing(t)}>
                      بستن ترم
                    </button>
                  ) : (
                    <button type="button" className="btn sec sm" disabled={busy} onClick={() => void setOpen(t, true)}>
                      بازگشایی
                    </button>
                  )}
                  <button type="button" className="btn ghost sm" onClick={() => setForm({ id: t.id, name: t.name, code: t.code, startDate: t.startDate.slice(0, 10), endDate: t.endDate.slice(0, 10) })}>
                    ویرایش
                  </button>
                </div>
              </div>
            );
          })}
        </div>
      )}

      <Modal
        open={closing !== null}
        onClose={() => setClosing(null)}
        title={`بستن ترم ${closing?.name ?? ""}؟`}
        footer={
          <>
            <button type="button" className="btn sec grow" onClick={() => setClosing(null)}>
              انصراف
            </button>
            <button type="button" className="btn bad grow" disabled={busy} onClick={() => closing && void setOpen(closing, false)}>
              بستن ترم
            </button>
          </>
        }
      >
        <ul className="col gap-s sm">
          {["ثبت‌نام تازه، انتقال و لیست انتظار برای کلاس‌های این ترم متوقف می‌شود.", "کلاس‌های این ترم از سایت عمومی برداشته می‌شوند.", "هیچ داده‌ای پاک نمی‌شود و می‌توانید ترم را دوباره باز کنید."].map((x) => (
            <li key={x} className="row top gap-s">
              <Icon name="info" size="s" />
              {x}
            </li>
          ))}
        </ul>
      </Modal>

      <Modal
        open={form !== null}
        onClose={() => setForm(null)}
        title={form?.id ? "ویرایش ترم" : "ترم تازه"}
        footer={
          <>
            <button type="button" className="btn ghost" onClick={() => setForm(null)}>
              انصراف
            </button>
            <button type="submit" form="term-form" className="btn pri" disabled={busy}>
              ذخیره
            </button>
          </>
        }
      >
        {form ? (
          <form id="term-form" className="col gap-m" onSubmit={(e) => void save(e)}>
            <div className="fgrid">
              <Field label="نام">
                <input className="inp" value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} placeholder="پاییز ۱۴۰۵" maxLength={100} required />
              </Field>
              <Field label="کد">
                <input className="inp ltr" value={form.code} onChange={(e) => setForm({ ...form, code: e.target.value.toUpperCase() })} placeholder="FALL-1405" maxLength={30} required />
              </Field>
              <Field label="شروع">
                <input className="inp ltr" type="date" value={form.startDate} onChange={(e) => setForm({ ...form, startDate: e.target.value })} required />
              </Field>
              <Field label="پایان" error={form.endDate && form.startDate && form.endDate < form.startDate ? "پایان باید بعد از شروع باشد" : undefined}>
                <input className="inp ltr" type="date" value={form.endDate} onChange={(e) => setForm({ ...form, endDate: e.target.value })} required />
              </Field>
            </div>
          </form>
        ) : null}
      </Modal>
    </DashShell>
  );
}
