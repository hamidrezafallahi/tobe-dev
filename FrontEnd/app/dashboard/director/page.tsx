"use client";

import Link from "next/link";
import { FormEvent, useEffect, useMemo, useState } from "react";

import Button from "@components/atoms/Button";
import DashboardLayout from "@components/templates/DashboardLayout";
import { useI18n } from "@lib/i18n/useI18n";
import { formatJalaliDate } from "@lib/jalali";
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

type DirectorDashboard = {
  termId: number;
  termName: string;
  termCode: string;
  capacity: {
    classCount: number;
    seatCapacity: number;
    activeSeats: number;
    fillPercent: number;
  };
  attendance: {
    occurrenceCount: number;
    markedCount: number;
    presentOrExcusedCount: number;
    percent: number;
  };
  collections: {
    currency: string;
    invoicedNet: number;
    paidTotal: number;
    remaining: number;
    overdueCount: number;
    overdueRemaining: number;
  };
  churn: {
    active: number;
    dropped: number;
    churnPercent: number;
  };
  classes: Array<{
    classId: number;
    title: string;
    capacity: number;
    activeSeats: number;
    fillPercent: number;
    attendancePercent: number;
    remaining: number;
    dropped: number;
    atRisk: boolean;
  }>;
};

function formatIrr(amount: number) {
  return `${new Intl.NumberFormat("fa-IR").format(amount)} ریال`;
}

