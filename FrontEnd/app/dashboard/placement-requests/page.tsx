"use client";

import { ListNavigation } from "@components/ui/ResponsiveList";
import Link from "next/link";
import { useMemo, useState, useSyncExternalStore, type FormEvent, type MouseEvent, type ReactNode } from "react";

import DashShell from "@components/shell/DashShell";
import { Chips, Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Pill, SearchBox, Seg, cx, type IconName, type Tone } from "@components/ui/kit";
import { Drawer } from "@components/ui/overlay";
import { MODE_KEY } from "@components/site/levels";
import { codeText } from "@lib/errors";
import { toLatinDigits } from "@lib/fa";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
import { usePagedApi } from "@lib/usePagedApi";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import { PLACEMENT_REQUEST_STATUSES, type PlacementRequestItem, type PlacementRequestList, type PlacementRequestStatus } from "@models/index";
import { useAppSelector } from "@store/index";

type Status = PlacementRequestStatus;
type Filter = "all" | Status;
type Req = PlacementRequestItem;
type List = PlacementRequestList & { pageNumber: number; pageSize: number; statusCounts: Partial<Record<Status, number>> };
type Draft = { status: Status; note: string };

/** Status tones; labels: preq.status.* (long) and preq.short.* (pipeline buttons). */
const STATUS_TONE: Record<Status, Tone> = { New: "warn", Contacted: "navy", Scheduled: "teal", Done: "ok", Cancelled: "out" };
/** Steps of the follow-up pipeline (cancel is a separate toggle in the drawer). */
const PIPELINE: Status[] = ["New", "Contacted", "Scheduled", "Done"];
const SMS: Record<string, { text: MessageKey; icon: IconName; color: string }> = {
  Sent: { text: "preq.sms.Sent", icon: "check", color: "var(--muted)" },
  Failed: { text: "preq.sms.Failed", icon: "alert", color: "var(--bad)" },
  Disabled: { text: "preq.sms.Disabled", icon: "info", color: "var(--muted)" },
  NotSent: { text: "preq.sms.NotSent", icon: "info", color: "var(--muted)" },
};
type L = ReturnType<typeof useI18n>;
const statusLabel = (L: L, s: string) => (s in STATUS_TONE ? L.t(`preq.status.${s}` as MessageKey) : s);
const modeLabel = (L: L, m: string) => (MODE_KEY[m] ? L.t(MODE_KEY[m]) : m);

const nameOf = (r: Req) => `${r.firstName} ${r.lastName}`.trim();
const smsOf = (r: Req) => SMS[r.smsStatus] ?? SMS.NotSent;
const isStatus = (v: string | null): v is Status => Boolean(v) && (PLACEMENT_REQUEST_STATUSES as readonly string[]).includes(v as string);

function subscribeToLocation(listener: () => void) {
  window.addEventListener("popstate", listener);
  return () => window.removeEventListener("popstate", listener);
}

function listUrl(filter: Filter, search: string) {
  const p = new URLSearchParams({ take: "20" });
  if (filter !== "all") p.set("status", filter);
  if (search) p.set("search", search);
  return `PlacementRequests?${p.toString()}`;
}

/** Pill text that never pushes the card wider than its column. */
function Clip({ children }: { children: ReactNode }) {
  return <span style={{ overflow: "hidden", textOverflow: "ellipsis", minWidth: 0 }}>{children}</span>;
}

