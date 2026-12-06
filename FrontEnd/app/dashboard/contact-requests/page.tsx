"use client";

import Link from "next/link";
import { useState, type FormEvent, type MouseEvent } from "react";

import DashShell from "@components/shell/DashShell";
import { Av, Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Pill, SearchBox, Switch, Tabs } from "@components/ui/kit";
import { Drawer } from "@components/ui/overlay";
import { toLatinDigits } from "@lib/fa";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import type { ContactRequest, ContactRequestList } from "@models/siteContent";
import { apiService } from "@services/apiService";
import { useAppDispatch, useAppSelector } from "@store/index";

type Tab = "new" | "done" | "all";
type Draft = { reviewed: boolean; note: string };

const PAGE_SIZE = 20;
const NOTE_MAX = 1000;
const nameOf = (r: ContactRequest) => `${r.firstName} ${r.lastName}`.trim();

/** `?id=` opens that request (links from notifications or other screens). */
function idFromUrl(): number | null {
  if (typeof window === "undefined") return null;
  return Number(new URLSearchParams(window.location.search).get("id")) || null;
}

function listUrl(tab: Tab, query: string, page: number) {
  const p = new URLSearchParams({ page: String(page), pageSize: String(PAGE_SIZE) });
  if (tab !== "all") p.set("isReviewed", tab === "done" ? "true" : "false");
  if (query) p.set("q", query);
  return `ContactRequests?${p.toString()}`;
}

function RequestRow({ r, onOpen, onReviewed, busy }: { r: ContactRequest; onOpen: (r: ContactRequest) => void; onReviewed: (r: ContactRequest) => void; busy: boolean }) {
  const { t, ago } = useI18n();
  const stop = (e: MouseEvent) => e.stopPropagation();
  return (
    <article className="card s hov flex flex-col gap-2" style={{ cursor: "pointer" }} onClick={() => onOpen(r)}>
      <div className="flex items-center gap-2">
        <Av name={nameOf(r)} size="s" />
        <button
          type="button"
          className="b sm min-w-0 flex-1"
          style={{ textAlign: "start", minWidth: 0, overflowWrap: "anywhere" }}
          aria-label={t("creq.details", { name: nameOf(r) })}
          onClick={(e) => {
            e.stopPropagation();
            onOpen(r);
          }}
        >
          {nameOf(r)}
        </button>
        {r.isReviewed ? <Pill tone="ok">{t("creq.reviewed")}</Pill> : <Pill tone="warn" dot>{t("creq.new")}</Pill>}
        <span className="xs faint" style={{ whiteSpace: "nowrap" }}>
          {ago(r.createdAt)}
        </span>
      </div>
      <p className="sm mut clamp2" style={{ overflowWrap: "anywhere" }}>
        {r.message || <span className="faint">{t("creq.noMessage")}</span>}
      </p>
      <div className="flex items-center flex-wrap gap-2 xs mut">
        <span className="tabular-nums ltr" style={{ userSelect: "all", cursor: "text" }} onClick={stop}>
          {r.phoneNumber}
        </span>
        <a className="btn soft xs ic" href={`tel:${r.phoneNumber}`} aria-label={t("creq.call", { name: nameOf(r) })} onClick={stop}>
          <Icon name="phone" size="s" />
        </a>
        {r.preferredContactTime ? (
          <span className="flex items-center gap-1">
            <Icon name="clock" size="s" />
            {r.preferredContactTime}
          </span>
        ) : null}
        {r.address ? (
          <span className="flex items-center gap-1">
            <Icon name="pin" size="s" />
            {r.address}
          </span>
        ) : null}
        {r.adminNote ? (
          <span className="flex items-center gap-1">
            <Icon name="note" size="s" />
            {t("creq.hasNote")}
          </span>
        ) : null}
        {!r.isReviewed ? (
          <button
            type="button"
            className="btn ghost xs ms-auto"
            disabled={busy}
            onClick={(e) => {
              e.stopPropagation();
              onReviewed(r);
            }}
          >
            <Icon name="check" size="s" />
            {t("creq.reviewed")}
          </button>
        ) : null}
      </div>
    </article>
  );
}