export default function DirectorDashboardPage() {
  const role = useAppSelector((s) => s.auth.role);
  const canView = hasDirectorAccess(role);
  const { t } = useI18n();
  const { data: termsData, isLoading: termsLoading } = useGetData<TermOption[]>({
    url: "Terms",
    skip: !canView,
  });
  const terms = Array.isArray(termsData?.data) ? termsData.data : [];

  const [termId, setTermId] = useState("");
  const [appliedTermId, setAppliedTermId] = useState("");

  useEffect(() => {
    if (!termId && terms.length > 0) {
      setTermId(String(terms[0].id));
    }
  }, [terms, termId]);

  const reportUrl = useMemo(
    () => (appliedTermId ? `DirectorDashboard?termId=${appliedTermId}` : ""),
    [appliedTermId]
  );

  const { data, isLoading, isError } = useGetData<DirectorDashboard>({
    url: reportUrl,
    id: `director-dash-${appliedTermId}`,
    skip: !canView || !reportUrl,
  });

  const report = data?.data;

  function onSubmit(e: FormEvent) {
    e.preventDefault();
    if (!termId) return;
    setAppliedTermId(termId);
  }

  if (!canView) {
    return (
      <DashboardLayout title={t("directorDash.title")}>
        <p className="text-sm text-[var(--color-ink-muted)]">{t("directorDash.denied")}</p>
      </DashboardLayout>
    );
  }

  return (
    <DashboardLayout title={t("directorDash.title")}>
      <p className="mb-4 text-sm text-[var(--color-ink-muted)]">{t("directorDash.intro")}</p>

      <form
        onSubmit={onSubmit}
        className="mb-6 flex flex-wrap items-end gap-3 rounded-xl border border-[var(--color-border)] bg-white p-4"
      >
        <label className="flex min-w-[14rem] flex-1 flex-col gap-1.5 text-sm">
          <span className="font-medium text-[var(--color-ink)]">{t("directorDash.term")}</span>
          <select
            className="rounded-lg border border-[var(--color-border)] bg-white px-3 py-2"
            value={termId}
            onChange={(e) => setTermId(e.target.value)}
            required
            disabled={termsLoading}
          >
            <option value="">{t("directorDash.pickTerm")}</option>
            {terms.map((term) => (
              <option key={term.id} value={term.id}>
                {term.name} ({term.code})
                {term.startDate ? ` · ${formatJalaliDate(term.startDate)}` : ""}
              </option>
            ))}
          </select>
        </label>
        <Button type="submit" disabled={!termId}>
          {t("directorDash.submit")}
        </Button>
      </form>

      <p className="mb-4 text-sm">
        <span className="text-[var(--color-ink-muted)]">{t("directorDash.links")}: </span>
        <Link href="/dashboard/revenue" className="text-[var(--color-teal-dark)] underline">
          {t("directorDash.linkRevenue")}
        </Link>
        {" · "}
        <Link href="/dashboard/debtors" className="text-[var(--color-teal-dark)] underline">
          {t("directorDash.linkDebtors")}
        </Link>
      </p>

      {!appliedTermId ? (
        <p className="text-sm text-[var(--color-ink-muted)]">{t("directorDash.pickTerm")}</p>
      ) : isLoading ? (
        <p className="text-sm text-[var(--color-ink-muted)]">{t("directorDash.loading")}</p>
      ) : isError || !report ? (
        <p className="text-sm text-red-600" role="alert">
          {t("directorDash.error")}
        </p>
      ) : (
        <div className="space-y-4">
          <p className="text-sm font-medium text-[var(--color-ink)]">
            {report.termName} ({report.termCode})
          </p>

          <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
            <Kpi
              label={t("directorDash.capacity")}
              value={`${report.capacity.fillPercent}%`}
              hint={`${report.capacity.activeSeats}/${report.capacity.seatCapacity} · ${report.capacity.classCount} ${t("directorDash.classes")}`}
            />
            <Kpi
              label={t("directorDash.attendance")}
              value={`${report.attendance.percent}%`}
              hint={`${report.attendance.presentOrExcusedCount}/${report.attendance.markedCount} ${t("directorDash.marked")}`}
            />
            <Kpi
              label={t("directorDash.collections")}
              value={formatIrr(report.collections.remaining)}
              hint={`${t("directorDash.paid")} ${formatIrr(report.collections.paidTotal)} · ${t("directorDash.overdue")} ${report.collections.overdueCount}`}
            />
            <Kpi
              label={t("directorDash.churn")}
              value={`${report.churn.churnPercent}%`}
              hint={`${t("directorDash.dropped")} ${report.churn.dropped} · ${t("directorDash.active")} ${report.churn.active}`}
            />
          </div>

          <div className="overflow-x-auto rounded-xl border border-[var(--color-border)] bg-white">
            <table className="min-w-full text-sm">
              <caption className="sr-only">{t("directorDash.classTable")}</caption>
              <thead className="bg-black/5 text-start text-[var(--color-ink-muted)]">
                <tr>
                  <th scope="col" className="px-4 py-3 font-medium">
                    {t("directorDash.colClass")}
                  </th>
                  <th scope="col" className="px-4 py-3 font-medium">
                    {t("directorDash.colFill")}
                  </th>
                  <th scope="col" className="px-4 py-3 font-medium">
                    {t("directorDash.colAttendance")}
                  </th>
                  <th scope="col" className="px-4 py-3 font-medium">
                    {t("directorDash.colRemaining")}
                  </th>
                  <th scope="col" className="px-4 py-3 font-medium">
                    {t("directorDash.colDropped")}
                  </th>
                </tr>
              </thead>
              <tbody>
                {report.classes.length === 0 ? (
                  <tr>
                    <td colSpan={5} className="px-4 py-6 text-[var(--color-ink-muted)]">
                      {t("directorDash.empty")}
                    </td>
                  </tr>
                ) : (
                  report.classes.map((row) => (
                    <tr key={row.classId} className="border-t border-[var(--color-border)]">
                      <td className="px-4 py-3 font-medium text-[var(--color-ink)]">
                        <Link
                          href={`/dashboard/classes/${row.classId}/attendance-report`}
                          className="underline decoration-[var(--color-border)] underline-offset-2 hover:text-[var(--color-teal-dark)]"
                        >
                          {row.title}
                        </Link>
                        {row.atRisk ? (
                          <span className="ms-2 rounded-full bg-red-50 px-2 py-0.5 text-xs text-red-700">
                            {t("directorDash.atRisk")}
                          </span>
                        ) : null}
                      </td>
                      <td className="px-4 py-3">
                        {row.fillPercent}% ({row.activeSeats}/{row.capacity})
                      </td>
                      <td className="px-4 py-3">{row.attendancePercent}%</td>
                      <td className="px-4 py-3">{formatIrr(row.remaining)}</td>
                      <td className="px-4 py-3">{row.dropped}</td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </DashboardLayout>
  );
}

function Kpi({ label, value, hint }: { label: string; value: string; hint: string }) {
  return (
    <div className="rounded-xl border border-[var(--color-border)] bg-white p-4">
      <p className="text-xs text-[var(--color-ink-muted)]">{label}</p>
      <p className="mt-1 text-lg font-semibold text-[var(--color-navy)]">{value}</p>
      <p className="text-xs text-[var(--color-ink-muted)]">{hint}</p>
    </div>
  );
}
