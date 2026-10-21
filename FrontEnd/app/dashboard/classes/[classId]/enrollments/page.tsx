"use client";

import { useParams, useRouter } from "next/navigation";
import { useMemo, useState } from "react";

import ClassHead from "@components/shell/ClassHead";
import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Av, Chips, ENROLL_TONE, Empty, ErrorNote, Field, INVOICE_TONE, Icon, Kpi, LoadingCards, Money, Pill, SearchBox, StatusPill, Tabs, cx } from "@components/ui/kit";
import { Drawer, Modal, useToast } from "@components/ui/overlay";
import { dayDateFa, fa, leftFa, timeFa } from "@lib/fa";
import { downloadApiFile } from "@lib/download";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import { ENROLLMENT_STATUS_LABELS, PAYMENT_METHOD_LABELS, type EnrollmentItem, type EnrollmentStatus, type InvoiceItem, type WaitlistEntryItem } from "@models/index";
import { useAppSelector } from "@store/index";

type ClassInfo = { id: number; title: string; capacity: number; enrollmentCount: number; level?: string };
type ClassLite = { id: number; title: string; level?: string; capacity?: number; enrollmentCount?: number };
type Student = { id: number | string; fullName: string; email: string };
type Change = { id: number; fromStatus?: string | null; toStatus: string; note?: string | null; changedAt: string };
type Tab = "en" | "wl";

const ACTIONS: Record<string, Array<[path: string, label: string, danger?: boolean]>> = {
  PendingPayment: [["activate", "فعال‌سازی"], ["drop", "انصراف", true]],
  Active: [["suspend", "تعلیق"], ["complete", "تکمیل دوره"], ["drop", "انصراف", true]],
  Suspended: [["resume", "بازگشت به فعال"], ["drop", "انصراف", true]],
};
const OPEN_INV = new Set(["Issued", "PartiallyPaid", "Overdue"]);
const statusFa = (s: string) => ENROLLMENT_STATUS_LABELS[s as EnrollmentStatus] ?? s;

