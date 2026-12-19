"use client";

import ResponsiveList from "@components/ui/ResponsiveList";
import { useParams, useRouter } from "next/navigation";
import { useMemo, useRef, useState } from "react";
import { useDebouncedValue } from "@hooks/useDebouncedValue";
import { matchesEnrollmentStudent, submitEnrollmentSelection, type EnrollmentStudent as Student } from "@lib/enrollmentSelection";

import ClassHead from "@components/shell/ClassHead";
import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Av, Chips, ENROLL_TONE, Empty, ErrorNote, Field, INVOICE_TONE, Icon, Kpi, LoadingCards, Money, Pill, SearchBox, StatusPill, Tabs, cx } from "@components/ui/kit";
import { Drawer, Modal, useToast } from "@components/ui/overlay";
import { downloadApiFile } from "@lib/download";
import { errorText } from "@lib/errors";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import { ENROLLMENT_STATUS_KEYS, PAYMENT_METHOD_KEYS, type EnrollmentItem, type EnrollmentStatus, type InvoiceItem, type WaitlistEntryItem } from "@models/index";
import { useAppSelector } from "@store/index";

type ClassInfo = { id: number; title: string; capacity: number; enrollmentCount: number; level?: string };
type ClassLite = { id: number; title: string; level?: string; capacity?: number; enrollmentCount?: number };
type Change = { id: number; fromStatus?: string | null; toStatus: string; note?: string | null; changedAt: string };
type Tab = "en" | "wl";

/** Status changes per enrollment status: API path, danger style (labels: enrollPage.action.<path>). */
const ACTIONS: Record<string, Array<[path: "activate" | "drop" | "suspend" | "complete" | "resume", danger?: boolean]>> = {
  PendingPayment: [["activate"], ["drop", true]],
  Active: [["suspend"], ["complete"], ["drop", true]],
  Suspended: [["resume"], ["drop", true]],
};
const OPEN_INV = new Set(["Issued", "PartiallyPaid", "Overdue"]);

