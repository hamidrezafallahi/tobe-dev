"use client";

import Link from "next/link";
import { useState } from "react";

import DashShell from "@components/shell/DashShell";
import FaqList from "@components/site/FaqList";
import { ListNavigation } from "@components/ui/ResponsiveList";
import { useDebouncedValue } from "@hooks/useDebouncedValue";
import DataTable from "@components/ui/DataTable";
import { Chips, Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, SearchBox, Switch } from "@components/ui/kit";
import { Drawer, Modal } from "@components/ui/overlay";
import { useI18n } from "@lib/i18n/useI18n";
import { refreshSite } from "@lib/refreshSite";
import { SITE_TAGS } from "@lib/siteTags";
import { usePagedApi } from "@lib/usePagedApi";
import { useAction } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import type { Faq, PagedList } from "@models/siteContent";
import { useAppSelector } from "@store/index";

type Filter = "all" | "pub" | "draft";
type Draft = { id: number | null; question: string; answer: string; order: string; isActive: boolean; originalActive?: boolean };
type FaqPage = PagedList<Faq> & { displayOrderIds: number[]; publishedCount: number };

const QUESTION_MAX = 500;
const ANSWER_MAX = 4000;

/** Write, publish and order the questions shown on /faq and the home page. */
export default function FaqsAdminPage() {
  const { t, num } = useI18n();
  const role = useAppSelector((s) => s.auth.role);
  const staff = hasStaffAccess(role);
  const [filter, setFilter] = useState<Filter>("all");
  const [search, setSearch] = useState("");
  const [draft, setDraft] = useState<Draft | null>(null);
  const [toDelete, setToDelete] = useState<Faq | null>(null);
  const term = useDebouncedValue(search.trim(), 300);
  const params = new URLSearchParams({ newest: "true", pageSize: "20" });
  if (filter !== "all") params.set("published", String(filter === "pub"));
  if (term) params.set("q", term);
  const list = usePagedApi<Faq, FaqPage>(staff ? `Faqs?${params}` : null, { id: "faqs-admin", keyOf: row => row.id });
  const { run, busy } = useAction();
  const meta = list.data ?? list.lastData;
  const orderIds = meta?.displayOrderIds ?? [];
  const published = meta?.publishedCount ?? 0;

  async function changed(ok: boolean) {
    if (!ok) return;
    await list.refresh();
    void refreshSite(SITE_TAGS.faqs);
  }

  async function toggle(f: Faq) {
    const r = await run("Faqs/active", "PUT", { id: f.id, isActive: !f.isActive }, f.isActive ? t("faqAdmin.toDraft") : t("faqAdmin.published"));
    await changed(r.ok);
  }

  async function move(f: Faq, delta: -1 | 1) {
    const ids = [...orderIds];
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
      ? await run("Faqs", "PUT", { id: draft.id, ...body }, t("faqAdmin.saved"))
      : await run("Faqs", "POST", { ...body, isActive: draft.isActive }, t("faqAdmin.added"));
    if (r.ok && draft.id) {
      if (draft.originalActive !== draft.isActive) await run("Faqs/active", "PUT", { id: draft.id, isActive: draft.isActive }, undefined, { silent: true });
    }
    if (r.ok) setDraft(null);
    await changed(r.ok);
  }

  async function remove() {
    if (!toDelete) return;
    const r = await run(`Faqs/${toDelete.id}`, "DELETE", undefined, t("faqAdmin.deleted"));
    if (r.ok) setToDelete(null);
    await changed(r.ok);
  }

  const invalid = !draft || !draft.question.trim() || !draft.answer.trim() || draft.question.length > QUESTION_MAX || draft.answer.length > ANSWER_MAX;

  return (
    <DashShell title={t("faqAdmin.shellTitle")}>
      <PageHead
        title={t("faqAdmin.title")}
        sub={t("faqAdmin.sub")}
        actions={
          staff ? (
            <>
              <Link className="btn ghost" href="/faq" target="_blank">
                <Icon name="ext" size="s" />
                {t("faqAdmin.viewSite")}
              </Link>
              <button type="button" className="btn pri" onClick={() => setDraft({ id: null, question: "", answer: "", order: "", isActive: true })}>
                <Icon name="plus" size="s" />
                {t("faqAdmin.new")}
              </button>
            </>
          ) : null
        }
      />
      {!staff ? (
        <Empty icon="lock" title={t("abar.staffOnlyT")} text={t("abar.staffOnlyS")} />
      ) : list.pending ? (
        <LoadingCards n={3} />
      ) : list.error ? (
        <ErrorNote text={list.error} onRetry={() => void list.refetch()} />
      ) : (
        <>
          <div className="toolbar">
            <Chips<Filter>
              items={[
                { value: "all", label: t("faqAdmin.all"), count: orderIds.length },
                { value: "pub", label: t("faqAdmin.pubPill"), count: published },
                { value: "draft", label: t("faqAdmin.draftPill"), count: orderIds.length - published },
              ]}
              value={filter}
              onChange={setFilter}
              label={t("faqAdmin.status")}
            />
            <SearchBox value={search} onChange={setSearch} placeholder={t("faqAdmin.search")} className="search" />
          </div>
          <DataTable<Faq>
            rows={list.rows} pageSize={false}
            rowKey={(f) => f.id}
            empty={
              <div className="card">
                <Empty icon="faq" title={orderIds.length ? t("faqAdmin.noneFound") : t("faqAdmin.noneYet")} text={orderIds.length ? t("faqAdmin.changeFilter") : t("faqAdmin.writeFirst")} />
              </div>
            }
            columns={[
              {
                header: t("faqAdmin.colQA"),
                cell: (f) => (
                  <div className="flex flex-col gap-1" style={{ minWidth: 0 }}>
                    <b className="sm">{f.question}</b>
                    <span className="xs mut clamp2">{f.answer}</span>
                  </div>
                ),
              },
              {
                header: t("faqAdmin.colOrder"),
                cell: (f) => {
                  const i = orderIds.indexOf(f.id);
                  return (
                    <span className="flex items-center gap-1">
                      <button type="button" className="btn ghost xs ic" aria-label={t("faqAdmin.moveUp", { q: f.question })} disabled={busy || i <= 0} onClick={() => void move(f, -1)}>
                        <Icon name="chevU" size="s" />
                      </button>
                      <b className="tabular-nums sm" style={{ minWidth: 18, textAlign: "center" }}>
                        {num(i + 1)}
                      </b>
                      <button type="button" className="btn ghost xs ic" aria-label={t("faqAdmin.moveDown", { q: f.question })} disabled={busy || i < 0 || i >= orderIds.length - 1} onClick={() => void move(f, 1)}>
                        <Icon name="chevD" size="s" />
                      </button>
                    </span>
                  );
                },
              },
              {
                header: t("faqAdmin.status"),
                cell: (f) => (
                  <span className="flex items-center gap-2" style={{ whiteSpace: "nowrap" }}>
                    <Switch on={f.isActive} onChange={() => void toggle(f)} label={t("faqAdmin.publishQ", { q: f.question })} disabled={busy} />
                    <span className="xs m6">{f.isActive ? t("faqAdmin.pubPill") : t("faqAdmin.draftPill")}</span>
                  </span>
                ),
              },
              {
                header: "",
                end: true,
                cell: (f) => (
                  <span className="flex items-center gap-1" style={{ justifyContent: "flex-end" }}>
                    <button
                      type="button"
                      className="btn sec xs"
                      onClick={() => setDraft({ id: f.id, question: f.question, answer: f.answer, order: String(f.displayOrder), isActive: f.isActive, originalActive: f.isActive })}
                    >
                      <Icon name="edit" size="s" />
                      {t("faqAdmin.edit")}
                    </button>
                    <button type="button" className="btn ghost xs ic" aria-label={t("faqAdmin.deleteQ", { q: f.question })} style={{ color: "var(--bad)" }} onClick={() => setToDelete(f)}>
                      <Icon name="trash" size="s" />
                    </button>
                  </span>
                ),
              },
            ]}
          />
          <ListNavigation page={list.page} pages={list.pages} onPage={list.goTo} busy={list.isFetching} />
        </>
      )}

      <Drawer
        open={draft !== null}
        onClose={() => setDraft(null)}
        title={draft?.id ? t("faqAdmin.editTitle") : t("faqAdmin.new")}
        sub={t("faqAdmin.title")}
        footer={
          <>
            <button type="button" className="btn sec min-w-0 flex-1" onClick={() => setDraft(null)}>
              {t("common.cancel")}
            </button>
            <button type="button" className="btn pri min-w-0 flex-1" disabled={busy || invalid} onClick={() => void save()}>
              {t("common.save")}
            </button>
          </>
        }
      >
        {draft ? (
          <>
            <Field label={t("faqAdmin.question")} hint={t("faqAdmin.chars", { count: draft.question.length, max: QUESTION_MAX })} error={draft.question.length > QUESTION_MAX ? t("faqAdmin.tooLong") : null}>
              <input className="inp" value={draft.question} maxLength={QUESTION_MAX} placeholder={t("faqAdmin.questionPlaceholder")} onChange={(e) => setDraft({ ...draft, question: e.target.value })} />
            </Field>
            <Field label={t("faqAdmin.answer")} hint={t("faqAdmin.answerHint", { count: draft.answer.length, max: ANSWER_MAX })}>
              <textarea className="inp" rows={6} value={draft.answer} maxLength={ANSWER_MAX} placeholder={t("faqAdmin.answerPlaceholder")} onChange={(e) => setDraft({ ...draft, answer: e.target.value })} />
            </Field>
            <div className="fgrid">
              <Field label={t("faqAdmin.order")} optional hint={draft.id ? t("faqAdmin.orderEdit") : t("faqAdmin.orderNew")}>
                <input className="inp ltr" inputMode="numeric" value={draft.order} onChange={(e) => setDraft({ ...draft, order: e.target.value.replace(/[^\d-]/g, "") })} />
              </Field>
              <div className="fld">
                <span className="lbl">{t("faqAdmin.status")}</span>
                <span className="flex items-center gap-2" style={{ height: 46 }}>
                  <Switch on={draft.isActive} onChange={(v) => setDraft({ ...draft, isActive: v })} label={t("faqAdmin.publishOnSite")} />
                  <span className="sm m6">{draft.isActive ? t("faqAdmin.publishedOnSite") : t("faqAdmin.draftPill")}</span>
                </span>
              </div>
            </div>
            {draft.question.trim() && draft.answer.trim() ? (
              <div className="flex flex-col gap-1">
                <span className="lbl">{t("faqAdmin.preview")}</span>
                <FaqList items={[{ id: 0, question: draft.question, answer: draft.answer }]} />
              </div>
            ) : null}
          </>
        ) : null}
      </Drawer>

      <Modal
        open={toDelete !== null}
        onClose={() => setToDelete(null)}
        title={t("faqAdmin.deleteTitle")}
        footer={
          <>
            <button type="button" className="btn sec min-w-0 flex-1" onClick={() => setToDelete(null)}>
              {t("common.cancel")}
            </button>
            <button type="button" className="btn bad min-w-0 flex-1" disabled={busy} onClick={() => void remove()}>
              {t("common.delete")}
            </button>
          </>
        }
      >
        <p className="sm">{t("faqAdmin.deleteText", { q: toDelete?.question ?? "" })}</p>
      </Modal>
    </DashShell>
  );
}
