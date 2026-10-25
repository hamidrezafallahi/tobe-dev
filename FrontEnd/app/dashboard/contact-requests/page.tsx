"use client";

import Link from "next/link";
import { useState, type FormEvent, type MouseEvent } from "react";

import DashShell from "@components/shell/DashShell";
import { Av, Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Pill, SearchBox, Switch, Tabs } from "@components/ui/kit";
import { Drawer } from "@components/ui/overlay";
import { agoFa, dayDateFa, fa, timeFa, toLatinDigits } from "@lib/fa";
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
  const stop = (e: MouseEvent) => e.stopPropagation();
  return (
    <article className="card s hov col gap-s" style={{ cursor: "pointer" }} onClick={() => onOpen(r)}>
      <div className="row gap-s">
        <Av name={nameOf(r)} size="s" />
        <button
          type="button"
          className="b sm grow"
          style={{ textAlign: "start", minWidth: 0, overflowWrap: "anywhere" }}
          aria-label={`${nameOf(r)}، جزئیات درخواست`}
          onClick={(e) => {
            e.stopPropagation();
            onOpen(r);
          }}
        >
          {nameOf(r)}
        </button>
        {r.isReviewed ? <Pill tone="ok">بررسی شد</Pill> : <Pill tone="warn" dot>جدید</Pill>}
        <span className="xs faint" style={{ whiteSpace: "nowrap" }}>
          {agoFa(r.createdAt)}
        </span>
      </div>
      <p className="sm mut clamp2" style={{ overflowWrap: "anywhere" }}>
        {r.message || <span className="faint">بدون پیام · فقط درخواست تماس</span>}
      </p>
      <div className="row wrap-r gap-s xs mut">
        <span className="num ltr" style={{ userSelect: "all", cursor: "text" }} onClick={stop}>
          {r.phoneNumber}
        </span>
        <a className="btn soft xs ic" href={`tel:${r.phoneNumber}`} aria-label={`تماس با ${nameOf(r)}`} onClick={stop}>
          <Icon name="phone" size="s" />
        </a>
        {r.preferredContactTime ? (
          <span className="row gap-xs">
            <Icon name="clock" size="s" />
            {r.preferredContactTime}
          </span>
        ) : null}
        {r.address ? (
          <span className="row gap-xs">
            <Icon name="pin" size="s" />
            {r.address}
          </span>
        ) : null}
        {r.adminNote ? (
          <span className="row gap-xs">
            <Icon name="note" size="s" />
            یادداشت دارد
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
            بررسی شد
          </button>
        ) : null}
      </div>
    </article>
  );
}

