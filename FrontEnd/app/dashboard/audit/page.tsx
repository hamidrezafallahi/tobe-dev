"use client";

import { useEffect, useMemo, useState, type ReactNode } from "react";

import DashShell from "@components/shell/DashShell";
import { ListNavigation } from "@components/ui/ResponsiveList";
import { usePagedApi } from "@lib/usePagedApi";
import DataTable from "@components/ui/DataTable";
import { Av, ENROLL_TONE, Empty, ErrorNote, Field, INVOICE_TONE, Icon, LoadingCards, PageHead, Pill, SearchBox, cx, type Tone } from "@components/ui/kit";
import { Drawer, useToast } from "@components/ui/overlay";
import { DateField } from "@components/ui/DateTime";
import { toLatinDigits } from "@lib/fa";
import { apiGet } from "@lib/fetchJson";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
import { useApi } from "@lib/useApi";
import { hasDirectorAccess } from "@lib/utils";
import { useAppSelector } from "@store/index";

type AuditRow = {
  id: number;
  actorUserId: number | null;
  actorName: string | null;
  action: string;
  entityType: string;
  entityId: number;
  beforeJson: string | null;
  afterJson: string | null;
  at: string;
};
type AuditSearch = { items: AuditRow[]; totalCount: number; pageNumber: number; pageSize: number };
type UserLite = { id: number; fullName: string; role: string };
type Obj = Record<string, unknown>;
type Filters = { q: string; actor: string; action: string; entityType: string; entityId: string; from: string; to: string };

const EMPTY: Filters = { q: "", actor: "", action: "", entityType: "", entityId: "", from: "", to: "" };
const PAGE_SIZE = 30;
const EXPORT_LIMIT = 500;

/** Actions written by the backend (Domain AuditActions); labels: audit.action.*. */
const ACTION_TONE: Record<string, Tone> = {
  PaymentRecorded: "ok",
  EnrollmentCreated: "navy",
  RoleChanged: "warn",
  GradeChanged: "",
  SessionKick: "bad",
  CertificateIssue: "teal",
};
/** Entity types written by the backend (Domain AuditEntityTypes); labels: audit.entity.*. */
const ENTITY_TYPES = ["Invoice", "ClassEnrollment", "User", "AssignmentSubmission", "LiveSession", "Certificate"];
/** JSON field names with a label (audit.key.*). */
const KEYS = new Set([
  "status", "remainingAmount", "amount", "method", "referenceCode", "classId", "studentUserId", "role", "score", "feedback",
  "assignmentId", "targetUserId", "isKicked", "enrollmentId", "type", "serialNumber", "attendancePercent",
  "requiredAttendancePercent", "finalPercent", "requiredFinalPercent",
]);
/** Enum values with a label: invoice/enrollment statuses, roles, then audit.value.*. */
const VALUE_KEYS: Record<string, MessageKey> = {
  ...Object.fromEntries(Object.entries(INVOICE_TONE).map(([k, [l]]) => [k, l])),
  ...Object.fromEntries(Object.entries(ENROLL_TONE).map(([k, [l]]) => [k, l])),
  ...Object.fromEntries(["Student", "Teacher", "Staff", "Director", "Developer"].map((r) => [r, `models.role.${r}` as MessageKey])),
  ...Object.fromEntries(
    ["Submitted", "Returned", "Resubmitted", "Cash", "Card", "Transfer", "OnlineGateway", "Attendance", "Completion", "Achievement"].map((v) => [v, `audit.value.${v}` as MessageKey])
  ),
};
type L = ReturnType<typeof useI18n>;
const MONEY_KEYS = new Set(["amount", "remainingAmount"]);

