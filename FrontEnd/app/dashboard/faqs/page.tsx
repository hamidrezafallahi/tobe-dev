"use client";

import Link from "next/link";
import { useMemo, useState } from "react";

import DashShell from "@components/shell/DashShell";
import FaqList from "@components/site/FaqList";
import DataTable from "@components/ui/DataTable";
import { Chips, Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, SearchBox, Switch } from "@components/ui/kit";
import { Drawer, Modal } from "@components/ui/overlay";
import { fa } from "@lib/fa";
import { refreshSite } from "@lib/refreshSite";
import { SITE_TAGS } from "@lib/siteTags";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import type { Faq, PagedList } from "@models/siteContent";
import { useAppSelector } from "@store/index";

type Filter = "all" | "pub" | "draft";
type Draft = { id: number | null; question: string; answer: string; order: string; isActive: boolean };

const QUESTION_MAX = 500;
const ANSWER_MAX = 4000;

/** Write, publish and order the questions shown on /faq and the home page. */
export default function FaqsAdminPage() {
  const role = useAppSelector((s) => s.auth.role);
  const staff = hasStaffAccess(role);
  const [filter, setFilter] = useState<Filter>("all");
  const [search, setSearch] = useState("");
  const [draft, setDraft] = useState<Draft | null>(null);
  const [toDelete, setToDelete] = useState<Faq | null>(null);
  const list = useApi<PagedList<Faq>>(staff ? "Faqs?pageSize=200" : null, { id: "faqs-admin" });
  const { run, busy } = useAction();

  const all = useMemo(() => list.data?.records ?? [], [list.data]);
  const published = all.filter((f) => f.isActive).length;
  const shown = all.filter((f) => {
    if (filter === "pub" && !f.isActive) return false;
    if (filter === "draft" && f.isActive) return false;
    const q = search.trim();
    return !q || f.question.includes(q) || f.answer.includes(q);
  });

  async function changed(ok: boolean) {
    if (!ok) return;
    await list.refetch();
    void refreshSite(SITE_TAGS.faqs);
  }

  async function toggle(f: Faq) {
    const r = await run("Faqs/active", "PUT", { id: f.id, isActive: !f.isActive }, f.isActive ? "پرسش به پیش‌نویس برگشت" : "پرسش در سایت منتشر شد");
    await changed(r.ok);
  }

  async function move(f: Faq, delta: -1 | 1) {
    const ids = all.map((x) => x.id);
    const i = ids.indexOf(f.id);
    const j = i + delta;
    if (i < 0 || j < 0 || j >= ids.length) return;
    [ids[i], ids[j]] = [ids[j], ids[i]];
    const r = await run("Faqs/order", "PUT", { ids });
    await changed(r.ok);
  }

  async function save() {
    if (!draft) return;
    const order = draft.order.trim() ? Number(draft.order) : null;
    const body = { question: draft.question.trim(), answer: draft.answer.trim(), displayOrder: Number.isFinite(order) ? order : null };
    const r = draft.id
      ? await run("Faqs", "PUT", { id: draft.id, ...body }, "پرسش ذخیره شد")
      : await run("Faqs", "POST", { ...body, isActive: draft.isActive }, "پرسش تازه اضافه شد");
    if (r.ok && draft.id) {
      const current = all.find((f) => f.id === draft.id);
      if (current && current.isActive !== draft.isActive) await run("Faqs/active", "PUT", { id: draft.id, isActive: draft.isActive }, undefined, { silent: true });
    }
    if (r.ok) setDraft(null);
    await changed(r.ok);
  }

  async function remove() {
    if (!toDelete) return;
    const r = await run(`Faqs/${toDelete.id}`, "DELETE", undefined, "پرسش حذف شد");
    if (r.ok) setToDelete(null);
    await changed(r.ok);
  }

  const invalid = !draft || !draft.question.trim() || !draft.answer.trim() || draft.question.length > QUESTION_MAX || draft.answer.length > ANSWER_MAX;

  return (
    <DashShell title="پرسش‌ها">
      <PageHead
        title="پرسش‌های پرتکرار"
        sub="فقط پرسش‌های منتشرشده در صفحهٔ «پرسش‌های پرتکرار» و صفحهٔ اصلی دیده می‌شوند."
        actions={
          staff ? (
            <>
              <Link className="btn ghost" href="/faq" target="_blank">
                <Icon name="ext" size="s" />
                دیدن در سایت
              </Link>
              <button type="button" className="btn pri" onClick={() => setDraft({ id: null, question: "", answer: "", order: "", isActive: true })}>
                <Icon name="plus" size="s" />
                پرسش تازه
              </button>
            </>
          ) : null
        }
      />
      {!staff ? (
        <Empty icon="lock" title="این بخش برای پذیرش و مدیر است" text="این صفحه فقط برای مدیر و کارمندان مؤسسه است." />
      ) : list.isLoading ? (
        <LoadingCards n={3} />
      ) : list.error ? (
        <ErrorNote text="دریافت پرسش‌ها ممکن نشد." onRetry={() => void list.refetch()} />
      ) : (
        <>
          <div className="toolbar">
            <Chips<Filter>
              items={[
                { value: "all", label: "همه", count: all.length },
                { value: "pub", label: "منتشرشده", count: published },
                { value: "draft", label: "پیش‌نویس", count: all.length - published },
              ]}
              value={filter}
              onChange={setFilter}
              label="وضعیت"
            />
            <SearchBox value={search} onChange={setSearch} placeholder="جستجو در پرسش و پاسخ" className="search" />
          </div>
          <DataTable<Faq>
            rows={shown}
            rowKey={(f) => f.id}
            empty={
              <div className="card">
                <Empty icon="faq" title={all.length ? "موردی پیدا نشد" : "هنوز پرسشی ندارید"} text={all.length ? "فیلتر یا جستجو را تغییر دهید." : "با «پرسش تازه» اولین پرسش را بنویسید."} />
              </div>
            }
            columns={[
              {
                header: "پرسش و پاسخ",
                cell: (f) => (
                  <div className="col gap-xs" style={{ minWidth: 0 }}>
                    <b className="sm">{f.question}</b>
                    <span className="xs mut clamp2">{f.answer}</span>
                  </div>
                ),
              },
              {
                header: "ترتیب",
                cell: (f) => {
                  const i = all.findIndex((x) => x.id === f.id);
                  return (
                    <span className="row gap-xs">
                      <button type="button" className="btn ghost xs ic" aria-label={`بالاتر بردن «${f.question}»`} disabled={busy || i <= 0} onClick={() => void move(f, -1)}>
                        <Icon name="chevU" size="s" />
                      </button>
                      <b className="num sm" style={{ minWidth: 18, textAlign: "center" }}>
                        {fa(i + 1)}
                      </b>
                      <button type="button" className="btn ghost xs ic" aria-label={`پایین‌تر بردن «${f.question}»`} disabled={busy || i < 0 || i >= all.length - 1} onClick={() => void move(f, 1)}>
                        <Icon name="chevD" size="s" />
                      </button>
                    </span>
                  );
                },
              },
              {
                header: "وضعیت",
                cell: (f) => (
                  <span className="row gap-s" style={{ whiteSpace: "nowrap" }}>
                    <Switch on={f.isActive} onChange={() => void toggle(f)} label={`انتشار «${f.question}»`} disabled={busy} />
                    <span className="xs m6">{f.isActive ? "منتشرشده" : "پیش‌نویس"}</span>
                  </span>
                ),
              },
              {
                header: "",
                end: true,
                cell: (f) => (
                  <span className="row gap-xs" style={{ justifyContent: "flex-end" }}>
                    <button
                      type="button"
                      className="btn sec xs"
                      onClick={() => setDraft({ id: f.id, question: f.question, answer: f.answer, order: String(f.displayOrder), isActive: f.isActive })}
                    >
                      <Icon name="edit" size="s" />
                      ویرایش
                    </button>
                    <button type="button" className="btn ghost xs ic" aria-label={`حذف «${f.question}»`} style={{ color: "var(--bad)" }} onClick={() => setToDelete(f)}>
                      <Icon name="trash" size="s" />
                    </button>
                  </span>
                ),
              },
            ]}
          />
        </>
      )}

      <Drawer
        open={draft !== null}
        onClose={() => setDraft(null)}
        title={draft?.id ? "ویرایش پرسش" : "پرسش تازه"}
        sub="پرسش‌های پرتکرار"
        footer={
          <>
            <button type="button" className="btn sec grow" onClick={() => setDraft(null)}>
              انصراف
            </button>
            <button type="button" className="btn pri grow" disabled={busy || invalid} onClick={() => void save()}>
              ذخیره
            </button>
          </>
        }
      >
        {draft ? (
          <>
            <Field label="پرسش" hint={`${fa(draft.question.length)} از ${fa(QUESTION_MAX)} نویسه`} error={draft.question.length > QUESTION_MAX ? "پرسش بیش از حد طولانی است." : null}>
              <input className="inp" value={draft.question} maxLength={QUESTION_MAX} placeholder="مثلاً کلاس‌ها حضوری است یا آنلاین؟" onChange={(e) => setDraft({ ...draft, question: e.target.value })} />
            </Field>
            <Field label="پاسخ" hint={`${fa(draft.answer.length)} از ${fa(ANSWER_MAX)} نویسه · خط‌های جدید در سایت حفظ می‌شوند.`}>
              <textarea className="inp" rows={6} value={draft.answer} maxLength={ANSWER_MAX} placeholder="پاسخ کامل و کوتاه" onChange={(e) => setDraft({ ...draft, answer: e.target.value })} />
            </Field>
            <div className="fgrid">
              <Field label="ترتیب نمایش" optional hint={draft.id ? "عدد کوچک‌تر بالاتر می‌آید." : "خالی بماند، به انتهای فهرست می‌رود."}>
                <input className="inp ltr" inputMode="numeric" value={draft.order} onChange={(e) => setDraft({ ...draft, order: e.target.value.replace(/[^\d-]/g, "") })} />
              </Field>
              <div className="fld">
                <span className="lbl">وضعیت</span>
                <span className="row gap-s" style={{ height: 46 }}>
                  <Switch on={draft.isActive} onChange={(v) => setDraft({ ...draft, isActive: v })} label="انتشار در سایت" />
                  <span className="sm m6">{draft.isActive ? "منتشرشده در سایت" : "پیش‌نویس"}</span>
                </span>
              </div>
            </div>
            {draft.question.trim() && draft.answer.trim() ? (
              <div className="col gap-xs">
                <span className="lbl">پیش‌نمایش در سایت</span>
                <FaqList items={[{ id: 0, question: draft.question, answer: draft.answer }]} />
              </div>
            ) : null}
          </>
        ) : null}
      </Drawer>

      <Modal
        open={toDelete !== null}
        onClose={() => setToDelete(null)}
        title="حذف پرسش"
        footer={
          <>
            <button type="button" className="btn sec grow" onClick={() => setToDelete(null)}>
              انصراف
            </button>
            <button type="button" className="btn bad grow" disabled={busy} onClick={() => void remove()}>
              حذف
            </button>
          </>
        }
      >
        <p className="sm">«{toDelete?.question}» از فهرست و سایت حذف می‌شود.</p>
      </Modal>
    </DashShell>
  );
}