/** Inbox of the public «تماس با ما» form: call back, note the outcome, mark reviewed. */
export default function ContactRequestsPage() {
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
    const res = await run("ContactRequests", "PUT", { id: r.id, isReviewed: true }, `درخواست ${nameOf(r)} بررسی شد`);
    if (res.ok) refresh();
  }
  async function save() {
    if (!selected || !draft) return;
    const res = await run("ContactRequests", "PUT", { id: selected.id, isReviewed: draft.reviewed, adminNote: draft.note.trim() }, "درخواست به‌روز شد");
    if (res.ok) {
      close();
      refresh();
    }
  }
  async function remove() {
    if (!selected) return;
    const res = await run(`ContactRequests/${selected.id}`, "DELETE", undefined, "درخواست حذف شد");
    if (res.ok) {
      close();
      refresh();
    }
  }

  const emptyText = query
    ? "عبارت دیگری را جستجو کنید یا جستجو را پاک کنید."
    : tab === "new"
      ? "پیام بررسی‌نشده‌ای نیست. پیام‌های تازهٔ فرم «تماس با ما» اینجا می‌آیند."
      : "موردی نیست.";

  return (
    <DashShell title="درخواست‌های تماس">
      <PageHead
        title="درخواست‌های تماس"
        sub={`پیام‌های فرم «تماس با ما» · جدیدترین‌ها اول${counts.data ? ` · ${fa(fresh)} پیام جدید` : ""}`}
        actions={
          staff ? (
            <>
              <Link className="btn ghost" href="/contact" target="_blank">
                <Icon name="ext" size="s" />
                فرم در سایت
              </Link>
              <button type="button" className="btn sec" disabled={list.isFetching} onClick={refresh}>
                <Icon name="rotate" size="s" />
                {list.isFetching ? "در حال به‌روزرسانی…" : "به‌روزرسانی"}
              </button>
            </>
          ) : null
        }
      />
      {!staff ? (
        <Empty icon="lock" title="این بخش برای پذیرش و مدیر است" text="این صفحه فقط برای مدیر و کارمندان مؤسسه است." />
      ) : (
        <>
          <Tabs<Tab>
            items={[
              { value: "new", label: "جدید", count: fresh },
              { value: "done", label: "بررسی‌شده", count: Math.max(0, all - fresh) },
              { value: "all", label: "همه", count: all },
            ]}
            value={tab}
            onChange={(v) => {
              setTab(v);
              setPage(1);
            }}
            label="وضعیت درخواست"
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
              placeholder="نام، موبایل یا ایمیل"
              className="search"
            />
            <button type="submit" className="btn sec">
              جستجو
            </button>
          </form>

          {list.isLoading ? (
            <LoadingCards n={3} />
          ) : list.error ? (
            <ErrorNote text="دریافت فهرست درخواست‌ها ممکن نشد." onRetry={() => void list.refetch()} />
          ) : rows.length === 0 ? (
            <div className="card">
              <Empty icon="mail" title="پیامی نیست" text={emptyText} />
            </div>
          ) : (
            <div className="col gap-s">
              {rows.map((r) => (
                <RequestRow key={r.id} r={r} onOpen={open} onReviewed={(x) => void markReviewed(x)} busy={busy} />
              ))}
            </div>
          )}

          {list.data && list.data.totalCount > 0 ? (
            <div className="row between wrap-r gap-s">
              <span className="xs mut">
                {fa(list.data.totalCount)} مورد{query ? ` · جستجو: «${query}»` : ""}
              </span>
              {pages > 1 ? (
                <span className="row gap-s">
                  <button type="button" className="btn sec xs" disabled={page <= 1} onClick={() => setPage((p) => p - 1)}>
                    قبلی
                  </button>
                  <span className="xs mut">
                    صفحهٔ {fa(page)} از {fa(pages)}
                  </span>
                  <button type="button" className="btn sec xs" disabled={page >= pages} onClick={() => setPage((p) => p + 1)}>
                    بعدی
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
        sub={selected ? `درخواست تماس · ${agoFa(selected.createdAt)}` : undefined}
        footer={
          confirmDelete ? (
            <>
              <span className="sm grow" style={{ color: "var(--bad)" }}>
                این درخواست حذف شود؟
              </span>
              <button type="button" className="btn sec" onClick={() => setConfirmDelete(false)} disabled={busy}>
                انصراف
              </button>
              <button type="button" className="btn bad" onClick={() => void remove()} disabled={busy}>
                حذف
              </button>
            </>
          ) : (
            <>
              <button type="button" className="btn bad-o ic" aria-label="حذف درخواست" title="حذف درخواست" onClick={() => setConfirmDelete(true)}>
                <Icon name="trash" size="s" />
              </button>
              {selected ? (
                <a className="btn sec grow" href={`tel:${selected.phoneNumber}`}>
                  <Icon name="phone" size="s" />
                  تماس
                </a>
              ) : null}
              <button type="button" className="btn pri grow" disabled={busy || !dirty} onClick={() => void save()}>
                ذخیره
              </button>
            </>
          )
        }
      >
        {selected && draft ? (
          <>
            <dl className="kv">
              <dt>موبایل</dt>
              <dd>
                <span className="num ltr" style={{ userSelect: "all" }}>
                  {selected.phoneNumber}
                </span>
              </dd>
              {selected.email ? (
                <>
                  <dt>ایمیل</dt>
                  <dd>
                    <a className="lnk ltr" href={`mailto:${selected.email}`} style={{ overflowWrap: "anywhere" }}>
                      {selected.email}
                    </a>
                  </dd>
                </>
              ) : null}
              <dt>شهر یا نشانی</dt>
              <dd style={{ overflowWrap: "anywhere" }}>{selected.address || "—"}</dd>
              <dt>زمان مناسب تماس</dt>
              <dd>{selected.preferredContactTime || "—"}</dd>
              <dt>ثبت</dt>
              <dd>
                {dayDateFa(selected.createdAt)} · {timeFa(selected.createdAt)}
              </dd>
              {selected.updatedAt ? (
                <>
                  <dt>آخرین تغییر</dt>
                  <dd>
                    {dayDateFa(selected.updatedAt)} · {timeFa(selected.updatedAt)}
                  </dd>
                </>
              ) : null}
            </dl>
            {selected.message ? (
              <div className="col gap-xs">
                <span className="lbl">پیام</span>
                <div className="well sm" style={{ whiteSpace: "pre-line", overflowWrap: "anywhere" }}>
                  «{selected.message}»
                </div>
              </div>
            ) : null}
            <div className="card s row between gap-m">
              <span className="col" style={{ gap: 0 }}>
                <b className="sm">بررسی شد</b>
                <span className="xs mut">پس از تماس یا پاسخ روشن کنید تا از صف «جدید» خارج شود.</span>
              </span>
              <Switch on={draft.reviewed} onChange={(v) => setForm({ ...draft, reviewed: v })} label="بررسی شد" />
            </div>
            <Field label="یادداشت پذیرش" optional hint={`فقط همکاران می‌بینند · ${fa(draft.note.length)} از ${fa(NOTE_MAX)} نویسه`}>
              <textarea className="inp" rows={3} maxLength={NOTE_MAX} value={draft.note} onChange={(e) => setForm({ ...draft, note: e.target.value })} placeholder="مثلاً تماس گرفتم، کلاس عصر B1 را پیشنهاد دادم" />
            </Field>
          </>
        ) : openId !== null && detail.isLoading ? (
          <LoadingCards n={2} h={80} />
        ) : null}
      </Drawer>
    </DashShell>
  );
}