function parseObj(json: string | null): Obj | null {
  if (!json) return null;
  try {
    const v: unknown = JSON.parse(json);
    return v && typeof v === "object" && !Array.isArray(v) ? (v as Obj) : null;
  } catch {
    return null;
  }
}
function prettyJson(json: string | null): string {
  if (!json) return "";
  try {
    return JSON.stringify(JSON.parse(json), null, 2);
  } catch {
    return json;
  }
}
function valFa(L: L, key: string, v: unknown): string {
  if (v === null || v === undefined || v === "") return "—";
  if (typeof v === "boolean") return v ? L.t("common.yes") : L.t("common.no");
  if (typeof v === "number") {
    if (MONEY_KEYS.has(key)) return L.grp(v);
    if (/Percent$/.test(key)) return L.pct(Math.round(v * 10) / 10);
    if (/Id$/.test(key)) return `#${L.num(v)}`;
    return L.num(v);
  }
  if (typeof v === "string") return VALUE_KEYS[v] ? L.t(VALUE_KEYS[v]) : v;
  return JSON.stringify(v);
}
const labelOf = (L: L, key: string) => (KEYS.has(key) ? L.t(`audit.key.${key}` as MessageKey) : key);
const actionLabel = (L: L, action: string) => (action in ACTION_TONE ? L.t(`audit.action.${action}` as MessageKey) : action);
const entityLabel = (L: L, type: string) => (ENTITY_TYPES.includes(type) ? L.t(`audit.entity.${type}` as MessageKey) : null);
const same = (a: unknown, b: unknown) => JSON.stringify(a ?? null) === JSON.stringify(b ?? null);
const isLatin = (s: string) => /[A-Za-z]/.test(s) && !/[؀-ۿ]/.test(s);

/** One readable line per event: what happened, with before ← after. */
function sentence(L: L, r: AuditRow, b: Obj | null, a: Obj | null): string {
  const { t } = L;
  const v = (k: string, o: Obj | null) => valFa(L, k, o?.[k]);
  const arrow = t("audit.arrow");
  switch (r.action) {
    case "PaymentRecorded":
      return t("audit.sPayment", { amount: v("amount", a), method: a?.method ? ` (${v("method", a)})` : "", from: v("status", b), to: v("status", a), arrow });
    case "EnrollmentCreated":
      return t("audit.sEnrollment", { student: v("studentUserId", a), class: v("classId", a), status: v("status", a) });
    case "RoleChanged":
      return t("audit.sRole", { from: v("role", b), to: v("role", a), arrow });
    case "GradeChanged":
      return t("audit.sGrade", { from: v("score", b), to: v("score", a), arrow });
    case "SessionKick":
      return t("audit.sKick", { user: v("targetUserId", a ?? b) });
    case "CertificateIssue":
      return t("audit.sCertificate", { type: v("type", a), serial: a?.serialNumber ? ` · ${String(a.serialNumber)}` : "" });
  }
  const keys = [...new Set([...Object.keys(b ?? {}), ...Object.keys(a ?? {})])];
  const parts = b
    ? keys.filter((k) => !same(b[k], a?.[k])).map((k) => `${labelOf(L, k)}: ${v(k, b)} ${arrow} ${v(k, a)}`)
    : keys.map((k) => `${labelOf(L, k)}: ${v(k, a)}`);
  return parts.slice(0, 2).join(" · ") || "—";
}
function whenFa(L: L, at: string) {
  const d = L.relDay(at);
  return d === L.t("fmt.today") || d === L.t("fmt.yesterday") ? d : L.fmtDate(at);
}
function timeSecFa(L: L, at: string) {
  const d = new Date(at);
  if (Number.isNaN(d.getTime())) return "—";
  return L.digits([d.getHours(), d.getMinutes(), d.getSeconds()].map((n) => String(n).padStart(2, "0")).join(":"));
}
/**
 * AuditLog.At is written as DateTime.UtcNow but stored in a "timestamp without time zone" column,
 * so the API returns it without an offset ("2026-10-24T09:30:00.123"). Browsers read that as local
 * time, which shifts every event by the local offset (3:30 in Iran). Mark offset-less values as UTC.
 */
