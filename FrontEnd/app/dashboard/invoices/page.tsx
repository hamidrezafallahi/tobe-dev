"use client";

import DashboardLayout from "@components/templates/DashboardLayout";
import {
  INVOICE_STATUS_LABELS,
  PAYMENT_METHOD_LABELS,
  type InvoiceItem,
  type InvoiceStatus,
  type PaymentMethod,
} from "@models/index";
import { useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

function invoiceStatusLabel(status: string) {
  return INVOICE_STATUS_LABELS[status as InvoiceStatus] ?? status;
}

function paymentMethodLabel(method: string) {
  return (
    PAYMENT_METHOD_LABELS[method as Exclude<PaymentMethod, "OnlineGateway">] ??
    (method === "OnlineGateway" ? "درگاه آنلاین" : method)
  );
}

function formatIrr(amount: number) {
  return `${new Intl.NumberFormat("fa-IR").format(amount)} ریال`;
}

function formatDate(value: string) {
  const date = new Date(`${value}T00:00:00Z`);
  if (Number.isNaN(date.getTime())) return value;
  return new Intl.DateTimeFormat("fa-IR").format(date);
}

export default function StudentInvoicesPage() {
  const role = useAppSelector((s) => s.auth.role);
  const isStudent = role === "Student";
  const { data, isLoading } = useGetData<InvoiceItem[]>({
    url: "Invoices/mine",
    id: "mine",
    skip: !isStudent,
  });
  const invoices = Array.isArray(data?.data) ? data.data : [];

  if (!isStudent) {
    return (
      <DashboardLayout title="فاکتورها">
        <p className="text-sm text-[var(--color-ink-muted)]">
          این صفحه فقط برای دانش‌آموز است.
        </p>
      </DashboardLayout>
    );
  }

  return (
    <DashboardLayout title="فاکتورها و پرداخت">
      <p className="mb-4 text-sm text-[var(--color-ink-muted)]">
        مشاهدهٔ فقط‌خواندنی فاکتورها و وضعیت پرداخت شما.
      </p>

      {isLoading ? (
        <p className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
      ) : invoices.length === 0 ? (
        <p className="text-sm text-[var(--color-ink-muted)]">فاکتوری ثبت نشده است.</p>
      ) : (
        <div className="space-y-3">
          {invoices.map((invoice) => {
            const remaining =
              invoice.remainingAmount ??
              invoice.netAmount - (invoice.paidAmount ?? 0);
            return (
              <article
                key={invoice.id}
                className="rounded-xl border border-[var(--color-border)] bg-white p-4"
              >
                <div className="flex flex-wrap items-start justify-between gap-3">
                  <div>
                    <p className="font-medium text-[var(--color-ink)]">
                      {invoice.classTitle || `فاکتور #${invoice.id}`}
                    </p>
                    <p className="mt-1 text-sm text-[var(--color-ink-muted)]">
                      وضعیت: {invoiceStatusLabel(String(invoice.status))}
                      {` · صدور ${formatDate(invoice.issueDate)}`}
                      {` · سررسید ${formatDate(invoice.dueDate)}`}
                    </p>
                  </div>
                  <div className="text-sm text-[var(--color-ink)]">
                    <p>خالص: {formatIrr(invoice.netAmount)}</p>
                    <p className="text-[var(--color-ink-muted)]">
                      پرداخت‌شده: {formatIrr(invoice.paidAmount ?? 0)}
                      {invoice.status !== "Paid" && invoice.status !== "Void"
                        ? ` · مانده ${formatIrr(remaining)}`
                        : ""}
                    </p>
                    {invoice.discountAmount > 0 ? (
                      <p className="text-[var(--color-ink-muted)]">
                        تخفیف: {formatIrr(invoice.discountAmount)}
                      </p>
                    ) : null}
                  </div>
                </div>

                {invoice.payments && invoice.payments.length > 0 ? (
                  <ul className="mt-3 space-y-1 border-t border-[var(--color-border)] pt-3 text-sm text-[var(--color-ink-muted)]">
                    {invoice.payments.map((payment) => (
                      <li key={payment.id}>
                        {paymentMethodLabel(String(payment.method))} ·{" "}
                        {formatIrr(payment.amount)}
                        {payment.referenceCode
                          ? ` · رسید ${payment.referenceCode}`
                          : ""}
                      </li>
                    ))}
                  </ul>
                ) : (
                  <p className="mt-3 text-sm text-[var(--color-ink-muted)]">
                    هنوز پرداختی ثبت نشده است.
                  </p>
                )}
              </article>
            );
          })}
        </div>
      )}
    </DashboardLayout>
  );
}