function ReqCard({ r, onOpen, showStatus }: { r: Req; onOpen: (r: Req) => void; showStatus?: boolean }) {
  const L = useI18n();
  const { t, ago } = L;
  const name = nameOf(r);
  const sms = smsOf(r);
  const stop = (e: MouseEvent) => e.stopPropagation();
  const mode = `${modeLabel(L, r.preferredMode)}${r.preferredTime ? ` · ${r.preferredTime}` : ""}`;
  return (
    <article className="card s flex flex-col gap-2 hov" style={{ cursor: "pointer", minWidth: 0 }} onClick={() => onOpen(r)}>
      <div className="flex items-start justify-between gap-2">
        <button
          type="button"
          className="b sm"
          style={{ textAlign: "start", minWidth: 0, overflowWrap: "anywhere" }}
          aria-label={t("preq.details", { name })}
          onClick={(e) => {
            e.stopPropagation();
            onOpen(r);
          }}
        >
          {name}
        </button>
        <span className="xs faint" style={{ whiteSpace: "nowrap" }}>
          {ago(r.createdAt)}
        </span>
      </div>
      <div className="flex items-center gap-1">
        <span className="xs tabular-nums ltr min-w-0 flex-1" style={{ userSelect: "all", textAlign: "start", cursor: "text" }} onClick={stop}>
          {r.phone}
        </span>
        <a className="btn soft xs ic" href={`tel:${r.phone}`} aria-label={t("preq.call", { name })} onClick={stop}>
          <Icon name="phone" size="s" />
        </a>
      </div>
      <div className="flex items-center flex-wrap gap-1">
        {showStatus ? <Pill tone={STATUS_TONE[r.status] ?? ""}>{statusLabel(L, r.status)}</Pill> : null}
        <Pill tone="navy" style={{ maxWidth: "100%" }}>
          <Clip>
            {r.language} · {r.currentLevel || t("preq.dontKnow")}
          </Clip>
        </Pill>
        <Pill tone="out" style={{ maxWidth: "100%" }} title={mode}>
          <Clip>{mode}</Clip>
        </Pill>
        {r.requestedClassTitle ? (
          <Pill tone="teal" icon="cap" style={{ maxWidth: "100%" }} title={r.requestedClassTitle}>
            <Clip>{r.requestedClassTitle}</Clip>
          </Pill>
        ) : null}
      </div>
      <span className="xs flex items-center gap-1" style={{ color: sms.color }} title={r.smsErrorCode ? codeText(r.smsErrorCode, "errors.client.smsFailed") : undefined}>
        <Icon name={sms.icon} size="s" />
        {t(sms.text)}
      </span>
      {r.staffNote ? (
        <span className="xs faint" style={{ overflow: "hidden", textOverflow: "ellipsis", whiteSpace: "nowrap" }}>
          {t("preq.note", { note: r.staffNote })}
        </span>
      ) : null}
    </article>
  );
}

