"use client";

import Link from "next/link";
import { FormEvent, useMemo, useState } from "react";

import Button from "@components/atoms/Button";
import Input from "@components/atoms/Input";
import DashboardLayout from "@components/templates/DashboardLayout";
import {
  INVOICE_STATUS_LABELS,
  type InvoiceItem,
  type InvoiceStatus,
} from "@models/index";
import { hasStaffAccess } from "@lib/utils";
import { browserApiBaseUrl } from "@lib/api";
import { useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

type DebtorView = "overdue" | "unpaid";

function invoiceStatusLabel(status: string) {
  return INVOICE_STATUS_LABELS[status as InvoiceStatus] ?? status;
}

function formatIrr(amount: number) {
  return `${new Intl.NumberFormat("fa-IR").format(amount)} ریال`;
}

function formatDate(value: string) {
  const date = new Date(`${value}T00:00:00Z`);
  if (Number.isNaN(date.getTime())) return value;
  return new Intl.DateTimeFormat("fa-IR").format(date);
}

export default function DashboardDebtorsPage() {
  const role = useAppSelector((s) => s.auth.role);
  const canManage = hasStaffAccess(role);
  const [view, setView] = useState<DebtorView>("overdue");
  const [query, setQuery] = useState("");
  const [appliedQuery, setAppliedQuery] = useState("");
  const [busyId, setBusyId] = useState<string | null>(null);
  const [message, setMessage] = useState("");

  const listUrl = useMemo(() => {
    const params = new URLSearchParams();
    if (view === "overdue") params.set("status", "Overdue");
    else params.set("unpaid", "true");
    if (appliedQuery.trim()) params.set("q", appliedQuery.trim());
    return `Invoices?${params.toString()}`;
  }, [view, appliedQuery]);

  const { data, isLoading, refetch } = useGetData<InvoiceItem[]>({
    url: listUrl,
    id: `debtors-${view}-${appliedQuery}`,
    skip: !canManage,
  });

  const invoices = Array.isArray(data?.data) ? data.data : [];

  function onSearch(e: FormEvent) {
    e.preventDefault();
    setAppliedQuery(query.trim());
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

  if (!canManage) {
    return (
      <DashboardLayout title="بدهکاران">
        <p className="text-sm text-[var(--color-ink-muted)]">
          این فهرست فقط برای Staff و Director است.
        </p>
      </DashboardLayout>
    );
  }

  return (
    <DashboardLayout title="بدهکاران">
      <p className="mb-4 text-sm text-[var(--color-ink-muted)]">
        فهرست فاکتورهای معوقه و بدهکار. ثبت رسید از صفحه ثبت‌نام کلاس انجام
        می‌شود.
      </p>

      <form
        onSubmit={onSearch}
        className="mb-4 grid gap-3 rounded-xl border border-[var(--color-border)] bg-white p-4 md:grid-cols-[1fr_auto_auto]"
      >
        <Input
          label="جستجو"
          value={query}
          onChange={(e) => setQuery(e.target.value)}
          placeholder="نام، ایمیل یا کلاس"
        />
        <label className="flex flex-col gap-1.5 text-sm">
          <span className="font-medium text-[var(--color-ink)]">نمایش</span>
          <select
            className="rounded-lg border border-[var(--color-border)] bg-white px-3 py-2"
            value={view}
            onChange={(e) => setView(e.target.value as DebtorView)}
          >
            <option value="overdue">فقط معوقه</option>
            <option value="unpaid">همه بدهکاران</option>
          </select>
        </label>
        <div className="flex items-end gap-2">
          <Button type="submit">جستجو</Button>
          <Button type="button" variant="outline" onClick={() => void refetch()}>
            نوسازی
          </Button>
        </div>
      </form>

      {message ? (
        <p className="mb-3 text-sm text-[var(--color-ink-muted)]">{message}</p>
      ) : null}

      {isLoading ? (
        <p className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
      ) : invoices.length === 0 ? (
        <p className="text-sm text-[var(--color-ink-muted)]">
          موردی با این فیلتر نیست.
        </p>
      ) : (
        <div className="space-y-2">
          {invoices.map((invoice) => {
            const remaining = invoice.remainingAmount ?? invoice.netAmount;
            return (
              <div
                key={invoice.id}
                className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[var(--color-border)] bg-white p-4"
              >
                <div>
                  <p className="font-medium text-[var(--color-navy)]">
                    {invoice.studentName}
                  </p>
                  <p className="text-sm text-[var(--color-ink-muted)]">
                    {invoice.studentEmail}
                    {invoice.classTitle ? ` · ${invoice.classTitle}` : ""}
                    {` · سررسید ${formatDate(invoice.dueDate)}`}
                    {` · ${invoiceStatusLabel(String(invoice.status))}`}
                    {` · مانده ${formatIrr(remaining)}`}
                  </p>
                </div>
                <div className="flex flex-wrap items-center gap-3">
                  <Button
                    size="sm"
                    variant="outline"
                    disabled={busyId === `${invoice.id}-invoice-pdf`}
                    onClick={() => void downloadInvoice(invoice.id)}
                  >
                    دانلود فاکتور
                  </Button>
                  {invoice.classId ? (
                    <Link
                      href={`/dashboard/classes/${invoice.classId}/enrollments`}
                      className="text-sm font-medium text-[var(--color-teal-dark)] hover:underline"
                    >
                      ثبت رسید
                    </Link>
                  ) : null}
                </div>
              </div>
            );
          })}
        </div>
      )}
    </DashboardLayout>
  );
}