export default function ClassEnrollmentsPage() {
  const params = useParams<{ classId: string }>();
  const classId = Number(params?.classId ?? 0);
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
  const [adding, setAdding] = useState<{ q: string; studentId: string; pending: boolean } | null>(null);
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
  const full = cls ? count("Active") + count("PendingPayment") >= cls.capacity : false;
  const enrolledIds = new Set(rows.filter((r) => ["Active", "PendingPayment", "Suspended"].includes(String(r.status))).map((r) => r.studentUserId));
  const pickStudents = (students.data ?? []).filter((s) => !enrolledIds.has(Number(s.id)) && (!adding?.q.trim() || s.fullName.includes(adding.q.trim()) || s.email.toLowerCase().includes(adding.q.trim().toLowerCase()))).slice(0, 30);
  const inv = selected ? invoiceOf.get(selected.id) : undefined;

  const refreshAll = () => {
    void enrollments.refetch();
    void waitlist.refetch();
    void invoices.refetch();
    void audit.refetch();
  };

  async function enroll(toWaitlist: boolean) {
    if (!adding?.studentId) return;
    const r = toWaitlist
      ? await run(`Classes/${classId}/waitlist`, "POST", { studentUserId: Number(adding.studentId) }, "به لیست انتظار اضافه شد")
      : await run(`Classes/${classId}/enroll`, "POST", { studentUserId: Number(adding.studentId), asPendingPayment: Boolean(policy.data?.activateOnPay) || adding.pending }, "ثبت‌نام انجام شد");
    if (r.ok) {
      setAdding(null);
      refreshAll();
    }
  }
  async function action(path: string, label: string) {
    if (!selected) return;
    if (path === "drop" && !window.confirm(`انصراف ${selected.studentName} ثبت شود؟`)) return;
    const r = await run<EnrollmentItem>(`Classes/enrollments/${selected.id}/${path}`, "POST", {}, `${label} ثبت شد`);
    if (r.ok) {
      if (r.data) setSelected(r.data);
      refreshAll();
    }
  }
  async function doTransfer() {
    if (!selected || !transfer) return;
    const r = await run(`Classes/enrollments/${selected.id}/transfer`, "POST", { targetClassId: Number(transfer) }, "انتقال انجام شد");
    if (r.ok) {
      setTransfer("");
      setSelected(null);
      refreshAll();
    }
  }
  async function issueInvoice() {
    if (!selected) return;
    const r = await run("Invoices", "POST", { enrollmentId: selected.id }, "فاکتور صادر شد");
    if (r.ok) void invoices.refetch();
  }
  async function recordPayment() {
    if (!inv || !pay) return;
    const amount = Number(pay.amount.replace(/[^\d]/g, ""));
    if (!amount) return toast("مبلغ را وارد کنید.", true);
    const r = await run(`Invoices/${inv.id}/payments`, "POST", { amount, method: pay.method, referenceCode: pay.ref.trim() || null }, "پرداخت ثبت شد");
    if (r.ok) {
      setPay(null);
      refreshAll();
    }
  }
  async function applyDiscount() {
    if (!inv || !discount) return;
    const r = await run(`Invoices/${inv.id}/discount`, "PUT", { discountAmount: Number(discount.amount.replace(/[^\d]/g, "")) || 0, reason: discount.reason.trim() || null }, "تخفیف ثبت شد");
    if (r.ok) {
      setDiscount(null);
      void invoices.refetch();
    }
  }
  async function voidInvoice() {
    if (!inv) return;
    const reason = window.prompt("دلیل باطل کردن فاکتور:");
    if (!reason?.trim()) return;
    const r = await run(`Invoices/${inv.id}/void`, "POST", { reason: reason.trim() }, (inv.paidAmount ?? 0) > 0 ? "فاکتور باطل و سند بستانکار ثبت شد" : "فاکتور باطل شد");
    if (r.ok) void invoices.refetch();
  }
  async function gateway() {
    if (!inv) return;
    const r = await run<{ sandboxPath: string }>(`Invoices/${inv.id}/gateway/start`, "POST", {});
    if (r.ok && r.data?.sandboxPath) router.push(r.data.sandboxPath);
  }
  async function cancelWaitlist(id: number) {
    const r = await run(`Waitlist/${id}/cancel`, "POST", {}, "از صف خارج شد");
    if (r.ok) void waitlist.refetch();
  }
  async function download(path: string, name: string) {
    if (!(await downloadApiFile(path, name))) toast("دانلود ممکن نشد.", true);
  }

  return (
    <DashShell title="ثبت‌نام‌ها" back={staff ? "/dashboard/classes" : "/dashboard"}>
      <ClassHead classId={classId} active="enrollments" />
      {!canView ? (
        <Empty icon="lock" title="این بخش برای پذیرش و استاد کلاس است" />
      ) : enrollments.isLoading ? (
        <LoadingCards n={3} />
      ) : enrollments.error ? (
        <ErrorNote onRetry={() => void enrollments.refetch()} />
      ) : (
        <>
          <div className="g" style={{ ["--c" as string]: 4, ["--ct" as string]: 4, ["--cm" as string]: 2 }}>
            <Kpi label="فعال" value={fa(count("Active"))} delta={cls ? `از ظرفیت ${fa(cls.capacity)}` : undefined} icon="users" tone="ok" />
            <Kpi label="در انتظار پرداخت" value={fa(count("PendingPayment"))} delta={policy.data?.activateOnPay ? "فعال‌سازی با پرداخت" : undefined} icon="card" tone="warn" />
            <Kpi label="لیست انتظار" value={fa(wl.length)} delta={`${fa(wl.filter((w) => w.status === "Offered").length)} پیشنهاد باز`} icon="clock" tone="navy" />
            <Kpi label="انصراف و انتقال" value={fa(count("Dropped") + count("TransferredOut"))} icon="door" />
          </div>

          <div className="row between wrap-r gap-s">
            <Tabs<Tab>
              items={[
                { value: "en", label: "ثبت‌نام‌ها", count: rows.length },
                { value: "wl", label: "لیست انتظار", count: wl.length },
              ]}
              value={tab}
              onChange={setTab}
              label="ثبت‌نام"
            />
            {staff ? (
              <button type="button" className="btn pri" onClick={() => setAdding({ q: "", studentId: "", pending: false })}>
                <Icon name="plus" size="s" />
                ثبت‌نام زبان‌آموز
              </button>
            ) : null}
          </div>

          {tab === "en" ? (
            <>
              <div className="toolbar">
                <SearchBox value={q} onChange={setQ} placeholder="نام یا ایمیل" className="search" />
                <Chips<string>
                  items={[{ value: "all", label: "همه", count: rows.length }, ...Object.keys(ENROLL_TONE).filter((s) => count(s)).map((s) => ({ value: s, label: ENROLL_TONE[s][0], count: count(s) }))]}
                  value={filter}
                  onChange={setFilter}
                  scroll
                  label="وضعیت"
                />
              </div>
              <DataTable
                rows={shown}
                rowKey={(r) => r.id}
                empty={<Empty icon="users" title="ثبت‌نامی با این فیلتر نیست" />}
                columns={[
                  {
                    header: "زبان‌آموز",
                    cell: (r) => (
                      <span className="row gap-s">
                        <Av name={r.studentName} size="s" />
                        <span className="col" style={{ gap: 0 }}>
                          <b className="sm">{r.studentName}</b>
                          <span className="xs mut ltr" style={{ textAlign: "start" }}>{r.studentEmail}</span>
                        </span>
                      </span>
                    ),
                  },
                  { header: "وضعیت", cell: (r) => <StatusPill map={ENROLL_TONE} status={String(r.status)} dot={r.status === "Active"} /> },
                  ...(staff
                    ? [
                        {
                          header: "فاکتور",
                          cell: (r: EnrollmentItem) => {
                            const i = invoiceOf.get(r.id);
                            return i ? <StatusPill map={INVOICE_TONE} status={String(i.status)} /> : <span className="xs mut">—</span>;
                          },
                        },
                      ]
                    : []),
                  { header: "تاریخ ثبت‌نام", cell: (r) => <span className="xs mut">{dayDateFa(r.enrolledAt)}</span> },
                  ...(staff
                    ? [
                        {
                          header: "",
                          end: true,
                          cell: (r: EnrollmentItem) => (
                            <button type="button" className="btn ghost xs" onClick={() => { setSelected(r); setTransfer(""); setPay(null); setDiscount(null); }}>
                              مدیریت
                            </button>
                          ),
                        },
                      ]
                    : []),
                ]}
              />
            </>
          ) : (
            <div className="col gap-s">
              {wl.length === 0 ? <Empty icon="clock" title="لیست انتظار خالی است" text="وقتی کلاس پر باشد، زبان‌آموزان جدید به صف اضافه می‌شوند و با آزاد شدن جا، پیشنهاد ۴۸ ساعته می‌گیرند." /> : null}
              {wl.map((w) => (
                <div key={w.id} className="card s row gap-m wrap-r">
                  <b className="num" style={{ fontSize: 20, color: "var(--faint)" }}>
                    {fa(w.position)}
                  </b>
                  <Av name={w.studentName ?? "?"} size="s" />
                  <span className="col grow" style={{ gap: 0, minWidth: 160 }}>
                    <b className="sm">{w.studentName}</b>
                    <span className="xs mut">{w.status === "Offered" ? `پیشنهاد داده شد · ${w.expiresAt ? `${leftFa(w.expiresAt)} مانده` : ""}` : `در صف از ${dayDateFa(w.queuedAt)}`}</span>
                  </span>
                  {w.status === "Offered" ? <Pill tone="warn">پیشنهاد باز</Pill> : <Pill tone="out">در صف</Pill>}
                  {staff ? (
                    <button type="button" className="btn ghost sm" disabled={busy} onClick={() => void cancelWaitlist(w.id)}>
                      خروج از صف
                    </button>
                  ) : null}
                </div>
              ))}
              <p className="xs mut">با آزاد شدن جا، به نفر اول صف خودکار پیشنهاد داده می‌شود.</p>
            </div>
          )}
        </>
      )}

      <Modal
        open={adding !== null}
        onClose={() => setAdding(null)}
        title={`ثبت‌نام در ${cls?.title ?? "کلاس"}`}
        footer={
          <>
            <button type="button" className="btn ghost" onClick={() => setAdding(null)}>
              انصراف
            </button>
            <button type="button" className="btn sec" disabled={busy || !adding?.studentId} onClick={() => void enroll(true)}>
              افزودن به لیست انتظار
            </button>
            <button type="button" className="btn pri" disabled={busy || !adding?.studentId || (full && !adding?.pending && !policy.data?.activateOnPay)} onClick={() => void enroll(false)}>
              ثبت‌نام
            </button>
          </>
        }
      >
        {adding ? (
          <div className="col gap-m">
            {full ? (
              <div className="note warn">
                <Icon name="alert" />
                <span className="sm">ظرفیت کلاس تکمیل است؛ زبان‌آموز را به لیست انتظار اضافه کنید.</span>
              </div>
            ) : null}
            <SearchBox value={adding.q} onChange={(v) => setAdding({ ...adding, q: v })} placeholder="جستجوی زبان‌آموز با نام یا ایمیل" autoFocus />
            <div className="col gap-xs" style={{ maxHeight: 280, overflow: "auto" }} role="radiogroup" aria-label="زبان‌آموز">
              {pickStudents.map((s) => (
                <button key={s.id} type="button" role="radio" aria-checked={adding.studentId === String(s.id)} className={cx("opt-c", adding.studentId === String(s.id) && "on")} style={{ minHeight: 48 }} onClick={() => setAdding({ ...adding, studentId: String(s.id) })}>
                  <span className="rad" />
                  <span className="col grow" style={{ gap: 0 }}>
                    <span className="sm">{s.fullName}</span>
                    <span className="xs mut ltr" style={{ textAlign: "start" }}>{s.email}</span>
                  </span>
                </button>
              ))}
              {pickStudents.length === 0 ? <p className="sm mut">زبان‌آموزی پیدا نشد. ابتدا از «کاربران» حساب بسازید.</p> : null}
            </div>
            {!policy.data?.activateOnPay ? (
              <label className="check sm">
                <input type="checkbox" checked={adding.pending} onChange={(e) => setAdding({ ...adding, pending: e.target.checked })} />
                ابتدا «در انتظار پرداخت»؛ با پرداخت فعال شود
              </label>
            ) : (
              <p className="xs mut">طبق سیاست مؤسسه، ثبت‌نام تا پرداخت کامل «در انتظار پرداخت» می‌ماند.</p>
            )}
          </div>
        ) : null}
      </Modal>

      <Drawer open={selected !== null} onClose={() => setSelected(null)} title={selected?.studentName ?? ""} sub={selected ? `${cls?.title ?? ""} · ${statusFa(String(selected.status))}` : undefined}>
        {selected ? (
          <>
            <div className="row wrap-r gap-s">
              <StatusPill map={ENROLL_TONE} status={String(selected.status)} dot={selected.status === "Active"} />
              <span className="xs mut">ثبت‌نام {dayDateFa(selected.enrolledAt)}{selected.activatedAt ? ` · فعال از ${dayDateFa(selected.activatedAt)}` : ""}</span>
            </div>
            {(ACTIONS[String(selected.status)] ?? []).length ? (
              <div className="col gap-s">
                <b className="sm">تغییر وضعیت</b>
                <div className="row wrap-r gap-s">
                  {(ACTIONS[String(selected.status)] ?? []).map(([path, label, danger]) => (
                    <button key={path} type="button" className={cx("btn sm", danger ? "bad-o" : "sec")} disabled={busy} onClick={() => void action(path, label)}>
                      {label}
                    </button>
                  ))}
                </div>
              </div>
            ) : null}
            {selected.status === "Active" ? (
              <div className="col gap-s">
                <b className="sm">انتقال به کلاس دیگر</b>
                <div className="row gap-s">
                  <select className="inp grow" value={transfer} onChange={(e) => setTransfer(e.target.value)} aria-label="کلاس مقصد">
                    <option value="">انتخاب کلاس</option>
                    {(classes.data ?? [])
                      .filter((c) => c.id !== classId)
                      .map((c) => (
                        <option key={c.id} value={c.id}>
                          {c.title}
                          {c.level ? ` · ${c.level}` : ""}
                          {c.capacity ? ` · ${fa(c.enrollmentCount ?? 0)}/${fa(c.capacity)}` : ""}
                        </option>
                      ))}
                  </select>
                  <button type="button" className="btn sec sm" disabled={busy || !transfer} onClick={() => void doTransfer()}>
                    انتقال
                  </button>
                </div>
              </div>
            ) : null}

            <div className="hr" />
            <div className="col gap-s">
              <b className="sm">فاکتور</b>
              {inv && String(inv.status) !== "Void" ? (
                <div className="card s col gap-s">
                  <div className="row between">
                    <b className="num ltr">INV-{fa(inv.id)}</b>
                    <StatusPill map={INVOICE_TONE} status={String(inv.status)} />
                  </div>
                  <dl className="kv">
                    <dt>مبلغ</dt>
                    <dd>
                      <Money amount={inv.netAmount} currency={inv.currency} />
                      {inv.discountAmount ? <span className="xs mut"> (تخفیف {fa(inv.discountAmount)})</span> : null}
                    </dd>
                    <dt>پرداخت‌شده</dt>
                    <dd>
                      <Money amount={inv.paidAmount ?? 0} currency={inv.currency} />
                    </dd>
                    <dt>مانده</dt>
                    <dd>
                      <Money amount={inv.remainingAmount ?? inv.netAmount - (inv.paidAmount ?? 0)} currency={inv.currency} />
                    </dd>
                    <dt>سررسید</dt>
                    <dd>{dayDateFa(inv.dueDate)}</dd>
                  </dl>
                  {(inv.payments ?? []).map((p) => (
                    <div key={p.id} className="row between xs">
                      <span>
                        {PAYMENT_METHOD_LABELS[p.method as keyof typeof PAYMENT_METHOD_LABELS] ?? (p.method === "OnlineGateway" ? "درگاه آنلاین" : p.method)} · <span className="num">{fa(p.amount)}</span> · {dayDateFa(p.paidAt)} {timeFa(p.paidAt)}
                      </span>
                      <button type="button" className="btn ghost xs" onClick={() => void download(`Invoices/${inv.id}/payments/${p.id}/receipt.pdf`, `receipt-${p.id}.pdf`)}>
                        رسید
                      </button>
                    </div>
                  ))}
                  {OPEN_INV.has(String(inv.status)) ? (
                    pay ? (
                      <div className="col gap-s well">
                        <div className="fgrid">
                          <Field label="مبلغ">
                            <input className="inp num" inputMode="numeric" value={pay.amount} onChange={(e) => setPay({ ...pay, amount: e.target.value })} />
                          </Field>
                          <Field label="روش">
                            <select className="inp" value={pay.method} onChange={(e) => setPay({ ...pay, method: e.target.value })}>
                              {Object.entries(PAYMENT_METHOD_LABELS).map(([k, v]) => (
                                <option key={k} value={k}>
                                  {v}
                                </option>
                              ))}
                            </select>
                          </Field>
                        </div>
                        <Field label="شمارهٔ پیگیری" optional>
                          <input className="inp ltr" value={pay.ref} onChange={(e) => setPay({ ...pay, ref: e.target.value })} maxLength={100} />
                        </Field>
                        <div className="row gap-s">
                          <button type="button" className="btn pri sm" disabled={busy} onClick={() => void recordPayment()}>
                            ثبت پرداخت
                          </button>
                          <button type="button" className="btn ghost sm" onClick={() => setPay(null)}>
                            انصراف
                          </button>
                        </div>
                      </div>
                    ) : discount ? (
                      <div className="col gap-s well">
                        <div className="fgrid">
                          <Field label="مبلغ تخفیف">
                            <input className="inp num" inputMode="numeric" value={discount.amount} onChange={(e) => setDiscount({ ...discount, amount: e.target.value })} />
                          </Field>
                          <Field label="دلیل" optional>
                            <input className="inp" value={discount.reason} onChange={(e) => setDiscount({ ...discount, reason: e.target.value })} maxLength={200} />
                          </Field>
                        </div>
                        <div className="row gap-s">
                          <button type="button" className="btn pri sm" disabled={busy} onClick={() => void applyDiscount()}>
                            ثبت تخفیف
                          </button>
                          <button type="button" className="btn ghost sm" onClick={() => setDiscount(null)}>
                            انصراف
                          </button>
                        </div>
                      </div>
                    ) : (
                      <div className="row wrap-r gap-s">
                        <button type="button" className="btn pri sm" onClick={() => setPay({ amount: String(inv.remainingAmount ?? inv.netAmount), method: "Cash", ref: "" })}>
                          <Icon name="card" size="s" />
                          ثبت پرداخت
                        </button>
                        <button type="button" className="btn sec sm" onClick={() => setDiscount({ amount: String(inv.discountAmount || ""), reason: "" })}>
                          تخفیف
                        </button>
                        {policy.data?.onlineGatewayEnabled ? (
                          <button type="button" className="btn sec sm" disabled={busy} onClick={() => void gateway()}>
                            درگاه آنلاین
                          </button>
                        ) : null}
                      </div>
                    )
                  ) : null}
                  <div className="row wrap-r gap-s">
                    <button type="button" className="btn ghost xs" onClick={() => void download(`Invoices/${inv.id}/invoice.pdf`, `invoice-${inv.id}.pdf`)}>
                      <Icon name="download" size="s" />
                      PDF فاکتور
                    </button>
                    {String(inv.status) !== "Paid" ? (
                      <button type="button" className="btn ghost xs" style={{ color: "var(--bad)" }} disabled={busy} onClick={() => void voidInvoice()}>
                        باطل کردن
                      </button>
                    ) : null}
                  </div>
                </div>
              ) : selected.status === "Active" || selected.status === "PendingPayment" ? (
                <button type="button" className="btn sec sm" style={{ alignSelf: "flex-start" }} disabled={busy} onClick={() => void issueInvoice()}>
                  <Icon name="receipt" size="s" />
                  صدور فاکتور شهریه
                </button>
              ) : (
                <span className="xs mut">فاکتور فعالی ندارد.</span>
              )}
            </div>

            <div className="hr" />
            <div className="col gap-s">
              <b className="sm">تاریخچهٔ وضعیت</b>
              {(audit.data ?? []).length ? (
                <ol className="col gap-m">
                  {[...(audit.data ?? [])]
                    .sort((a, b) => b.changedAt.localeCompare(a.changedAt))
                    .map((c) => (
                      <li key={c.id} className="row top gap-s">
                        <span style={{ width: 10, height: 10, borderRadius: "50%", marginTop: 7, background: `var(--${ENROLL_TONE[c.toStatus]?.[1] === "ok" ? "ok" : ENROLL_TONE[c.toStatus]?.[1] === "bad" ? "bad" : ENROLL_TONE[c.toStatus]?.[1] === "warn" ? "warn" : "navy"})` }} />
                        <span className="col" style={{ gap: 0 }}>
                          <b className="sm">{statusFa(c.toStatus)}</b>
                          {c.note ? <span className="xs mut">{c.note}</span> : null}
                          <span className="xs faint">
                            {dayDateFa(c.changedAt)} {timeFa(c.changedAt)}
                          </span>
                        </span>
                      </li>
                    ))}
                </ol>
              ) : (
                <span className="xs mut">{audit.isLoading ? "در حال بارگذاری…" : "تغییری ثبت نشده است."}</span>
              )}
            </div>
          </>
        ) : null}
      </Drawer>
    </DashShell>
  );
}