function utcIso(at: string) {
  const s = (at ?? "").trim();
  if (!s.includes("T") || /(?:Z|[+-]\d{2}:?\d{2})$/i.test(s)) return s;
  return `${s}Z`;
}
/** yyyy-mm-dd (local day) → UTC ISO at the start / end of that day. */
function dayIso(day: string, end: boolean) {
  const d = new Date(`${day}T${end ? "23:59:59.999" : "00:00:00"}`);
  return Number.isNaN(d.getTime()) ? "" : d.toISOString();
}

/** Director audit trail: who changed what, when (enrollment, payment, role, grade, kick, certificate). */
export default function DashboardAuditPage() {
  const L = useI18n();
  const { t, num, fmtDate, fmtFullDate, fmtTime, locale } = L;
  const role = useAppSelector((s) => s.auth.role);
  const canView = hasDirectorAccess(role);
  const [filters, setFilters] = useState<Filters>(EMPTY);
  const [qInput, setQInput] = useState("");
  const [idInput, setIdInput] = useState("");
  const [more, setMore] = useState(false);
  const [open, setOpen] = useState<AuditRow | null>(null);
  const [exporting, setExporting] = useState(false);
  const toast = useToast();

  const patch = (p: Partial<Filters>) => {
    setFilters((f) => ({ ...f, ...p }));

  };
  // Free-text and entity id apply after a short pause in typing.
  useEffect(() => {
    const q = qInput.trim();
    const entityId = toLatinDigits(idInput).replace(/[^\d]/g, "");
    if (q === filters.q && entityId === filters.entityId) return;
    const timer = window.setTimeout(() => {
      setFilters((f) => ({ ...f, q, entityId }));

    }, 400);
    return () => window.clearTimeout(timer);
  }, [qInput, idInput, filters.q, filters.entityId]);

  const url = useMemo(() => {
    const p = new URLSearchParams();
    p.set("take", String(PAGE_SIZE));
    if (filters.action) p.set("action", filters.action);
    if (filters.entityType) p.set("entityType", filters.entityType);
    if (filters.entityId) p.set("entityId", filters.entityId);
    if (filters.actor) p.set("actorUserId", filters.actor);
    if (filters.q) p.set("q", filters.q);
    if (filters.from && dayIso(filters.from, false)) p.set("fromUtc", dayIso(filters.from, false));
    if (filters.to && dayIso(filters.to, true)) p.set("toUtc", dayIso(filters.to, true));
    return `AuditLogs?${p.toString()}`;
  }, [filters]);

  const list = usePagedApi<AuditRow, AuditSearch>(canView ? url : null, {
    keyOf: row => row.id,
    selectPage: data => ({ ...data, records: data.items }),
  });
  const { pending: isLoading, isFetching, error, refetch } = list;
  const users = useApi<UserLite[]>(canView ? "Users" : null, { id: "users-all" });
  const rows = list.rows.map((r) => ({ ...r, at: utcIso(r.at) }));

  const actorOptions = useMemo(() => {
    const m = new Map<number, string>();
    for (const u of users.data ?? []) if (u.role !== "Student") m.set(u.id, u.fullName);
    for (const r of rows) if (r.actorUserId != null && !m.has(r.actorUserId)) m.set(r.actorUserId, r.actorName ?? `#${num(r.actorUserId)}`);
    return [...m.entries()].sort((a, b) => a[1].localeCompare(b[1], locale));
  }, [users.data, rows, num, locale]);

  const extraCount = [filters.entityType, filters.entityId, filters.from, filters.to].filter(Boolean).length;
  const anyFilter = Object.values(filters).some(Boolean) || Boolean(qInput.trim() || idInput.trim());

  function clearAll() {
    setQInput("");
    setIdInput("");
    setFilters(EMPTY);

  }

  async function exportCsv() {
    const params = new URLSearchParams(url.split("?")[1]);
    params.set("take", String(EXPORT_LIMIT));
    setExporting(true);
    const result = await apiGet<Pick<AuditSearch, "items">>(`AuditLogs?${params}`);
    setExporting(false);
    if (!result) {
      toast(t("common.loadError"), true);
      return;
    }
    const head = ["Id", "AtUtc", "Actor", "ActorUserId", "Action", "EntityType", "EntityId", "Before", "After"];
    const esc = (v: string | number | null) => {
      let s = v === null ? "" : String(v);
      // Spreadsheet formula injection guard (names and JSON are user-influenced).
      if (/^[=+\-@\t\r]/.test(s)) s = `'${s}`;
      return /[",\r\n]/.test(s) ? `"${s.replace(/"/g, '""')}"` : s;
    };
    const lines = [head.join(","), ...result.items.map((r) => [r.id, utcIso(r.at), r.actorName, r.actorUserId, r.action, r.entityType, r.entityId, r.beforeJson, r.afterJson].map(esc).join(","))];
    const blob = new Blob(["﻿" + lines.join("\r\n")], { type: "text/csv;charset=utf-8" });
    const href = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = href;
    a.download = "audit-log.csv";
    document.body.appendChild(a);
    a.click();
    a.remove();
    window.setTimeout(() => URL.revokeObjectURL(href), 1000);
  }

  const actionPill = (action: string) => {
    return <Pill tone={ACTION_TONE[action] ?? ""}>{actionLabel(L, action)}</Pill>;
  };
  const entityCell = (r: AuditRow): ReactNode => (
    <span className="sm">
      {entityLabel(L, r.entityType) ?? <span className="lat">{r.entityType}</span>} <span className="tabular-nums ltr" style={{ display: "inline-block" }}>#{num(r.entityId)}</span>
    </span>
  );

  const detail = open
    ? (() => {
        const b = parseObj(open.beforeJson);
        const a = parseObj(open.afterJson);
        const keys = [...new Set([...Object.keys(b ?? {}), ...Object.keys(a ?? {})])];
        return { b, a, keys };
      })()
    : null;

  return (
    <DashShell title={t("audit.title")}>
      <PageHead
        title={t("audit.title")}
        sub={t("audit.sub")}
        actions={
          canView ? (
            <>
              <button type="button" className="btn sec" disabled={!rows.length || exporting} aria-busy={exporting} onClick={() => void exportCsv()}>
                <Icon name="download" size="s" />
                CSV
              </button>
              <button type="button" className="btn ghost ic" aria-label={t("audit.refresh")} disabled={isFetching} onClick={() => void refetch()}>
                <Icon name="rotate" size="s" />
              </button>
            </>
          ) : undefined
        }
      />
      {!canView ? (
        <Empty icon="lock" title={t("audit.directorOnly")} />
      ) : (
        <>
          <div className="toolbar">
            <SearchBox value={qInput} onChange={setQInput} placeholder={t("audit.search")} className="search" />
            <label style={{ display: "block", flex: "1 1 140px", maxWidth: 220, minWidth: 0 }}>
              <span className="sr-only">{t("audit.user")}</span>
              <select className="inp" value={filters.actor} onChange={(e) => patch({ actor: e.target.value })}>
                <option value="">{t("audit.allUsers")}</option>
                {actorOptions.map(([id, name]) => (
                  <option key={id} value={id}>
                    {name}
                  </option>
                ))}
              </select>
            </label>
            <label style={{ display: "block", flex: "1 1 140px", maxWidth: 200, minWidth: 0 }}>
              <span className="sr-only">{t("audit.operation")}</span>
              <select className="inp" value={filters.action} onChange={(e) => patch({ action: e.target.value })}>
                <option value="">{t("audit.allOperations")}</option>
                {Object.keys(ACTION_TONE).map((k) => (
                  <option key={k} value={k}>
                    {actionLabel(L, k)}
                  </option>
                ))}
              </select>
            </label>
            <button type="button" className={cx("btn", more || extraCount ? "soft" : "ghost")} aria-expanded={more} aria-controls="audit-more" onClick={() => setMore((m) => !m)}>
              <Icon name="filter" size="s" />
              {extraCount ? t("audit.moreFiltersCount", { count: extraCount }) : t("audit.moreFilters")}
            </button>
            {anyFilter ? (
              <button type="button" className="btn ghost sm" onClick={clearAll}>
                <Icon name="x" size="s" />
                {t("audit.clearFilters")}
              </button>
            ) : null}
          </div>

          {more ? (
            <div id="audit-more" className="card s grid grid-cols-1 gap-4 sm:grid-cols-2 desktop:grid-cols-4">
              <Field label={t("audit.entityType")}>
                <select className="inp" value={filters.entityType} onChange={(e) => patch({ entityType: e.target.value })}>
                  <option value="">{t("audit.all")}</option>
                  {ENTITY_TYPES.map((k) => (
                    <option key={k} value={k}>
                      {entityLabel(L, k)}
                    </option>
                  ))}
                </select>
              </Field>
              <Field label={t("audit.entityId")} optional>
                <input className="inp ltr tabular-nums" inputMode="numeric" value={idInput} onChange={(e) => setIdInput(e.target.value)} placeholder="123" maxLength={10} />
              </Field>
              <Field label={t("audit.from")} hint={filters.from ? fmtDate(filters.from) : undefined}>
                <DateField value={filters.from} onChange={(v) => patch({ from: v })} />
              </Field>
              <Field label={t("audit.to")} hint={filters.to ? fmtDate(filters.to) : undefined}>
                <DateField value={filters.to} onChange={(v) => patch({ to: v })} />
              </Field>
            </div>
          ) : null}

          {isLoading ? (
            <LoadingCards n={4} h={64} />
          ) : error ? (
            <ErrorNote text={error} onRetry={() => void refetch()} />
          ) : (
            <div className="flex flex-col gap-4" aria-busy={isFetching} style={{ opacity: isFetching ? 0.6 : undefined, transition: "opacity .15s" }}>
              <DataTable
                rows={rows} pageSize={false}
                rowKey={(r) => r.id}
                caption={t("audit.caption")}
                empty={<Empty icon="hist" title={t("audit.emptyT")} text={anyFilter ? t("audit.emptyFiltered") : t("audit.emptyNone")} />}
                columns={[
                  {
                    header: t("audit.colTime"),
                    cell: (r) => (
                      <span className="sm tabular-nums" style={{ whiteSpace: "nowrap" }} title={`${fmtFullDate(r.at)} ${timeSecFa(L, r.at)}`}>
                        {whenFa(L, r.at)} · {fmtTime(r.at)}
                      </span>
                    ),
                  },
                  {
                    header: t("audit.colUser"),
                    cell: (r) =>
                      r.actorName || r.actorUserId != null ? (
                        <span className="flex items-center gap-2">
                          <Av name={r.actorName ?? "?"} size="s" />
                          <span className="sm">{r.actorName ?? `#${num(r.actorUserId)}`}</span>
                        </span>
                      ) : (
                        <span className="xs mut">{t("audit.system")}</span>
                      ),
                  },
                  { header: t("audit.colAction"), cell: (r) => actionPill(r.action) },
                  { header: t("audit.colEntity"), cell: entityCell },
                  { header: t("audit.colDetails"), cell: (r) => <span className="sm">{sentence(L, r, parseObj(r.beforeJson), parseObj(r.afterJson))}</span> },
                  {
                    header: "",
                    end: true,
                    cell: (r) => (
                      <button type="button" className="btn ghost xs" onClick={() => setOpen(r)}>
                        <Icon name="eye" size="s" />
                        {t("audit.details")}
                      </button>
                    ),
                  },
                ]}
              />
              {rows.length ? (
                <div className="flex items-center justify-between flex-wrap gap-2">
                  <span className="xs mut">
                    {t("audit.count", { count: rows.length })}
                  </span>
                  <ListNavigation page={list.page} pages={list.pages} onPage={list.goTo} busy={isFetching} />
                </div>
              ) : null}
            </div>
          )}
        </>
      )}

      <Drawer
        open={open !== null}
        onClose={() => setOpen(null)}
        sub={open ? actionLabel(L, open.action) : undefined}
        title={open ? `${entityLabel(L, open.entityType) ?? open.entityType} #${num(open.entityId)}` : ""}
        label={t("audit.eventDetails")}
      >
        {open && detail ? (
          <div className="flex flex-col gap-6">
            <dl className="kv">
              <dt>{t("audit.time")}</dt>
              <dd>
                {fmtFullDate(open.at)} · <span className="tabular-nums">{timeSecFa(L, open.at)}</span>
              </dd>
              <dt>{t("audit.user")}</dt>
              <dd>
                {open.actorName ?? t("audit.system")}
                {open.actorUserId != null ? <span className="xs mut tabular-nums"> #{num(open.actorUserId)}</span> : null}
              </dd>
              <dt>{t("audit.operation")}</dt>
              <dd className="flex items-center gap-2" style={{ justifyContent: "flex-end" }}>
                {actionPill(open.action)}
                <span className="xs mut font-(family-name:--fm) ltr">{open.action}</span>
              </dd>
              <dt>{t("audit.colEntity")}</dt>
              <dd>
                {entityLabel(L, open.entityType) ?? open.entityType} <span className="xs mut font-(family-name:--fm) ltr">{open.entityType}</span> <span className="tabular-nums">#{num(open.entityId)}</span>
              </dd>
              <dt>{t("audit.eventId")}</dt>
              <dd className="tabular-nums">#{num(open.id)}</dd>
            </dl>

            <p className="sm well">{sentence(L, open, detail.b, detail.a)}</p>

            {detail.keys.length ? (
              <div className="flex flex-col gap-2">
                <b className="h4">{detail.b ? t("audit.beforeAfter") : t("audit.recorded")}</b>
                <div className="tbl-w">
                  <table className="tbl">
                    <caption className="sr-only">{t("audit.values")}</caption>
                    <thead>
                      <tr>
                        <th scope="col">{t("audit.field")}</th>
                        {detail.b ? <th scope="col">{t("audit.before")}</th> : null}
                        <th scope="col">{detail.b ? t("audit.after") : t("audit.value2")}</th>
                      </tr>
                    </thead>
                    <tbody>
                      {detail.keys.map((k) => {
                        const changed = detail.b ? !same(detail.b[k], detail.a?.[k]) : false;
                        const bv = valFa(L, k, detail.b?.[k]);
                        const av = valFa(L, k, detail.a?.[k]);
                        return (
                          <tr key={k}>
                            <td className="sm mut">{labelOf(L, k)}</td>
                            {detail.b ? (
                              <td className={cx("sm", isLatin(bv) && "ltr")} style={{ wordBreak: "break-word" }}>
                                {bv}
                              </td>
                            ) : null}
                            <td className={cx("sm", isLatin(av) && "ltr")} style={{ wordBreak: "break-word", fontWeight: changed ? 700 : undefined, color: changed ? "var(--teal-7)" : undefined }}>
                              {av}
                            </td>
                          </tr>
                        );
                      })}
                    </tbody>
                  </table>
                </div>
              </div>
            ) : null}

            {open.beforeJson || open.afterJson ? (
              <details>
                <summary className="sm m6" style={{ cursor: "pointer" }}>
                  {t("audit.raw")}
                </summary>
                {open.beforeJson ? (
                  <div className="flex flex-col gap-1" style={{ marginTop: 10 }}>
                    <span className="xs mut">{t("audit.before")}</span>
                    <pre className="font-(family-name:--fm) ltr well xs" style={{ margin: 0, whiteSpace: "pre-wrap", wordBreak: "break-word" }}>
                      {prettyJson(open.beforeJson)}
                    </pre>
                  </div>
                ) : null}
                {open.afterJson ? (
                  <div className="flex flex-col gap-1" style={{ marginTop: 10 }}>
                    <span className="xs mut">{t("audit.after")}</span>
                    <pre className="font-(family-name:--fm) ltr well xs" style={{ margin: 0, whiteSpace: "pre-wrap", wordBreak: "break-word" }}>
                      {prettyJson(open.afterJson)}
                    </pre>
                  </div>
                ) : null}
              </details>
            ) : (
              <p className="xs mut">{t("audit.noData")}</p>
            )}
          </div>
        ) : null}
      </Drawer>
    </DashShell>
  );
}