/** Inbox of the public «تماس با ما» form: call back, note the outcome, mark reviewed. */
export default function ContactRequestsPage() {
  const { t, ago, fmtDayDate, fmtTime } = useI18n();
  const role = useAppSelector((s) => s.auth.role);
  const staff = hasStaffAccess(role);
  const dispatch = useAppDispatch();
  const [tab, setTab] = useState<Tab>("new");
  const [search, setSearch] = useState("");
  const [query, setQuery] = useState("");
  const [page, setPage] = useState(1);
  const [openId, setOpenId] = useState<number | null>(idFromUrl);
  const [form, setForm] = useState<Draft | null>(null);
  const [confirmDelete, setConfirmDelete] = useState(false);

  const list = useApi<ContactRequestList>(staff ? listUrl(tab, query, page) : null, { id: "contact-requests" });
  const counts = useApi<ContactRequestList>(staff ? "ContactRequests?pageSize=1" : null, { id: "contact-requests-counts" });
  const detail = useApi<ContactRequest>(staff && openId ? `ContactRequests/${openId}` : null, { id: `contact-request-${openId}` });
  const { run, busy } = useAction();

  const rows = list.data?.records ?? [];
  const selected = openId === null ? null : rows.find((r) => r.id === openId) ?? detail.data ?? null;
  const draft: Draft | null = form ?? (selected ? { reviewed: selected.isReviewed, note: selected.adminNote ?? "" } : null);
  const dirty = Boolean(selected && draft && (draft.reviewed !== selected.isReviewed || draft.note !== (selected.adminNote ?? "")));
  const all = counts.data?.totalCount ?? 0;
  const fresh = counts.data?.unreviewedCount ?? list.data?.unreviewedCount ?? 0;
  const pages = Math.max(1, Math.ceil((list.data?.totalCount ?? 0) / PAGE_SIZE));

  function refresh() {
    void list.refetch();
    void counts.refetch();
    if (openId) void detail.refetch();
    dispatch(apiService.util.invalidateTags([{ type: "session", id: "shell-contacts" }]));
  }
  function open(r: ContactRequest) {
    setOpenId(r.id);
    setForm(null);
    setConfirmDelete(false);
  }
  function close() {
    setOpenId(null);
    setForm(null);
    setConfirmDelete(false);
  }
  function applySearch(e: FormEvent) {
    e.preventDefault();
    setQuery(toLatinDigits(search.trim()));
    setPage(1);
  }
  async function markReviewed(r: ContactRequest) {
    const res = await run("ContactRequests", "PUT", { id: r.id, isReviewed: true }, t("creq.reviewedToast", { name: nameOf(r) }));
    if (res.ok) refresh();
  }
  async function save() {
    if (!selected || !draft) return;
    const res = await run("ContactRequests", "PUT", { id: selected.id, isReviewed: draft.reviewed, adminNote: draft.note.trim() }, t("creq.updated"));
    if (res.ok) {
      close();
      refresh();
    }
  }
  async function remove() {
    if (!selected) return;
    const res = await run(`ContactRequests/${selected.id}`, "DELETE", undefined, t("creq.deleted"));
    if (res.ok) {
      close();
      refresh();
    }
  }

  const emptyText = query
    ? t("creq.emptySearch")
    : tab === "new"
      ? t("creq.emptyNew")
      : t("creq.emptyOther");

  return (
    <DashShell title={t("creq.title")}>
      <PageHead
        title={t("creq.title")}
        sub={`${t("creq.sub")}${counts.data ? t("creq.subNew", { count: fresh }) : ""}`}
        actions={
          staff ? (
            <>
              <Link className="btn ghost" href="/contact" target="_blank">
                <Icon name="ext" size="s" />
                {t("creq.formOnSite")}
              </Link>
              <button type="button" className="btn sec" disabled={list.isFetching} onClick={refresh}>
                <Icon name="rotate" size="s" />
                {list.isFetching ? t("creq.refreshing") : t("creq.refresh")}
              </button>
            </>
          ) : null
        }
      />
      {!staff ? (
        <Empty icon="lock" title={t("abar.staffOnlyT")} text={t("abar.staffOnlyS")} />
      ) : (
        <>
          <Tabs<Tab>
            items={[
              { value: "new", label: t("creq.new"), count: fresh },
              { value: "done", label: t("creq.tabReviewed"), count: Math.max(0, all - fresh) },
              { value: "all", label: t("creq.all"), count: all },
            ]}
            value={tab}
            onChange={(v) => {
              setTab(v);
              setPage(1);
            }}
            label={t("creq.tabsLabel")}
          />
          <form className="toolbar" role="search" onSubmit={applySearch}>
            <SearchBox
              value={search}
              onChange={(v) => {
                setSearch(v);
                if (!v.trim()) {
                  setQuery("");
                  setPage(1);
                }
              }}
              placeholder={t("creq.searchPlaceholder")}
              className="search"
            />
            <button type="submit" className="btn sec">
              {t("creq.search")}
            </button>
          </form>

          {list.isLoading ? (
            <LoadingCards n={3} />
          ) : list.error ? (
            <ErrorNote text={list.error} onRetry={() => void list.refetch()} />
          ) : rows.length === 0 ? (
            <div className="card">
              <Empty icon="mail" title={t("creq.emptyT")} text={emptyText} />
            </div>
          ) : (
            <div className="flex flex-col gap-2">
              {rows.map((r) => (
                <RequestRow key={r.id} r={r} onOpen={open} onReviewed={(x) => void markReviewed(x)} busy={busy} />
              ))}
            </div>
          )}

          {list.data && list.data.totalCount > 0 ? (
            <div className="flex items-center justify-between flex-wrap gap-2">
              <span className="xs mut">
                {t("creq.count", { count: list.data.totalCount })}
                {query ? t("creq.searchFor", { query }) : ""}
              </span>
              {pages > 1 ? (
                <span className="flex items-center gap-2">
                  <button type="button" className="btn sec xs" disabled={page <= 1} onClick={() => setPage((p) => p - 1)}>
                    {t("creq.prev")}
                  </button>
                  <span className="xs mut">
                    {t("creq.pageOf", { page, pages })}
                  </span>
                  <button type="button" className="btn sec xs" disabled={page >= pages} onClick={() => setPage((p) => p + 1)}>
                    {t("creq.next")}
                  </button>
                </span>
              ) : null}
            </div>
          ) : null}
        </>
      )}

      <Drawer
        open={selected !== null}
        onClose={close}
        title={selected ? nameOf(selected) : ""}
        sub={selected ? t("creq.drawerSub", { ago: ago(selected.createdAt) }) : undefined}
        footer={
          confirmDelete ? (
            <>
              <span className="sm min-w-0 flex-1" style={{ color: "var(--bad)" }}>
                {t("creq.confirmDelete")}
              </span>
              <button type="button" className="btn sec" onClick={() => setConfirmDelete(false)} disabled={busy}>
                {t("common.cancel")}
              </button>
              <button type="button" className="btn bad" onClick={() => void remove()} disabled={busy}>
                {t("common.delete")}
              </button>
            </>
          ) : (
            <>
              <button type="button" className="btn bad-o ic" aria-label={t("creq.deleteRequest")} title={t("creq.deleteRequest")} onClick={() => setConfirmDelete(true)}>
                <Icon name="trash" size="s" />
              </button>
              {selected ? (
                <a className="btn sec min-w-0 flex-1" href={`tel:${selected.phoneNumber}`}>
                  <Icon name="phone" size="s" />
                  {t("creq.callShort")}
                </a>
              ) : null}
              <button type="button" className="btn pri min-w-0 flex-1" disabled={busy || !dirty} onClick={() => void save()}>
                {t("common.save")}
              </button>
            </>
          )
        }
      >
        {selected && draft ? (
          <>
            <dl className="kv">
              <dt>{t("creq.mobile")}</dt>
              <dd>
                <span className="tabular-nums ltr" style={{ userSelect: "all" }}>
                  {selected.phoneNumber}
                </span>
              </dd>
              {selected.email ? (
                <>
                  <dt>{t("creq.email")}</dt>
                  <dd>
                    <a className="lnk ltr" href={`mailto:${selected.email}`} style={{ overflowWrap: "anywhere" }}>
                      {selected.email}
                    </a>
                  </dd>
                </>
              ) : null}
              <dt>{t("creq.address")}</dt>
              <dd style={{ overflowWrap: "anywhere" }}>{selected.address || "—"}</dd>
              <dt>{t("creq.time")}</dt>
              <dd>{selected.preferredContactTime || "—"}</dd>
              <dt>{t("creq.created")}</dt>
              <dd>
                {fmtDayDate(selected.createdAt)} · {fmtTime(selected.createdAt)}
              </dd>
              {selected.updatedAt ? (
                <>
                  <dt>{t("creq.lastChange")}</dt>
                  <dd>
                    {fmtDayDate(selected.updatedAt)} · {fmtTime(selected.updatedAt)}
                  </dd>
                </>
              ) : null}
            </dl>
            {selected.message ? (
              <div className="flex flex-col gap-1">
                <span className="lbl">{t("creq.message")}</span>
                <div className="well sm" style={{ whiteSpace: "pre-line", overflowWrap: "anywhere" }}>
                  «{selected.message}»
                </div>
              </div>
            ) : null}
            <div className="card s flex items-center justify-between gap-4">
              <span className="flex flex-col gap-3" style={{ gap: 0 }}>
                <b className="sm">{t("creq.reviewed")}</b>
                <span className="xs mut">{t("creq.reviewedHint")}</span>
              </span>
              <Switch on={draft.reviewed} onChange={(v) => setForm({ ...draft, reviewed: v })} label={t("creq.reviewed")} />
            </div>
            <Field label={t("creq.note")} optional hint={t("creq.noteHint", { count: draft.note.length, max: NOTE_MAX })}>
              <textarea className="inp" rows={3} maxLength={NOTE_MAX} value={draft.note} onChange={(e) => setForm({ ...draft, note: e.target.value })} placeholder={t("creq.notePlaceholder")} />
            </Field>
          </>
        ) : openId !== null && detail.isLoading ? (
          <LoadingCards n={2} h={80} />
        ) : null}
      </Drawer>
    </DashShell>
  );
}