/** Follow up public placement-test requests: call, schedule, finish (kanban on desktop/tablet, chips + list on phones). */
export default function PlacementRequestsDashboardPage() {
  const L = useI18n();
  const { t, num, ago, fmtDayDate, fmtTime } = L;
  const role = useAppSelector((s) => s.auth.role);
  const staff = hasStaffAccess(role);
  const urlSearch = useSyncExternalStore(subscribeToLocation, () => window.location.search, () => "");
  const params = new URLSearchParams(urlSearch);
  const statusFromUrl = params.get("status");
  const [chosenFilter, setFilter] = useState<Filter>();
  const filter = chosenFilter ?? (isStatus(statusFromUrl) ? statusFromUrl : "all");
  const [search, setSearch] = useState("");
  const [query, setQuery] = useState("");
  const [chosenId, setOpenId] = useState<number | null>();
  const openId = chosenId === undefined ? Number(params.get("id")) || null : chosenId;
  const [form, setForm] = useState<Draft | null>(null);

  const page = usePagedApi<Req, List>(staff ? listUrl(filter, query) : null, {
    id: "placement-requests", keyOf: row => row.id,
    selectPage: data => ({ ...data, totalCount: data.total, records: data.items }),
  });
  const detail = useApi<PlacementRequestList>(staff && openId !== null ? `PlacementRequests?id=${openId}` : null);
  const { run, busy } = useAction();


  const list = page.data ?? page.lastData;
  const { rows: items } = page;
  const byStatus = useMemo(() => {
    const m = Object.fromEntries(PLACEMENT_REQUEST_STATUSES.map((s) => [s, [] as Req[]])) as Record<Status, Req[]>;
    for (const r of items) (m[r.status] ??= []).push(r);
    return m;
  }, [items]);
  const selected = openId === null ? null : items.find(r => r.id === openId) ?? detail.currentData?.items[0] ?? null;
  const draft: Draft | null = form ?? (selected ? { status: selected.status, note: selected.staffNote ?? "" } : null);
  const dirty = Boolean(selected && draft && (draft.status !== selected.status || draft.note !== (selected.staffNote ?? "")));

  function refresh() {
    page.refresh();
  }
  function openItem(r: Req) {
    setOpenId(r.id);
    setForm(null);
  }
  function close() {
    setOpenId(null);
    setForm(null);
  }
  function applySearch(e: FormEvent) {
    e.preventDefault();
    setQuery(toLatinDigits(search.trim()));
  }
  async function save() {
    if (!selected || !draft) return;
    const r = await run(`PlacementRequests/${selected.id}/status`, "PUT", { status: draft.status, staffNote: draft.note.trim() || null }, t("preq.updated"));
    if (r.ok) {
      close();
      refresh();
    }
  }

  const empty = (
    <div className="card">
      <Empty
        icon="phone"
        title={t("preq.emptyT")}
        text={query ? t("preq.emptySearch") : filter !== "all" ? t("preq.emptyStatus") : t("preq.emptyAll")}
      />
    </div>
  );

  return (
    <DashShell title={t("preq.title")}>
      <PageHead
        title={t("preq.title")}
        sub={`${t("preq.sub")}${list ? t("preq.subNew", { count: list.newCount }) : ""}`}
        actions={
          staff ? (
            <button type="button" className="btn sec" disabled={page.isFetching} onClick={refresh}>
              <Icon name="rotate" size="s" />
              {page.isFetching ? t("preq.refreshing") : t("preq.refresh")}
            </button>
          ) : null
        }
      />
      {!staff ? (
        <Empty icon="lock" title={t("abar.staffOnlyT")} text={t("abar.staffOnlyS")} />
      ) : page.pending && !list ? (
        <LoadingCards n={3} />
      ) : page.error ? (
        <ErrorNote text={page.error} onRetry={() => void page.refetch()} />
      ) : (
        <>
          <form className="toolbar" role="search" onSubmit={applySearch}>
            <SearchBox
              value={search}
              onChange={(v) => {
                setSearch(v);
                if (!v.trim()) setQuery("");
              }}
              placeholder={t("preq.searchPlaceholder")}
              className="search"
            />
            <button type="submit" className="btn sec">
              {t("preq.search")}
            </button>
            {query ? (
              <button
                type="button"
                className="btn ghost sm"
                onClick={() => {
                  setSearch("");
                  setQuery("");
                }}
              >
                {t("preq.clearSearch")}
              </button>
            ) : null}
          </form>
          <Chips<Filter>
            items={[{ value: "all", label: t("preq.all"), count: Object.values(list?.statusCounts ?? {}).reduce((sum, count) => sum + count, 0) }, ...PLACEMENT_REQUEST_STATUSES.map((s) => ({ value: s, label: statusLabel(L, s), count: list?.statusCounts[s] ?? 0 }))]}
            value={filter}
            onChange={setFilter}
            scroll
            label={t("preq.statusLabel")}
          />
          <div className="flex items-center justify-between flex-wrap gap-2">
            <span className="xs mut">
              {t("preq.shown", { shown: items.length, total: list?.total ?? 0 })}
              {query ? t("preq.searchFor", { query }) : ""}
            </span>
          </div>

          {filter !== "all" ? (
            page.pending ? (
              <LoadingCards n={3} />
            ) : items.length === 0 ? (
              empty
            ) : (
              <div className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-2 desktop:grid-cols-3" style={{ alignItems: "start" }}>
                {items.map((r) => (
                  <ReqCard key={r.id} r={r} onOpen={openItem} />
                ))}
              </div>
            )
          ) : page.pending ? (
            <LoadingCards n={3} />
          ) : items.length === 0 ? (
            empty
          ) : (
            <>
              <div className="dt-only" role="region" aria-label={t("preq.board")} style={{ overflowX: "auto", paddingBottom: 6 }}>
                <div
                  style={{
                    display: "grid",
                    gridTemplateColumns: `repeat(${PLACEMENT_REQUEST_STATUSES.length}, minmax(220px, 1fr))`,
                    gap: 14,
                    minWidth: PLACEMENT_REQUEST_STATUSES.length * 234,
                    alignItems: "start",
                  }}
                >
                  {PLACEMENT_REQUEST_STATUSES.map((s) => (
                    <section key={s} className="flex flex-col gap-2" aria-label={t("preq.column", { label: statusLabel(L, s), count: byStatus[s].length })} style={{ background: "var(--line-2)", borderRadius: 16, padding: 10, minWidth: 0 }}>
                      <div className="flex items-center gap-3 justify-between" style={{ padding: "4px 6px" }}>
                        <b className="sm">{statusLabel(L, s)}</b>
                        <Pill tone={STATUS_TONE[s]}>{num(byStatus[s].length)}</Pill>
                      </div>
                      {byStatus[s].length ? (
                        byStatus[s].map((r) => <ReqCard key={r.id} r={r} onOpen={openItem} />)
                      ) : (
                        <p className="xs faint" style={{ padding: 8 }}>
                          {t("preq.none")}
                        </p>
                      )}
                    </section>
                  ))}
                </div>
              </div>
              <div className="m-only flex flex-col gap-2">
                {items.map((r) => (
                  <ReqCard key={r.id} r={r} onOpen={openItem} showStatus />
                ))}
              </div>
            </>
          )}
          <ListNavigation page={page.page} pages={page.pages} onPage={page.goTo} busy={page.isFetching} />
        </>
      )}

      <Drawer
        open={selected !== null}
        onClose={close}
        title={selected ? nameOf(selected) : ""}
        sub={selected ? t("preq.drawerSub", { ago: ago(selected.createdAt) }) : undefined}
        footer={
          <>
            <Link className="btn sec min-w-0 flex-1" href="/dashboard/users">
              <Icon name="user" size="s" />
              {t("preq.createAccount")}
            </Link>
            <button type="button" className="btn pri min-w-0 flex-1" disabled={busy || !dirty} onClick={() => void save()}>
              {t("common.save")}
            </button>
          </>
        }
      >
        {selected && draft ? (
          <>
            <div className="flex items-center flex-wrap gap-2">
              <Pill tone={STATUS_TONE[selected.status] ?? ""} dot>
                {statusLabel(L, selected.status)}
              </Pill>
              <span className="xs flex items-center gap-1" style={{ color: smsOf(selected).color }}>
                <Icon name={smsOf(selected).icon} size="s" />
                {t(smsOf(selected).text)}
              </span>
            </div>
            <dl className="kv">
              <dt>{t("preq.mobile")}</dt>
              <dd>
                <span className="flex items-center gap-1" style={{ justifyContent: "flex-end" }}>
                  <span className="tabular-nums ltr" style={{ userSelect: "all" }}>
                    {selected.phone}
                  </span>
                  <a className="btn soft xs ic" href={`tel:${selected.phone}`} aria-label={t("preq.call", { name: nameOf(selected) })}>
                    <Icon name="phone" size="s" />
                  </a>
                </span>
              </dd>
              {selected.email ? (
                <>
                  <dt>{t("preq.email")}</dt>
                  <dd>
                    <a className="lnk ltr" href={`mailto:${selected.email}`} style={{ overflowWrap: "anywhere" }}>
                      {selected.email}
                    </a>
                  </dd>
                </>
              ) : null}
              <dt>{t("preq.age")}</dt>
              <dd>{t("preq.years", { count: selected.age })}</dd>
              <dt>{t("preq.langLevel")}</dt>
              <dd>
                {selected.language} · {selected.currentLevel || t("preq.dontKnow")}
              </dd>
              <dt>{t("preq.mode")}</dt>
              <dd>{modeLabel(L, selected.preferredMode)}</dd>
              <dt>{t("preq.time")}</dt>
              <dd>{selected.preferredTime || "—"}</dd>
              {selected.requestedClassTitle ? (
                <>
                  <dt>{t("preq.requestedClass")}</dt>
                  <dd>{selected.requestedProgramName ? `${selected.requestedProgramName} · ` : ""}{selected.requestedClassTitle}</dd>
                </>
              ) : null}
              {selected.requestedClassId ? <><dt>{t("programPublic.admission")}</dt><dd><Link className="lnk" href={`/dashboard/placement/admit?requestedClassId=${selected.requestedClassId}`}>{t("programPublic.reviewAdmission")}</Link></dd></> : null}
              <dt>{t("preq.created")}</dt>
              <dd>
                {fmtDayDate(selected.createdAt)} {fmtTime(selected.createdAt)}
              </dd>
              {selected.updatedAt ? (
                <>
                  <dt>{t("preq.lastChange")}</dt>
                  <dd>
                    {fmtDayDate(selected.updatedAt)} {fmtTime(selected.updatedAt)}
                  </dd>
                </>
              ) : null}
              {selected.smsErrorCode ? (
                <>
                  <dt>{t("preq.smsError")}</dt>
                  <dd className="xs" style={{ fontWeight: 400, overflowWrap: "anywhere" }}>
                    {codeText(selected.smsErrorCode, "errors.client.smsFailed")}
                  </dd>
                </>
              ) : null}
            </dl>
            {selected.notes ? (
              <div className="flex flex-col gap-1">
                <span className="lbl">{t("preq.applicantNotes")}</span>
                <div className="well sm" style={{ whiteSpace: "pre-line", overflowWrap: "anywhere" }}>
                  «{selected.notes}»
                </div>
              </div>
            ) : null}
            <div className="flex flex-col gap-2">
              <span className="lbl">{t("preq.statusLabel")}</span>
              <div className="flex items-center flex-wrap gap-2">
                <Seg<Status> items={PIPELINE.map((s) => ({ value: s, label: t(`preq.short.${s}` as MessageKey) }))} value={draft.status} onChange={(v) => setForm({ ...draft, status: v })} label={t("preq.requestStatus")} />
                <button
                  type="button"
                  className={cx("btn sm", draft.status === "Cancelled" ? "bad" : "bad-o")}
                  aria-pressed={draft.status === "Cancelled"}
                  onClick={() => setForm({ ...draft, status: draft.status === "Cancelled" ? (selected.status === "Cancelled" ? "New" : selected.status) : "Cancelled" })}
                >
                  <Icon name="x" size="s" />
                  {t("preq.cancel")}
                </button>
              </div>
              {draft.status === "Cancelled" ? <span className="xs mut">{t("preq.cancelNote")}</span> : null}
            </div>
            <Field label={t("preq.staffNote")} optional hint={t("preq.noteCount", { count: draft.note.length })}>
              <textarea className="inp" rows={3} maxLength={1000} value={draft.note} onChange={(e) => setForm({ ...draft, note: e.target.value })} placeholder={t("preq.notePlaceholder")} />
            </Field>
          </>
        ) : null}
      </Drawer>
    </DashShell>
  );
}
