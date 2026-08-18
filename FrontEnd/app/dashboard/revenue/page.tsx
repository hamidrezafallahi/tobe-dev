"use client";

import { FormEvent, useEffect, useMemo, useState } from "react";

import Button from "@components/atoms/Button";
import DashboardLayout from "@components/templates/DashboardLayout";
import { formatJalaliDate } from "@lib/jalali";
import type { TermRevenueReport } from "@models/index";
import { hasDirectorAccess } from "@lib/utils";
import { useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

type TermOption = {
  id: number;
  name: string;
  code: string;
  startDate: string;
  endDate: string;
};

function formatIrr(amount: number) {
  return `${new Intl.NumberFormat("fa-IR").format(amount)} ریال`;
}

export default function DashboardRevenuePage() {
  const role = useAppSelector((s) => s.auth.role);
  const canView = hasDirectorAccess(role);
  const { data: termsData, isLoading: termsLoading } = useGetData<TermOption[]>({
    url: "Terms",
    skip: !canView,
  });
  const terms = Array.isArray(termsData?.data) ? termsData.data : [];

  const [termId, setTermId] = useState("");
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [applied, setApplied] = useState<{
    termId: string;
    from: string;
    to: string;
  } | null>(null);

  useEffect(() => {
    if (!termId && terms.length > 0) {
      const first = terms[0];
      setTermId(String(first.id));
      setFrom(first.startDate.slice(0, 10));
      setTo(first.endDate.slice(0, 10));
    }
  }, [terms, termId]);

  const reportUrl = useMemo(() => {
    if (!applied?.termId) return "";
    const params = new URLSearchParams({ termId: applied.termId });
    if (applied.from) params.set("from", applied.from);
    if (applied.to) params.set("to", applied.to);
    return `Invoices/revenue?${params.toString()}`;
  }, [applied]);

  const { data, isLoading, isError } = useGetData<TermRevenueReport>({
    url: reportUrl,
    id: `revenue-${applied?.termId}-${applied?.from}-${applied?.to}`,
    skip: !canView || !reportUrl,
  });

  const report = data?.data;

  function onTermChange(id: string) {
    setTermId(id);
    const term = terms.find((t) => String(t.id) === id);
    if (term) {
      setFrom(term.startDate.slice(0, 10));
      setTo(term.endDate.slice(0, 10));
    }
  }

  function onSubmit(e: FormEvent) {
    e.preventDefault();
    if (!termId) return;
    setApplied({ termId, from, to });
  }

  if (!canView) {
    return (
      <DashboardLayout title="گزارش درآمد ترم">
        <p className="text-sm text-[var(--color-ink-muted)]">
          فقط Director به این گزارش دسترسی دارد.
        </p>
      </DashboardLayout>
    );
  }

  return (
    <DashboardLayout title="گزارش درآمد ترم">
      <p className="mb-4 text-sm text-[var(--color-ink-muted)]">
        جمع پرداخت‌های ثبت‌شده در بازه (Paid) برای کلاس‌های یک ترم؛ credit note
        از خالص کسر می‌شود.
      </p>

      <form
        onSubmit={onSubmit}
        className="mb-6 grid grid-cols-1 gap-3 rounded-xl border border-[var(--color-border)] bg-white p-4 sm:grid-cols-2 md:grid-cols-[1.4fr_1fr_1fr_auto]"
      >
        <label className="flex flex-col gap-1.5 text-sm">
          <span className="font-medium text-[var(--color-ink)]">ترم</span>
          <select
            className="rounded-lg border border-[var(--color-border)] bg-white px-3 py-2"
            value={termId}
            onChange={(e) => onTermChange(e.target.value)}
            required
            disabled={termsLoading}
          >
            <option value="">انتخاب ترم</option>
            {terms.map((t) => (
              <option key={t.id} value={t.id}>
                {t.name} ({t.code})
              </option>
            ))}
          </select>
        </label>
        <label className="flex flex-col gap-1.5 text-sm">
          <span className="font-medium text-[var(--color-ink)]">از تاریخ</span>
          <input
            type="date"
            className="rounded-lg border border-[var(--color-border)] bg-white px-3 py-2"
            value={from}
            onChange={(e) => setFrom(e.target.value)}
          />
          {from ? (
            <span className="text-xs text-[var(--color-ink-muted)]">
              شمسی: {formatJalaliDate(from)}
            </span>
          ) : null}
        </label>
        <label className="flex flex-col gap-1.5 text-sm">
          <span className="font-medium text-[var(--color-ink)]">تا تاریخ</span>
          <input
            type="date"
            className="rounded-lg border border-[var(--color-border)] bg-white px-3 py-2"
            value={to}
            onChange={(e) => setTo(e.target.value)}
          />
          {to ? (
            <span className="text-xs text-[var(--color-ink-muted)]">
              شمسی: {formatJalaliDate(to)}
            </span>
          ) : null}
        </label>
        <div className="flex items-end">
          <Button type="submit" disabled={!termId}>
            نمایش
          </Button>
        </div>
      </form>

      {!applied ? (
        <p className="text-sm text-[var(--color-ink-muted)]">
          ترم و بازه را انتخاب کنید.
        </p>
      ) : isLoading ? (
        <p className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
      ) : isError || !report ? (
        <p className="text-sm text-[var(--color-ink-muted)]">
          دریافت گزارش ناموفق بود.
        </p>
      ) : (
        <div className="space-y-4">
          <div className="rounded-xl border border-[var(--color-border)] bg-white p-4">
            <p className="font-medium text-[var(--color-ink)]">
              {report.termName} ({report.termCode})
            </p>
            <p className="text-sm text-[var(--color-ink-muted)]">
              بازه {formatJalaliDate(report.fromDate)} تا{" "}
              {formatJalaliDate(report.toDate)} · {report.currency}
            </p>
          </div>

          <div className="grid gap-3 sm:grid-cols-3">
            <div className="rounded-xl border border-[var(--color-border)] bg-white p-4">
              <p className="text-xs text-[var(--color-ink-muted)]">جمع پرداخت</p>
              <p className="mt-1 text-lg font-semibold text-[var(--color-navy)]">
                {formatIrr(report.paidTotal)}
              </p>
              <p className="text-xs text-[var(--color-ink-muted)]">
                {report.paymentCount} رسید
              </p>
            </div>
            <div className="rounded-xl border border-[var(--color-border)] bg-white p-4">
              <p className="text-xs text-[var(--color-ink-muted)]">Credit note</p>
              <p className="mt-1 text-lg font-semibold text-[var(--color-navy)]">
                {formatIrr(report.creditNoteTotal)}
              </p>
              <p className="text-xs text-[var(--color-ink-muted)]">
                {report.creditNoteCount} سند
              </p>
            </div>
            <div className="rounded-xl border border-[var(--color-border)] bg-white p-4">
              <p className="text-xs text-[var(--color-ink-muted)]">خالص</p>
              <p className="mt-1 text-lg font-semibold text-[var(--color-navy)]">
                {formatIrr(report.netTotal)}
              </p>
            </div>
          </div>

          {report.byMethod.length > 0 ? (
            <div className="rounded-xl border border-[var(--color-border)] bg-white p-4">
              <p className="mb-3 font-medium text-[var(--color-ink)]">
                تفکیک روش پرداخت
              </p>
              <ul className="space-y-2 text-sm">
                {report.byMethod.map((row) => (
                  <li
                    key={row.method}
                    className="flex items-center justify-between gap-3 text-[var(--color-ink-muted)]"
                  >
                    <span>
                      {row.method} · {row.count} رسید
                    </span>
                    <span className="font-medium text-[var(--color-ink)]">
                      {formatIrr(row.amount)}
                    </span>
                  </li>
                ))}
              </ul>
            </div>
          ) : (
            <p className="text-sm text-[var(--color-ink-muted)]">
              در این بازه پرداختی ثبت نشده است.
            </p>
          )}
        </div>
      )}
    </DashboardLayout>
  );
}
