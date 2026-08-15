"use client";

import Link from "next/link";
import { FormEvent, useMemo, useState } from "react";
import { useParams } from "next/navigation";

import Button from "@components/atoms/Button";
import DashboardLayout from "@components/templates/DashboardLayout";
import {
  ENROLLMENT_STATUS_LABELS,
  ENROLLMENT_STATUSES,
  INVOICE_STATUS_LABELS,
  PAYMENT_METHOD_LABELS,
  WAITLIST_STATUS_LABELS,
  type ClassItem,
  type EnrollmentItem,
  type EnrollmentStatus,
  type InvoiceItem,
  type InvoiceStatus,
  type WaitlistEntryItem,
  type WaitlistStatus,
} from "@models/index";
import { browserApiBaseUrl } from "@lib/api";
import { formatJalaliDate } from "@lib/jalali";
import { hasStaffAccess } from "@lib/utils";
import { useCUDDataMutation, useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

type StudentOption = {
  id: number | string;
  fullName: string;
  email: string;
  role?: string;
};

function waitlistLabel(status: string) {
  return WAITLIST_STATUS_LABELS[status as WaitlistStatus] ?? status;
}

function statusLabel(status: string) {
  return (
    ENROLLMENT_STATUS_LABELS[status as EnrollmentStatus] ?? status
  );
}

function invoiceStatusLabel(status: string) {
  return INVOICE_STATUS_LABELS[status as InvoiceStatus] ?? status;
}

function formatIrr(amount: number) {
  return `${new Intl.NumberFormat("fa-IR").format(amount)} ریال`;
}

function actionsFor(status: string): Array<{
  key: string;
  label: string;
  path: string;
  variant?: "primary" | "outline" | "danger";
}> {
  switch (status) {
    case "PendingPayment":
      return [
        { key: "activate", label: "فعال‌سازی", path: "activate" },
        { key: "drop", label: "انصراف", path: "drop", variant: "danger" },
      ];
    case "Active":
      return [
        {
          key: "suspend",
          label: "تعلیق",
          path: "suspend",
          variant: "outline",
        },
        { key: "complete", label: "تکمیل", path: "complete", variant: "outline" },
        { key: "drop", label: "انصراف", path: "drop", variant: "danger" },
      ];
    case "Suspended":
      return [
        { key: "resume", label: "بازگشت به فعال", path: "resume" },
        { key: "drop", label: "انصراف", path: "drop", variant: "danger" },
      ];
    default:
      return [];
  }
}

export default function ClassEnrollmentsPage() {
  const params = useParams();
  const classId = String(params.classId ?? "");
  const role = useAppSelector((s) => s.auth.role);
  const canMutate = hasStaffAccess(role);
  const canView =
    canMutate || role === "Teacher";

  const [statusFilter, setStatusFilter] = useState<string>("");
  const [studentUserId, setStudentUserId] = useState("");
  const [asPendingPayment, setAsPendingPayment] = useState(false);
  const [message, setMessage] = useState("");
  const [busyId, setBusyId] = useState<string | null>(null);

  const enrollmentsUrl = statusFilter
    ? `Classes/${classId}/enrollments?status=${encodeURIComponent(statusFilter)}`
    : `Classes/${classId}/enrollments`;

  const { data: classData } = useGetData<ClassItem>({
    url: `Classes/${classId}`,
    id: classId,
    skip: !classId,
  });
  const { data: enrollmentsData, refetch, isLoading } = useGetData<
    EnrollmentItem[]
  >({
    url: enrollmentsUrl,
    id: `${classId}-${statusFilter || "all"}`,
    skip: !classId || !canView,
  });
  const { data: allEnrollmentsData, refetch: refetchAll } = useGetData<EnrollmentItem[]>({
    url: `Classes/${classId}/enrollments`,
    id: `${classId}-all-ids`,
    skip: !classId || !canMutate,
  });
  const { data: waitlistData, refetch: refetchWaitlist } = useGetData<WaitlistEntryItem[]>({
    url: `Classes/${classId}/waitlist`,
    id: `${classId}-waitlist`,
    skip: !classId || !canView,
  });
  const { data: invoicesData, refetch: refetchInvoices } = useGetData<InvoiceItem[]>({
    url: `Invoices?classId=${encodeURIComponent(classId)}`,
    id: `${classId}-invoices`,
    skip: !classId || !canMutate,
  });
  const { data: billingPolicyData } = useGetData<{
    activateOnPay: boolean;
    onlineGatewayEnabled: boolean;
  }>({
    url: "Invoices/billing-policy",
    id: "billing-policy",
    skip: !canMutate,
  });
  const { data: studentsData } = useGetData<StudentOption[]>({
    url: "Users?role=Student",
    id: "students",
    skip: !canMutate,
  });
  const { data: allClassesData } = useGetData<ClassItem[]>({
    url: "Classes",
    id: "all-classes-transfer",
    skip: !canMutate,
  });
  const [cud, { isLoading: saving }] = useCUDDataMutation();
  const [transferTargetByRow, setTransferTargetByRow] = useState<
    Record<number, string>
  >({});
  const [payAmountByInvoice, setPayAmountByInvoice] = useState<
    Record<number, string>
  >({});
  const [payMethodByInvoice, setPayMethodByInvoice] = useState<
    Record<number, string>
  >({});
  const [payRefByInvoice, setPayRefByInvoice] = useState<Record<number, string>>(
    {}
  );
  const [discountAmountByInvoice, setDiscountAmountByInvoice] = useState<
    Record<number, string>
  >({});
  const [discountReasonByInvoice, setDiscountReasonByInvoice] = useState<
    Record<number, string>
  >({});
  const [voidReasonByInvoice, setVoidReasonByInvoice] = useState<
    Record<number, string>
  >({});

  const cls = classData?.data;
  const enrollments = Array.isArray(enrollmentsData?.data)
    ? enrollmentsData.data
    : [];
  const waitlist = Array.isArray(waitlistData?.data) ? waitlistData.data : [];
  const invoices = Array.isArray(invoicesData?.data) ? invoicesData.data : [];
  const activateOnPay = !!billingPolicyData?.data?.activateOnPay;
  const onlineGatewayEnabled = !!billingPolicyData?.data?.onlineGatewayEnabled;
  const invoiceByEnrollment = useMemo(() => {
    const map = new Map<number, InvoiceItem>();
    const sorted = [...invoices].sort((a, b) => b.id - a.id);
    for (const invoice of sorted) {
      if (invoice.enrollmentId == null) continue;
      const existing = map.get(invoice.enrollmentId);
      if (!existing) {
        map.set(invoice.enrollmentId, invoice);
        continue;
      }
      // Prefer non-void open invoice over a voided one.
      if (existing.status === "Void" && invoice.status !== "Void")
        map.set(invoice.enrollmentId, invoice);
    }
    return map;
  }, [invoices]);
  const activeCount = cls?.enrollmentCount ?? cls?.studentCount ?? 0;
  const capacity = cls?.capacity ?? 10;
  const isAtCapacity = activeCount >= capacity;
  const students = useMemo(() => {
    const list = Array.isArray(studentsData?.data) ? studentsData.data : [];
    return list.filter((s) => (s.role ?? "Student") === "Student");
  }, [studentsData]);

  const enrolledStudentIds = useMemo(() => {
    const source = Array.isArray(allEnrollmentsData?.data)
      ? allEnrollmentsData.data
      : enrollments;
    return new Set(source.map((e) => Number(e.studentUserId)));
  }, [allEnrollmentsData, enrollments]);
  const waitlistedStudentIds = useMemo(
    () => new Set(waitlist.map((w) => Number(w.studentUserId))),
    [waitlist]
  );
  const availableStudents = students.filter(
    (s) =>
      !enrolledStudentIds.has(Number(s.id)) &&
      !waitlistedStudentIds.has(Number(s.id))
  );
  const transferTargets = useMemo(() => {
    const list = Array.isArray(allClassesData?.data) ? allClassesData.data : [];
    return list.filter((c) => String(c.id) !== classId);
  }, [allClassesData, classId]);

  async function onEnroll(e: FormEvent) {
    e.preventDefault();
    setMessage("");
    if (!studentUserId) {
      setMessage("دانش‌آموز را انتخاب کنید");
      return;
    }
    const result = await cud({
      url: `Classes/${classId}/enroll`,
      method: "POST",
      body: {
        studentUserId: Number(studentUserId),
        asPendingPayment: activateOnPay || asPendingPayment,
      },
      id: classId,
    });
    if ("data" in result && result.data?.isSuccess) {
      setStudentUserId("");
      setAsPendingPayment(false);
      setMessage(
        activateOnPay
          ? "ثبت‌نام در انتظار پرداخت ذخیره شد"
          : "ثبت‌نام ذخیره شد"
      );
      await refetch();
      await refetchAll();
    } else {
      const err = "data" in result ? result.data?.error : null;
      setMessage(
        err ||
          (isAtCapacity
            ? "کلاس پر است — از «افزودن به صف» استفاده کنید."
            : "ثبت‌نام ناموفق بود")
      );
    }
  }

  async function onJoinWaitlist(e: FormEvent) {
    e.preventDefault();
    setMessage("");
    if (!studentUserId) {
      setMessage("دانش‌آموز را انتخاب کنید");
      return;
    }
    const result = await cud({
      url: `Classes/${classId}/waitlist`,
      method: "POST",
      body: { studentUserId: Number(studentUserId) },
      id: classId,
    });
    if ("data" in result && result.data?.isSuccess) {
      setStudentUserId("");
      setMessage("به صف انتظار اضافه شد");
      await refetchWaitlist();
    } else {
      const err = "data" in result ? result.data?.error : null;
      setMessage(err || "افزودن به صف ناموفق بود");
    }
  }

  async function cancelWaitlist(entryId: number) {
    setMessage("");
    setBusyId(`wl-${entryId}`);
    try {
      const result = await cud({
        url: `Waitlist/${entryId}/cancel`,
        method: "POST",
        body: {},
        id: classId,
      });
      if ("data" in result && result.data?.isSuccess) {
        await refetchWaitlist();
      } else {
        const err = "data" in result ? result.data?.error : null;
        setMessage(err || "لغو صف ناموفق بود");
      }
    } finally {
      setBusyId(null);
    }
  }

  async function runAction(enrollmentId: number, path: string) {
    setMessage("");
    setBusyId(`${enrollmentId}-${path}`);
    try {
      const result = await cud({
        url: `Classes/enrollments/${enrollmentId}/${path}`,
        method: "POST",
        body: {},
        id: classId,
      });
      if ("data" in result && result.data?.isSuccess) {
        await refetch();
        await refetchAll();
        await refetchWaitlist();
      } else {
        const err = "data" in result ? result.data?.error : null;
        setMessage(err || "تغییر وضعیت ناموفق بود");
      }
    } finally {
      setBusyId(null);
    }
  }

  async function onTransfer(enrollmentId: number) {
    const targetClassId = transferTargetByRow[enrollmentId];
    if (!targetClassId) {
      setMessage("کلاس مقصد را انتخاب کنید");
      return;
    }
    setMessage("");
    setBusyId(`${enrollmentId}-transfer`);
    try {
      const result = await cud({
        url: `Classes/enrollments/${enrollmentId}/transfer`,
        method: "POST",
        body: { targetClassId: Number(targetClassId) },
        id: classId,
      });
      if ("data" in result && result.data?.isSuccess) {
        setTransferTargetByRow((prev) => {
          const next = { ...prev };
          delete next[enrollmentId];
          return next;
        });
        setMessage("انتقال با موفقیت انجام شد");
        await refetch();
        await refetchAll();
        await refetchWaitlist();
      } else {
        const err = "data" in result ? result.data?.error : null;
        setMessage(err || "انتقال ناموفق بود");
      }
    } finally {
      setBusyId(null);
    }
  }

  async function onIssueInvoice(enrollmentId: number) {
    setMessage("");
    setBusyId(`${enrollmentId}-invoice`);
    try {
      const result = await cud({
        url: "Invoices",
        method: "POST",
        body: { enrollmentId },
        id: classId,
      });
      if ("data" in result && result.data?.isSuccess) {
        setMessage("فاکتور صادر شد");
        await refetchInvoices();
      } else {
        const err = "data" in result ? result.data?.error : null;
        setMessage(err || "صدور فاکتور ناموفق بود");
      }
    } finally {
      setBusyId(null);
    }
  }

  async function onRecordPayment(invoice: InvoiceItem) {
    const remaining = invoice.remainingAmount ?? invoice.netAmount;
    const amount = Number(payAmountByInvoice[invoice.id] ?? remaining);
    const method = payMethodByInvoice[invoice.id] || "Cash";
    if (!Number.isFinite(amount) || amount <= 0) {
      setMessage("مبلغ پرداخت باید بزرگ‌تر از صفر باشد.");
      return;
    }
    setMessage("");
    setBusyId(`${invoice.id}-pay`);
    try {
      const result = await cud({
        url: `Invoices/${invoice.id}/payments`,
        method: "POST",
        body: {
          amount,
          method,
          referenceCode: payRefByInvoice[invoice.id] || null,
        },
        id: classId,
      });
      if ("data" in result && result.data?.isSuccess) {
        setMessage("رسید پرداخت ثبت شد");
        setPayAmountByInvoice((prev) => {
          const next = { ...prev };
          delete next[invoice.id];
          return next;
        });
        setPayRefByInvoice((prev) => {
          const next = { ...prev };
          delete next[invoice.id];
          return next;
        });
        await refetchInvoices();
      } else {
        const err = "data" in result ? result.data?.error : null;
        setMessage(err || "ثبت پرداخت ناموفق بود");
      }
    } finally {
      setBusyId(null);
    }
  }

  async function onApplyDiscount(invoice: InvoiceItem) {
    const amount = Number(
      discountAmountByInvoice[invoice.id] ?? String(invoice.discountAmount ?? 0)
    );
    if (!Number.isFinite(amount) || amount < 0) {
      setMessage("مبلغ تخفیف نمی‌تواند منفی باشد.");
      return;
    }
    setMessage("");
    setBusyId(`${invoice.id}-discount`);
    try {
      const result = await cud({
        url: `Invoices/${invoice.id}/discount`,
        method: "PUT",
        body: {
          discountAmount: amount,
          reason: discountReasonByInvoice[invoice.id] || null,
        },
        id: classId,
      });
      if ("data" in result && result.data?.isSuccess) {
        setMessage("تخفیف ثبت شد");
        setDiscountReasonByInvoice((prev) => {
          const next = { ...prev };
          delete next[invoice.id];
          return next;
        });
        await refetchInvoices();
      } else {
        const err = "data" in result ? result.data?.error : null;
        setMessage(err || "ثبت تخفیف ناموفق بود");
      }
    } finally {
      setBusyId(null);
    }
  }

  async function onVoidInvoice(invoice: InvoiceItem) {
    const reason = (voidReasonByInvoice[invoice.id] ?? "").trim();
    if (!reason) {
      setMessage("دلیل ابطال الزامی است.");
      return;
    }
    setMessage("");
    setBusyId(`${invoice.id}-void`);
    try {
      const result = await cud({
        url: `Invoices/${invoice.id}/void`,
        method: "POST",
        body: { reason },
        id: classId,
      });
      if ("data" in result && result.data?.isSuccess) {
        setMessage(
          (invoice.paidAmount ?? 0) > 0
            ? "فاکتور باطل شد و credit note ثبت شد"
            : "فاکتور باطل شد"
        );
        setVoidReasonByInvoice((prev) => {
          const next = { ...prev };
          delete next[invoice.id];
          return next;
        });
        await refetchInvoices();
      } else {
        const err = "data" in result ? result.data?.error : null;
        setMessage(err || "ابطال فاکتور ناموفق بود");
      }
    } finally {
      setBusyId(null);
    }
  }

  async function onStartGateway(invoice: InvoiceItem) {
    setMessage("");
    setBusyId(`${invoice.id}-gateway`);
    try {
      const result = await cud({
        url: `Invoices/${invoice.id}/gateway/start`,
        method: "POST",
        body: {},
        id: classId,
      });
      if ("data" in result && result.data?.isSuccess && result.data.data) {
        const path = (result.data.data as { sandboxPath?: string }).sandboxPath;
        if (path) {
          window.location.href = path;
          return;
        }
        setMessage("مسیر sandbox برنگشت.");
      } else {
        const err = "data" in result ? result.data?.error : null;
        setMessage(err || "شروع درگاه ناموفق بود");
      }
    } finally {
      setBusyId(null);
    }
  }

  async function downloadReceipt(invoiceId: number, paymentId: number) {
    setMessage("");
    setBusyId(`${paymentId}-receipt`);
    try {
      const res = await fetch(
        `${browserApiBaseUrl}/Invoices/${invoiceId}/payments/${paymentId}/receipt.pdf`,
        { credentials: "include" }
      );
      if (!res.ok) {
        setMessage("دانلود رسید ناموفق بود.");
        return;
      }
      const blob = await res.blob();
      const url = URL.createObjectURL(blob);
      const a = document.createElement("a");
      a.href = url;
      a.download = `receipt-${paymentId}.pdf`;
      document.body.appendChild(a);
      a.click();
      a.remove();
      URL.revokeObjectURL(url);
      setMessage("رسید دانلود شد.");
    } catch {
      setMessage("خطا در دانلود رسید.");
    } finally {
      setBusyId(null);
    }
  }

  async function downloadInvoice(invoiceId: number) {
    setMessage("");
    setBusyId(`${invoiceId}-invoice-pdf`);
    try {
      const res = await fetch(
        `${browserApiBaseUrl}/Invoices/${invoiceId}/invoice.pdf`,
        { credentials: "include" }
      );
      if (!res.ok) {
        setMessage("دانلود فاکتور ناموفق بود.");
        return;
      }
      const blob = await res.blob();
      const url = URL.createObjectURL(blob);
      const a = document.createElement("a");
      a.href = url;
      a.download = `invoice-${invoiceId}.pdf`;
      document.body.appendChild(a);
      a.click();
      a.remove();
      URL.revokeObjectURL(url);
      setMessage("فاکتور دانلود شد.");
    } catch {
      setMessage("خطا در دانلود فاکتور.");
    } finally {
      setBusyId(null);
    }
  }

  if (!canView) {
    return (
      <DashboardLayout title="ثبت‌نام کلاس">
        <p className="text-sm text-[var(--color-ink-muted)]">
          دسترسی به این صفحه ندارید.
        </p>
      </DashboardLayout>
    );
  }

  return (
    <DashboardLayout title="ثبت‌نام کلاس">
      <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
        <div>
          <p className="font-medium text-[var(--color-ink)]">
            {cls?.title ?? `کلاس #${classId}`}
          </p>
          <p className="text-sm text-[var(--color-ink-muted)]">
            {cls?.level ? `${cls.level} · ` : ""}
            فعال: {cls?.enrollmentCount ?? cls?.studentCount ?? "—"}
            {cls?.capacity != null ? ` / ${cls.capacity}` : ""}
            {cls?.termName ? ` · ${cls.termName}` : ""}
          </p>
        </div>
        <Link href="/dashboard/classes">
          <Button size="sm" variant="outline">
            بازگشت به کلاس‌ها
          </Button>
        </Link>
      </div>

      {canMutate ? (
        <div className="mb-6 space-y-3">
          {isAtCapacity ? (
            <p className="text-sm text-[var(--color-ink-muted)]">
              ظرفیت کلاس پر است ({activeCount}/{capacity}). ثبت‌نام مستقیم فقط
              برای PendingPayment ممکن است؛ برای دانش‌آموز جدید از صف استفاده
              کنید.
            </p>
          ) : null}
          <form
            onSubmit={onEnroll}
            className="grid gap-3 rounded-xl border border-[var(--color-border)] bg-white p-4 md:grid-cols-[1fr_auto_auto]"
          >
            <label className="flex w-full flex-col gap-1.5 text-sm">
              <span className="font-medium text-[var(--color-ink)]">دانش‌آموز</span>
              <select
                className="w-full rounded-lg border border-[var(--color-border)] bg-white px-3 py-2"
                value={studentUserId}
                onChange={(e) => setStudentUserId(e.target.value)}
                required
              >
                <option value="">انتخاب کنید</option>
                {availableStudents.map((s) => (
                  <option key={String(s.id)} value={String(s.id)}>
                    {s.fullName} ({s.email})
                  </option>
                ))}
              </select>
            </label>
            <label className="flex items-end gap-2 pb-2 text-sm">
              <input
                type="checkbox"
                checked={activateOnPay || asPendingPayment}
                onChange={(e) => setAsPendingPayment(e.target.checked)}
                disabled={activateOnPay || (isAtCapacity && !asPendingPayment)}
              />
              <span>
                {activateOnPay
                  ? "PendingPayment تا پرداخت کامل"
                  : "ابتدا PendingPayment"}
              </span>
            </label>
            <div className="flex items-end gap-2">
              <Button
                type="submit"
                disabled={
                  saving ||
                  !studentUserId ||
                  (isAtCapacity && !activateOnPay && !asPendingPayment)
                }
              >
                ثبت‌نام
              </Button>
              {isAtCapacity ? (
                <Button
                  type="button"
                  variant="outline"
                  disabled={saving || !studentUserId}
                  onClick={() => void onJoinWaitlist({ preventDefault() {} } as FormEvent)}
                >
                  افزودن به صف
                </Button>
              ) : null}
            </div>
          </form>
        </div>
      ) : null}

      <div className="mb-4 flex flex-wrap items-center gap-3">
        <label className="flex items-center gap-2 text-sm">
          <span className="font-medium text-[var(--color-ink)]">فیلتر وضعیت</span>
          <select
            className="rounded-lg border border-[var(--color-border)] bg-white px-3 py-2"
            value={statusFilter}
            onChange={(e) => setStatusFilter(e.target.value)}
          >
            <option value="">همه</option>
            {ENROLLMENT_STATUSES.map((s) => (
              <option key={s} value={s}>
                {statusLabel(s)}
              </option>
            ))}
          </select>
        </label>
      </div>

      {message ? (
        <p className="mb-3 text-sm text-[var(--color-ink-muted)]">{message}</p>
      ) : null}

      {isLoading ? (
        <p className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
      ) : enrollments.length === 0 ? (
        <p className="text-sm text-[var(--color-ink-muted)]">
          ثبت‌نامی با این فیلتر نیست.
        </p>
      ) : (
        <div className="space-y-2">
          {enrollments.map((row) => {
            const mapped = invoiceByEnrollment.get(row.id);
            const invoice =
              mapped && mapped.status !== "Void" ? mapped : undefined;
            const voidedOnly =
              !!mapped && mapped.status === "Void" && !invoice;
            const canIssue =
              (!mapped || mapped.status === "Void") &&
              (row.status === "Active" || row.status === "PendingPayment");
            const canPay =
              !!invoice &&
              (invoice.status === "Issued" ||
                invoice.status === "PartiallyPaid" ||
                invoice.status === "Overdue");
            const canDiscount = canPay;
            const canVoid =
              !!invoice &&
              invoice.status !== "Void" &&
              invoice.status !== "Draft";
            const remaining =
              invoice?.remainingAmount ??
              (invoice ? invoice.netAmount - (invoice.paidAmount ?? 0) : 0);
            return (
            <div
              key={row.id}
              className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[var(--color-border)] bg-white p-4"
            >
              <div>
                <p className="font-medium">{row.studentName}</p>
                <p className="text-sm text-[var(--color-ink-muted)]">
                  {row.studentEmail} · {statusLabel(row.status)}
                  {row.notes ? ` · ${row.notes}` : ""}
                  {invoice
                    ? ` · فاکتور ${invoiceStatusLabel(String(invoice.status))} ${formatIrr(invoice.netAmount)}${
                        invoice.discountAmount > 0
                          ? ` (تخفیف ${formatIrr(invoice.discountAmount)})`
                          : ""
                      } · صدور ${formatJalaliDate(invoice.issueDate)} · سررسید ${formatJalaliDate(invoice.dueDate)}${
                        invoice.status === "Paid"
                          ? ""
                          : ` · مانده ${formatIrr(remaining)}`
                      }`
                    : voidedOnly
                      ? " · فاکتور باطل‌شده"
                      : ""}
                </p>
                {canMutate && invoice?.payments && invoice.payments.length > 0 ? (
                  <div className="mt-2 flex flex-wrap gap-2">
                    {invoice.payments.map((payment) => (
                      <Button
                        key={payment.id}
                        size="sm"
                        variant="outline"
                        disabled={busyId === `${payment.id}-receipt`}
                        onClick={() => void downloadReceipt(invoice.id, payment.id)}
                      >
                        دانلود رسید
                        {invoice.payments && invoice.payments.length > 1
                          ? ` #${payment.id}`
                          : ""}
                      </Button>
                    ))}
                  </div>
                ) : null}
              </div>
              {canMutate ? (
                <div className="flex flex-wrap items-center gap-2">
                  {invoice ? (
                    <Button
                      size="sm"
                      variant="outline"
                      disabled={busyId === `${invoice.id}-invoice-pdf`}
                      onClick={() => void downloadInvoice(invoice.id)}
                    >
                      دانلود فاکتور
                    </Button>
                  ) : null}
                  {canIssue ? (
                    <Button
                      size="sm"
                      variant="outline"
                      disabled={busyId === `${row.id}-invoice`}
                      onClick={() => void onIssueInvoice(row.id)}
                    >
                      صدور فاکتور
                    </Button>
                  ) : null}
                  {canDiscount && invoice ? (
                    <>
                      <input
                        className="w-28 rounded-lg border border-[var(--color-border)] bg-white px-2 py-1.5 text-sm"
                        type="number"
                        min={0}
                        step="1"
                        placeholder="تخفیف"
                        value={
                          discountAmountByInvoice[invoice.id] ??
                          String(invoice.discountAmount ?? 0)
                        }
                        onChange={(e) =>
                          setDiscountAmountByInvoice((prev) => ({
                            ...prev,
                            [invoice.id]: e.target.value,
                          }))
                        }
                      />
                      <input
                        className="w-32 rounded-lg border border-[var(--color-border)] bg-white px-2 py-1.5 text-sm"
                        placeholder="دلیل تخفیف"
                        value={discountReasonByInvoice[invoice.id] ?? ""}
                        onChange={(e) =>
                          setDiscountReasonByInvoice((prev) => ({
                            ...prev,
                            [invoice.id]: e.target.value,
                          }))
                        }
                      />
                      <Button
                        size="sm"
                        variant="outline"
                        disabled={busyId === `${invoice.id}-discount`}
                        onClick={() => void onApplyDiscount(invoice)}
                      >
                        ثبت تخفیف
                      </Button>
                    </>
                  ) : null}
                  {canVoid && invoice ? (
                    <>
                      <input
                        className="w-36 rounded-lg border border-[var(--color-border)] bg-white px-2 py-1.5 text-sm"
                        placeholder="دلیل ابطال"
                        value={voidReasonByInvoice[invoice.id] ?? ""}
                        onChange={(e) =>
                          setVoidReasonByInvoice((prev) => ({
                            ...prev,
                            [invoice.id]: e.target.value,
                          }))
                        }
                      />
                      <Button
                        size="sm"
                        variant="outline"
                        disabled={busyId === `${invoice.id}-void`}
                        onClick={() => void onVoidInvoice(invoice)}
                      >
                        ابطال فاکتور
                      </Button>
                    </>
                  ) : null}
                  {canPay && invoice ? (
                    <>
                      <select
                        className="rounded-lg border border-[var(--color-border)] bg-white px-2 py-1.5 text-sm"
                        value={payMethodByInvoice[invoice.id] ?? "Cash"}
                        onChange={(e) =>
                          setPayMethodByInvoice((prev) => ({
                            ...prev,
                            [invoice.id]: e.target.value,
                          }))
                        }
                      >
                        {Object.entries(PAYMENT_METHOD_LABELS).map(
                          ([value, label]) => (
                            <option key={value} value={value}>
                              {label}
                            </option>
                          )
                        )}
                      </select>
                      <input
                        className="w-28 rounded-lg border border-[var(--color-border)] bg-white px-2 py-1.5 text-sm"
                        type="number"
                        min={1}
                        step="1"
                        placeholder="مبلغ"
                        value={payAmountByInvoice[invoice.id] ?? String(remaining)}
                        onChange={(e) =>
                          setPayAmountByInvoice((prev) => ({
                            ...prev,
                            [invoice.id]: e.target.value,
                          }))
                        }
                      />
                      <input
                        className="w-28 rounded-lg border border-[var(--color-border)] bg-white px-2 py-1.5 text-sm"
                        placeholder="شماره رسید"
                        value={payRefByInvoice[invoice.id] ?? ""}
                        onChange={(e) =>
                          setPayRefByInvoice((prev) => ({
                            ...prev,
                            [invoice.id]: e.target.value,
                          }))
                        }
                      />
                      <Button
                        size="sm"
                        variant="outline"
                        disabled={busyId === `${invoice.id}-pay`}
                        onClick={() => void onRecordPayment(invoice)}
                      >
                        ثبت رسید
                      </Button>
                      {onlineGatewayEnabled ? (
                        <Button
                          size="sm"
                          variant="outline"
                          disabled={busyId === `${invoice.id}-gateway`}
                          onClick={() => void onStartGateway(invoice)}
                        >
                          پرداخت آنلاین (sandbox)
                        </Button>
                      ) : null}
                    </>
                  ) : null}
                  {actionsFor(row.status).map((action) => (
                    <Button
                      key={action.key}
                      size="sm"
                      variant={action.variant ?? "primary"}
                      disabled={busyId === `${row.id}-${action.path}`}
                      onClick={() => void runAction(row.id, action.path)}
                    >
                      {action.label}
                    </Button>
                  ))}
                  {row.status === "Active" && transferTargets.length > 0 ? (
                    <>
                      <select
                        className="rounded-lg border border-[var(--color-border)] bg-white px-2 py-1.5 text-sm"
                        value={transferTargetByRow[row.id] ?? ""}
                        onChange={(e) =>
                          setTransferTargetByRow((prev) => ({
                            ...prev,
                            [row.id]: e.target.value,
                          }))
                        }
                      >
                        <option value="">انتقال به…</option>
                        {transferTargets.map((c) => (
                          <option key={c.id} value={c.id}>
                            {c.title}
                            {c.level ? ` (${c.level})` : ""}
                            {c.termName ? ` · ${c.termName}` : ""}
                          </option>
                        ))}
                      </select>
                      <Button
                        size="sm"
                        variant="outline"
                        disabled={
                          busyId === `${row.id}-transfer` ||
                          !transferTargetByRow[row.id]
                        }
                        onClick={() => void onTransfer(row.id)}
                      >
                        انتقال
                      </Button>
                    </>
                  ) : null}
                </div>
              ) : null}
            </div>
            );
          })}
        </div>
      )}

      <div className="mt-8 space-y-3">
        <h2 className="font-semibold text-[var(--color-ink)]">صف انتظار</h2>
        {waitlist.length === 0 ? (
          <p className="text-sm text-[var(--color-ink-muted)]">
            کسی در صف نیست.
          </p>
        ) : (
          waitlist.map((row) => (
            <div
              key={row.id}
              className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[var(--color-border)] bg-white p-4"
            >
              <div>
                <p className="font-medium">
                  #{row.position} · {row.studentName}
                </p>
                <p className="text-sm text-[var(--color-ink-muted)]">
                  {row.studentEmail} · {waitlistLabel(row.status)}
                  {row.expiresAt && row.status === "Offered"
                    ? ` · مهلت ${new Date(row.expiresAt).toLocaleString("fa-IR")}`
                    : ""}
                </p>
              </div>
              {canMutate &&
              (row.status === "Waiting" || row.status === "Offered") ? (
                <Button
                  size="sm"
                  variant="outline"
                  disabled={busyId === `wl-${row.id}`}
                  onClick={() => void cancelWaitlist(row.id)}
                >
                  لغو صف
                </Button>
              ) : null}
            </div>
          ))
        )}
      </div>
    </DashboardLayout>
  );
}