export default function ClassEnrollmentsPage() {
  const params = useParams<{ classId: string }>();
  const classId = Number(params?.classId ?? 0);
  const { t, num, fmtDayDate, fmtTime, timeLeft } = useI18n();
  const statusFa = (s: string) => (ENROLLMENT_STATUS_KEYS[s as EnrollmentStatus] ? t(ENROLLMENT_STATUS_KEYS[s as EnrollmentStatus]) : s);
  const methodLabel = (m: string) => (m in PAYMENT_METHOD_KEYS ? t(PAYMENT_METHOD_KEYS[m as keyof typeof PAYMENT_METHOD_KEYS]) : m === "OnlineGateway" ? t("billing.gatewayMethod") : m);
  const router = useRouter();
  const toast = useToast();
  const role = useAppSelector((s) => s.auth.role);
  const staff = hasStaffAccess(role);
  const canView = staff || role === "Teacher";
  const { data: cls } = useApi<ClassInfo>(classId ? `Classes/${classId}` : null, { id: `class-${classId}` });
  const enrollments = useApi<EnrollmentItem[]>(classId && canView ? `Classes/${classId}/enrollments` : null, { id: `enrollments-${classId}` });
  const waitlist = useApi<WaitlistEntryItem[]>(classId && canView ? `Classes/${classId}/waitlist` : null, { id: `waitlist-${classId}` });
  const invoices = useApi<InvoiceItem[]>(classId && staff ? `Invoices?classId=${classId}` : null, { id: `invoices-${classId}` });
  const policy = useApi<{ activateOnPay: boolean; onlineGatewayEnabled: boolean }>(staff ? "Invoices/billing-policy" : null, { id: "billing-policy" });
  const students = useApi<Student[]>(staff ? "Users?role=Student" : null, { id: "students" });
  const classes = useApi<ClassLite[]>(staff ? "Classes" : null, { id: "classes-all" });
  const { run, busy } = useAction();
  const [tab, setTab] = useState<Tab>("en");
  const [filter, setFilter] = useState("all");
  const [q, setQ] = useState("");
  const [selected, setSelected] = useState<EnrollmentItem | null>(null);
  const [adding, setAdding] = useState<{ q: string; students: Student[]; pending: boolean } | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const submittingRef = useRef(false);
  const [batchErrors, setBatchErrors] = useState<Record<string, string>>({});
  const studentQuery = useDebouncedValue(adding?.q ?? "", 300);
  const [transfer, setTransfer] = useState("");
  const [pay, setPay] = useState<{ amount: string; method: string; ref: string } | null>(null);
  const [discount, setDiscount] = useState<{ amount: string; reason: string } | null>(null);
  const audit = useApi<Change[]>(selected && staff ? `Classes/enrollments/${selected.id}/audit` : null, { id: `audit-${selected?.id}` });

  const rows = useMemo(() => enrollments.data ?? [], [enrollments.data]);
  const invoiceOf = useMemo(() => {
    const m = new Map<number, InvoiceItem>();
    for (const inv of [...(invoices.data ?? [])].sort((a, b) => a.issueDate.localeCompare(b.issueDate))) {
      if (!inv.enrollmentId) continue;
      const cur = m.get(inv.enrollmentId);
      if (!cur || String(cur.status) === "Void" || String(inv.status) !== "Void") m.set(inv.enrollmentId, inv);
    }
    return m;
  }, [invoices.data]);
  const count = (s: string) => rows.filter((r) => r.status === s).length;
  const wl = (waitlist.data ?? []).filter((w) => w.status === "Waiting" || w.status === "Offered");
  const shown = rows.filter((r) => (filter === "all" || r.status === filter) && (!q.trim() || r.studentName.includes(q.trim()) || r.studentEmail.toLowerCase().includes(q.trim().toLowerCase())));
  const full = cls ? count("Active") >= cls.capacity : false;
  const pickStudents = useMemo(() => {
    const enrolledIds = new Set(rows.map((r) => Number(r.studentUserId)));
    return (students.data ?? []).filter((s) => !enrolledIds.has(Number(s.id)) && matchesEnrollmentStudent(s, studentQuery));
  }, [rows, students.data, studentQuery]);
  const chosenIds = new Set(adding?.students.map((s) => Number(s.id)) ?? []);
  const toggleStudent = (student: Student) => {
    if (submittingRef.current) return;
    setAdding((current) => current && ({ ...current, students: current.students.some((s) => Number(s.id) === Number(student.id))
      ? current.students.filter((s) => Number(s.id) !== Number(student.id))
      : [...current.students, student] }));
    setBatchErrors((current) => { const next = { ...current }; delete next[String(student.id)]; return next; });
  };
  const closeAdding = () => { if (!submittingRef.current) setAdding(null); };
  const inv = selected ? invoiceOf.get(selected.id) : undefined;

  const refreshAll = () => {
    void enrollments.refetch();
    void waitlist.refetch();
    void invoices.refetch();
    if (selected && staff) void audit.refetch();
  };

  async function enroll(toWaitlist: boolean) {
    if (!adding?.students.length || submittingRef.current) return;
    submittingRef.current = true;
    setSubmitting(true);
    setBatchErrors({});
    try {
      const result = await submitEnrollmentSelection(adding.students, (student) =>
        run(`Classes/${classId}/${toWaitlist ? "waitlist" : "enroll"}`, "POST",
          toWaitlist ? { studentUserId: Number(student.id) }
            : { studentUserId: Number(student.id), asPendingPayment: Boolean(policy.data?.activateOnPay) || adding.pending },
          undefined, { silent: true }));
      const errors = Object.fromEntries(result.failed.map(({ student, error }) => [String(student.id), error || t("enrollPage.batchUnknownError")]));
      setBatchErrors(errors);
      if (result.succeeded.length) toast(t(toWaitlist ? "enrollPage.batchWaitlisted" : "enrollPage.batchEnrolled", { count: result.succeeded.length }));
      if (result.failed.length) {
        setAdding((current) => current && ({ ...current, students: result.failed.map((item) => item.student) }));
        toast(t("enrollPage.batchFailed", { count: result.failed.length }), true);
      } else {
        setAdding(null);
      }
    } finally {
      submittingRef.current = false;
      setSubmitting(false);
      refreshAll();
    }
  }
  async function action(path: string, label: string) {
    if (!selected) return;
    if (path === "drop" && !window.confirm(t("enrollPage.confirmDrop", { name: selected.studentName }))) return;
    const r = await run<EnrollmentItem>(`Classes/enrollments/${selected.id}/${path}`, "POST", {}, t("enrollPage.actionDone", { label }));
    if (r.ok) {
      if (r.data) setSelected(r.data);
      refreshAll();
    }
  }
  async function doTransfer() {
    if (!selected || !transfer) return;
    const r = await run(`Classes/enrollments/${selected.id}/transfer`, "POST", { targetClassId: Number(transfer) }, t("enrollPage.transferred"));
    if (r.ok) {
      setTransfer("");
      setSelected(null);
      refreshAll();
    }
  }
  async function issueInvoice() {
    if (!selected) return;
    const r = await run("Invoices", "POST", { enrollmentId: selected.id }, t("billing.invoiceIssued"));
    if (r.ok) void invoices.refetch();
  }
  async function recordPayment() {
    if (!inv || !pay) return;
    const amount = Number(pay.amount.replace(/[^\d]/g, ""));
    if (!amount) return toast(t("billing.enterAmount"), true);
    const r = await run(`Invoices/${inv.id}/payments`, "POST", { amount, method: pay.method, referenceCode: pay.ref.trim() || null }, t("billing.paymentRecorded"));
    if (r.ok) {
      setPay(null);
      refreshAll();
    }
  }
  async function applyDiscount() {
    if (!inv || !discount) return;
    const r = await run(`Invoices/${inv.id}/discount`, "PUT", { discountAmount: Number(discount.amount.replace(/[^\d]/g, "")) || 0, reason: discount.reason.trim() || null }, t("billing.discountSaved"));
    if (r.ok) {
      setDiscount(null);
      void invoices.refetch();
    }
  }
  async function voidInvoice() {
    if (!inv) return;
    const reason = window.prompt(t("billing.voidReason"));
    if (!reason?.trim()) return;
    const r = await run(`Invoices/${inv.id}/void`, "POST", { reason: reason.trim() }, (inv.paidAmount ?? 0) > 0 ? t("billing.voidedCredit") : t("billing.voided"));
    if (r.ok) void invoices.refetch();
  }
  async function gateway() {
    if (!inv) return;
    const r = await run<{ paymentUrl: string }>(`Invoices/${inv.id}/gateway/start`, "POST", {});
    if (r.ok && r.data?.paymentUrl) window.location.assign(r.data.paymentUrl);
  }
  async function cancelWaitlist(id: number) {
    const r = await run(`Waitlist/${id}/cancel`, "POST", {}, t("enrollPage.leftQueue"));
    if (r.ok) void waitlist.refetch();
  }
  async function download(path: string, name: string) {
    const failure = await downloadApiFile(path, name);
    if (failure) toast(errorText(failure), true);
  }

  return (
    <DashShell title={t("enrollPage.title")} back={staff ? "/dashboard/classes" : "/dashboard"}>
      <ClassHead classId={classId} active="enrollments" />
      {!canView ? (
        <Empty icon="lock" title={t("enrollPage.staffOnly")} />
      ) : enrollments.isLoading ? (
        <LoadingCards n={3} />
      ) : enrollments.error ? (
        <ErrorNote text={enrollments.error} onRetry={() => void enrollments.refetch()} />
      ) : (
        <>
          <div className="grid grid-cols-2 gap-3 sm:gap-5 sm:grid-cols-4">
            <Kpi label={t("enrollPage.active")} value={num(count("Active"))} delta={cls ? t("enrollPage.ofCapacity", { count: cls.capacity }) : undefined} icon="users" tone="ok" />
            <Kpi label={t("enrollPage.pendingPayment")} value={num(count("PendingPayment"))} delta={policy.data?.activateOnPay ? t("enrollPage.activateOnPay") : undefined} icon="card" tone="warn" />
            <Kpi label={t("enrollPage.waitlist")} value={num(wl.length)} delta={t("enrollPage.openOffers", { count: wl.filter((w) => w.status === "Offered").length })} icon="clock" tone="navy" />
            <Kpi label={t("enrollPage.droppedMoved")} value={num(count("Dropped") + count("TransferredOut"))} icon="door" />
          </div>

          <div className="flex items-center justify-between flex-wrap gap-2">
            <Tabs<Tab>
              items={[
                { value: "en", label: t("enrollPage.tabEnrollments"), count: rows.length },
                { value: "wl", label: t("enrollPage.waitlist"), count: wl.length },
              ]}
              value={tab}
              onChange={setTab}
              label={t("enrollPage.tabLabel")}
            />
            {staff ? (
              <button type="button" className="btn pri" onClick={() => { setBatchErrors({}); setAdding({ q: "", students: [], pending: false }); }}>
                <Icon name="plus" size="s" />
                {t("enrollPage.enrollStudent")}
              </button>
            ) : null}
          </div>

          {tab === "en" ? (
            <>
              <div className="toolbar">
                <SearchBox value={q} onChange={setQ} placeholder={t("enrollPage.searchPlaceholder")} className="search" />
                <Chips<string>
                  items={[{ value: "all", label: t("enrollPage.all"), count: rows.length }, ...Object.keys(ENROLL_TONE).filter((s) => count(s)).map((s) => ({ value: s, label: t(ENROLL_TONE[s][0]), count: count(s) }))]}
                  value={filter}
                  onChange={setFilter}
                  scroll
                  label={t("enrollPage.status")}
                />
              </div>
              <DataTable
                rows={shown}
                rowKey={(r) => r.id}
                empty={<Empty icon="users" title={t("enrollPage.emptyFilter")} />}
                columns={[
                  {
                    header: t("enrollPage.colStudent"),
                    cell: (r) => (
                      <span className="flex items-center gap-2">
                        <Av name={r.studentName} size="s" />
                        <span className="flex flex-col gap-3" style={{ gap: 0 }}>
                          <b className="sm">{r.studentName}</b>
                          <span className="xs mut ltr" style={{ textAlign: "start" }}>{r.studentEmail}</span>
                        </span>
                      </span>
                    ),
                  },
                  { header: t("enrollPage.status"), cell: (r) => <StatusPill map={ENROLL_TONE} status={String(r.status)} dot={r.status === "Active"} /> },
                  ...(staff
                    ? [
                        {
                          header: t("enrollPage.colInvoice"),
                          cell: (r: EnrollmentItem) => {
                            const i = invoiceOf.get(r.id);
                            return i ? <StatusPill map={INVOICE_TONE} status={String(i.status)} /> : <span className="xs mut">—</span>;
                          },
                        },
                      ]
                    : []),
                  { header: t("enrollPage.colDate"), cell: (r) => <span className="xs mut">{fmtDayDate(r.enrolledAt)}</span> },
                  ...(staff
                    ? [
                        {
                          header: "",
                          end: true,
                          cell: (r: EnrollmentItem) => (
                            <button type="button" className="btn ghost xs" onClick={() => { setSelected(r); setTransfer(""); setPay(null); setDiscount(null); }}>
                              {t("enrollPage.manage")}
                            </button>
                          ),
                        },
                      ]
                    : []),
                ]}
              />
            </>
          ) : (
            <div className="flex flex-col gap-2">
              {wl.length === 0 ? <Empty icon="clock" title={t("enrollPage.waitlistEmptyT")} text={t("enrollPage.waitlistEmptyS")} /> : null}
              <ResponsiveList>{wl.map((w) => (
                <div key={w.id} className="card s flex items-center gap-4 flex-wrap">
                  <b className="tabular-nums" style={{ fontSize: 20, color: "var(--faint)" }}>
                    {num(w.position)}
                  </b>
                  <Av name={w.studentName ?? "?"} size="s" />
                  <span className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 0, minWidth: 160 }}>
                    <b className="sm">{w.studentName}</b>
                    <span className="xs mut">{w.status === "Offered" ? t("enrollPage.offered", { left: w.expiresAt ? timeLeft(w.expiresAt) : "" }) : t("enrollPage.queuedSince", { date: fmtDayDate(w.queuedAt) })}</span>
                  </span>
                  {w.status === "Offered" ? <Pill tone="warn">{t("enrollPage.openOffer")}</Pill> : <Pill tone="out">{t("enrollPage.inQueue")}</Pill>}
                  {staff ? (
                    <button type="button" className="btn ghost sm" disabled={busy} onClick={() => void cancelWaitlist(w.id)}>
                      {t("enrollPage.leaveQueue")}
                    </button>
                  ) : null}
                </div>
              ))}</ResponsiveList>
              <p className="xs mut">{t("enrollPage.autoOffer")}</p>
            </div>
          )}
        </>
      )}

      <Modal
        open={adding !== null}
        onClose={closeAdding}
        title={t("enrollPage.enrollIn", { name: cls?.title ?? t("enrollPage.classFallback") })}
        footer={
          <>
            <button type="button" className="btn ghost" disabled={submitting} onClick={closeAdding}>
              {t("common.cancel")}
            </button>
            <button type="button" className="btn sec" disabled={busy || submitting || !adding?.students.length} onClick={() => void enroll(true)}>
              {t("enrollPage.addWaitlist")}
            </button>
            <button type="button" className="btn pri" disabled={busy || submitting || !adding?.students.length || (full && !adding?.pending && !policy.data?.activateOnPay)} onClick={() => void enroll(false)}>
              {t("enrollPage.enroll")}
            </button>
          </>
        }
      >
        {adding ? (
          <div className="flex flex-col gap-4">
            {full ? (
              <div className="note warn">
                <Icon name="alert" />
                <span className="sm">{t("enrollPage.fullNote")}</span>
              </div>
            ) : null}
            <SearchBox value={adding.q} onChange={(v) => { if (!submittingRef.current) setAdding((current) => current && ({ ...current, q: v })); }} placeholder={t("enrollPage.searchStudent")} autoFocus />
            <div className="flex flex-col gap-2" aria-live="polite">
              <b className="sm">{t("enrollPage.selectedStudents", { count: adding.students.length })}</b>
              {submitting ? <span className="xs mut" role="status">{t("enrollPage.batchSubmitting")}</span> : null}
              {adding.students.length ? (
                <>
                  <ul className="flex flex-wrap items-center gap-1" style={{ maxHeight: 112, overflowY: "auto", alignContent: "flex-start" }}>
                    {adding.students.map((s) => (
                      <li key={s.id} style={{ display: "inline-flex", alignItems: "center", gap: 4, maxWidth: "100%", padding: "2px 6px", borderRadius: 999, background: batchErrors[String(s.id)] ? "var(--bad-1)" : "var(--navy-1)", color: batchErrors[String(s.id)] ? "var(--bad)" : "var(--navy)", fontSize: 11, lineHeight: 1.4 }}>
                        <span style={{ minWidth: 0, overflowWrap: "anywhere", fontWeight: 600 }} title={s.fullName}>{s.fullName}</span>
                        <button type="button" className="rounded-full hover:opacity-70 focus-visible:outline focus-visible:outline-2 disabled:opacity-50" style={{ display: "inline-flex", alignItems: "center", justifyContent: "center", width: 22, height: 22, flexShrink: 0, color: "inherit" }} disabled={submitting} aria-label={t("enrollPage.removeSelected", { name: s.fullName })} onClick={() => toggleStudent(s)}><Icon name="x" size="s" /></button>
                      </li>
                    ))}
                  </ul>
                  {adding.students.some((s) => batchErrors[String(s.id)]) ? (
                    <ul className="flex flex-col gap-1" style={{ maxHeight: 96, overflowY: "auto", color: "var(--bad)", fontSize: 11 }} role="alert">
                      {adding.students.filter((s) => batchErrors[String(s.id)]).map((s) => (
                        <li key={s.id}>{s.fullName}: {batchErrors[String(s.id)]}</li>
                      ))}
                    </ul>
                  ) : null}
                </>
              ) : null}
            </div>
            <div className="flex flex-col gap-1" style={{ maxHeight: 280, overflow: "auto" }} role="group" aria-label={t("enrollPage.student")}>
              {students.isLoading ? <p className="sm mut">{t("common.loading")}</p> : students.error ? (
                <ErrorNote text={students.error} onRetry={() => void students.refetch()} />
              ) : pickStudents.map((s) => (
                <label key={s.id} className={cx("opt-c", chosenIds.has(Number(s.id)) && "on")} style={{ display: "flex", flexDirection: "row", alignItems: "center", gap: 12, minHeight: 56, padding: "12px 14px", borderRadius: 6 }}>
                  <input type="checkbox" style={{ width: 18, height: 18, margin: 0, flexShrink: 0, accentColor: "var(--teal)" }} checked={chosenIds.has(Number(s.id))} disabled={submitting} onChange={() => toggleStudent(s)} />
                  <span style={{ display: "flex", flexDirection: "column", alignItems: "stretch", gap: 4, flex: "1 1 0%", minWidth: 0 }}>
                    <span style={{ fontSize: "calc(14px * var(--text-scale, 1))", fontWeight: 500, lineHeight: 1.5, overflowWrap: "anywhere" }}>{s.fullName} <span className="mut" style={{ fontSize: "calc(11px * var(--text-scale, 1))", fontWeight: 400 }}>#{s.id}</span></span>
                    <span style={{ display: "grid", gridTemplateColumns: "minmax(0, 1fr) minmax(0, 1fr)", alignItems: "start", gap: 8, fontSize: "calc(12px * var(--text-scale, 1))", lineHeight: 1.5 }}>
                      <span style={{ color: "var(--teal-7)", minWidth: 0, overflowWrap: "anywhere", textAlign: "start" }}><bdi dir="ltr">{s.phone ?? ""}</bdi></span>
                      <span style={{ color: "var(--navy-2)", minWidth: 0, overflowWrap: "anywhere", textAlign: "end" }}><bdi dir="ltr">{s.email ?? ""}</bdi></span>
                    </span>
                  </span>
                </label>
              ))}
              {!students.isLoading && !students.error && pickStudents.length === 0 ? <p className="sm mut">{t("enrollPage.noStudent")}</p> : null}
            </div>
            {!policy.data?.activateOnPay ? (
              <label className="check sm">
                <input type="checkbox" checked={adding.pending} disabled={submitting} onChange={(e) => setAdding({ ...adding, pending: e.target.checked })} />
                {t("enrollPage.pendingFirst")}
              </label>
            ) : (
              <p className="xs mut">{t("enrollPage.policyPending")}</p>
            )}
          </div>
        ) : null}
      </Modal>

      <Drawer open={selected !== null} onClose={() => setSelected(null)} title={selected?.studentName ?? ""} sub={selected ? `${cls?.title ?? ""} · ${statusFa(String(selected.status))}` : undefined}>
        {selected ? (
          <>
            <div className="flex items-center flex-wrap gap-2">
              <StatusPill map={ENROLL_TONE} status={String(selected.status)} dot={selected.status === "Active"} />
              <span className="xs mut">
                {t("enrollPage.enrolledOn", { date: fmtDayDate(selected.enrolledAt) })}
                {selected.activatedAt ? t("enrollPage.activeFrom", { date: fmtDayDate(selected.activatedAt) }) : ""}
              </span>
            </div>
            {(ACTIONS[String(selected.status)] ?? []).length ? (
              <div className="flex flex-col gap-2">
                <b className="sm">{t("enrollPage.changeStatus")}</b>
                <div className="flex items-center flex-wrap gap-2">
                  {(ACTIONS[String(selected.status)] ?? []).map(([path, danger]) => (
                    <button key={path} type="button" className={cx("btn sm", danger ? "bad-o" : "sec")} disabled={busy} onClick={() => void action(path, t(`enrollPage.action.${path}`))}>
                      {t(`enrollPage.action.${path}` as MessageKey)}
                    </button>
                  ))}
                </div>
              </div>
            ) : null}
            {selected.status === "Active" ? (
              <div className="flex flex-col gap-2">
                <b className="sm">{t("enrollPage.transferTitle")}</b>
                <div className="flex items-center gap-2">
                  <select className="inp min-w-0 flex-1" value={transfer} onChange={(e) => setTransfer(e.target.value)} aria-label={t("enrollPage.targetClass")}>
                    <option value="">{t("enrollPage.pickClass")}</option>
                    {(classes.data ?? [])
                      .filter((c) => c.id !== classId)
                      .map((c) => (
                        <option key={c.id} value={c.id}>
                          {c.title}
                          {c.level ? ` · ${c.level}` : ""}
                          {c.capacity ? ` · ${num(c.enrollmentCount ?? 0)}/${num(c.capacity)}` : ""}
                        </option>
                      ))}
                  </select>
                  <button type="button" className="btn sec sm" disabled={busy || !transfer} onClick={() => void doTransfer()}>
                    {t("enrollPage.transfer")}
                  </button>
                </div>
              </div>
            ) : null}

            <div className="m-0 h-px border-0 bg-(--line-2)" />
            <div className="flex flex-col gap-2">
              <b className="sm">{t("billing.invoice")}</b>
              {inv && String(inv.status) !== "Void" ? (
                <div className="card s flex flex-col gap-2">
                  <div className="flex items-center gap-3 justify-between">
                    <b className="tabular-nums ltr">INV-{num(inv.id)}</b>
                    <StatusPill map={INVOICE_TONE} status={String(inv.status)} />
                  </div>
                  <dl className="kv">
                    <dt>{t("billing.amount")}</dt>
                    <dd>
                      <Money amount={inv.netAmount} currency={inv.currency} />
                      {inv.discountAmount ? <span className="xs mut">{t("billing.discountShort", { amount: num(inv.discountAmount) })}</span> : null}
                    </dd>
                    <dt>{t("billing.paid")}</dt>
                    <dd>
                      <Money amount={inv.paidAmount ?? 0} currency={inv.currency} />
                    </dd>
                    <dt>{t("billing.remaining")}</dt>
                    <dd>
                      <Money amount={inv.remainingAmount ?? inv.netAmount - (inv.paidAmount ?? 0)} currency={inv.currency} />
                    </dd>
                    <dt>{t("billing.dueDate")}</dt>
                    <dd>{fmtDayDate(inv.dueDate)}</dd>
                  </dl>
                  {(inv.payments ?? []).map((p) => (
                    <div key={p.id} className="flex items-center gap-3 justify-between xs">
                      <span>
                        {methodLabel(p.method)} · <span className="tabular-nums">{num(p.amount)}</span> · {fmtDayDate(p.paidAt)} {fmtTime(p.paidAt)}
                      </span>
                      <button type="button" className="btn ghost xs" onClick={() => void download(`Invoices/${inv.id}/payments/${p.id}/receipt.pdf`, `receipt-${p.id}.pdf`)}>
                        {t("billing.receipt")}
                      </button>
                    </div>
                  ))}
                  {OPEN_INV.has(String(inv.status)) ? (
                    pay ? (
                      <div className="flex flex-col gap-2 well">
                        <div className="fgrid">
                          <Field label={t("billing.amount")}>
                            <input className="inp tabular-nums" inputMode="numeric" value={pay.amount} onChange={(e) => setPay({ ...pay, amount: e.target.value })} />
                          </Field>
                          <Field label={t("billing.method")}>
                            <select className="inp" value={pay.method} onChange={(e) => setPay({ ...pay, method: e.target.value })}>
                              {Object.entries(PAYMENT_METHOD_KEYS).map(([k, v]) => (
                                <option key={k} value={k}>
                                  {t(v)}
                                </option>
                              ))}
                            </select>
                          </Field>
                        </div>
                        <Field label={t("billing.refNo")} optional>
                          <input className="inp ltr" value={pay.ref} onChange={(e) => setPay({ ...pay, ref: e.target.value })} maxLength={100} />
                        </Field>
                        <div className="flex items-center gap-2">
                          <button type="button" className="btn pri sm" disabled={busy} onClick={() => void recordPayment()}>
                            {t("billing.recordPayment")}
                          </button>
                          <button type="button" className="btn ghost sm" onClick={() => setPay(null)}>
                            {t("common.cancel")}
                          </button>
                        </div>
                      </div>
                    ) : discount ? (
                      <div className="flex flex-col gap-2 well">
                        <div className="fgrid">
                          <Field label={t("billing.discountAmount")}>
                            <input className="inp tabular-nums" inputMode="numeric" value={discount.amount} onChange={(e) => setDiscount({ ...discount, amount: e.target.value })} />
                          </Field>
                          <Field label={t("billing.reason")} optional>
                            <input className="inp" value={discount.reason} onChange={(e) => setDiscount({ ...discount, reason: e.target.value })} maxLength={200} />
                          </Field>
                        </div>
                        <div className="flex items-center gap-2">
                          <button type="button" className="btn pri sm" disabled={busy} onClick={() => void applyDiscount()}>
                            {t("billing.saveDiscount")}
                          </button>
                          <button type="button" className="btn ghost sm" onClick={() => setDiscount(null)}>
                            {t("common.cancel")}
                          </button>
                        </div>
                      </div>
                    ) : (
                      <div className="flex items-center flex-wrap gap-2">
                        <button type="button" className="btn pri sm" onClick={() => setPay({ amount: String(inv.remainingAmount ?? inv.netAmount), method: "Cash", ref: "" })}>
                          <Icon name="card" size="s" />
                          {t("billing.recordPayment")}
                        </button>
                        <button type="button" className="btn sec sm" onClick={() => setDiscount({ amount: String(inv.discountAmount || ""), reason: "" })}>
                          {t("billing.discount")}
                        </button>
                        {policy.data?.onlineGatewayEnabled ? (
                          <button type="button" className="btn sec sm" disabled={busy} onClick={() => void gateway()}>
                            {t("billing.gateway")}
                          </button>
                        ) : null}
                      </div>
                    )
                  ) : null}
                  <div className="flex items-center flex-wrap gap-2">
                    <button type="button" className="btn ghost xs" onClick={() => void download(`Invoices/${inv.id}/invoice.pdf`, `invoice-${inv.id}.pdf`)}>
                      <Icon name="download" size="s" />
                      {t("billing.invoicePdf")}
                    </button>
                    {String(inv.status) !== "Paid" ? (
                      <button type="button" className="btn ghost xs" style={{ color: "var(--bad)" }} disabled={busy} onClick={() => void voidInvoice()}>
                        {t("billing.void")}
                      </button>
                    ) : null}
                  </div>
                </div>
              ) : selected.status === "Active" || selected.status === "PendingPayment" ? (
                <button type="button" className="btn sec sm" style={{ alignSelf: "flex-start" }} disabled={busy} onClick={() => void issueInvoice()}>
                  <Icon name="receipt" size="s" />
                  {t("billing.issueTuition")}
                </button>
              ) : (
                <span className="xs mut">{t("billing.noActiveInvoice")}</span>
              )}
            </div>

            <div className="m-0 h-px border-0 bg-(--line-2)" />
            <div className="flex flex-col gap-2">
              <b className="sm">{t("enrollPage.history")}</b>
              {(audit.data ?? []).length ? (
                <ol className="flex flex-col gap-4">
                  {[...(audit.data ?? [])]
                    .sort((a, b) => b.changedAt.localeCompare(a.changedAt))
                    .map((c) => (
                      <li key={c.id} className="flex items-start gap-2">
                        <span style={{ width: 10, height: 10, borderRadius: "50%", marginTop: 7, background: `var(--${ENROLL_TONE[c.toStatus]?.[1] === "ok" ? "ok" : ENROLL_TONE[c.toStatus]?.[1] === "bad" ? "bad" : ENROLL_TONE[c.toStatus]?.[1] === "warn" ? "warn" : "navy"})` }} />
                        <span className="flex flex-col gap-3" style={{ gap: 0 }}>
                          <b className="sm">{statusFa(c.toStatus)}</b>
                          {c.note ? <span className="xs mut">{c.note}</span> : null}
                          <span className="xs faint">
                            {fmtDayDate(c.changedAt)} {fmtTime(c.changedAt)}
                          </span>
                        </span>
                      </li>
                    ))}
                </ol>
              ) : (
                <span className="xs mut">{audit.isLoading ? t("common.loading") : t("enrollPage.noChanges")}</span>
              )}
            </div>
          </>
        ) : null}
      </Drawer>
    </DashShell>
  );
}
