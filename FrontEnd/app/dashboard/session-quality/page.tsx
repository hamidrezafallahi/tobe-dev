"use client";

import DashboardLayout from "@components/templates/DashboardLayout";
import { hasDirectorAccess } from "@lib/utils";
import { useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

type QualitySample = {
  atUtc: string;
  sessionId: number;
  reporterUserId: number;
  peerConnectionId: string;
  peerUserId: number;
  packetLossPercent: number;
  packetsLost: number;
  packetsReceived: number;
  rttMs: number | null;
};

type QualitySamplesResponse = {
  samples: QualitySample[];
};

function formatTime(value: string) {
  const d = new Date(value);
  if (Number.isNaN(d.getTime())) return value;
  return new Intl.DateTimeFormat("fa-IR", {
    dateStyle: "short",
    timeStyle: "medium",
  }).format(d);
}

export default function SessionQualityPage() {
  const role = useAppSelector((s) => s.auth.role);
  const canView = hasDirectorAccess(role);
  const { data, isLoading, isError, refetch } = useGetData<QualitySamplesResponse>({
    url: "LiveSessions/quality-samples?take=80",
    skip: !canView,
    id: "session-quality",
  });

  const samples = Array.isArray(data?.data?.samples) ? data.data.samples : [];

  if (!canView) {
    return (
      <DashboardLayout title="کیفیت جلسه">
        <p className="text-sm text-[var(--color-ink-muted)]">
          فقط Director / Developer به این داشبورد دسترسی دارند.
        </p>
      </DashboardLayout>
    );
  }

  return (
    <DashboardLayout title="کیفیت جلسه (Dev)">
      <div className="space-y-4">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <p className="text-sm text-[var(--color-ink-muted)]">
            نمونه‌های اخیر packet-loss proxy از کلاس زنده (حافظهٔ سرور؛ برای دیباگ شبکه).
          </p>
          <button
            type="button"
            className="rounded-lg border border-[var(--color-border)] bg-white px-3 py-1.5 text-sm hover:bg-black/5"
            onClick={() => void refetch?.()}
          >
            تازه‌سازی
          </button>
        </div>

        {isLoading ? (
          <p className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
        ) : null}
        {isError ? (
          <p className="text-sm text-red-600">خطا در دریافت نمونه‌ها.</p>
        ) : null}

        {samples.length === 0 && !isLoading ? (
          <p className="rounded-xl border border-dashed border-[var(--color-border)] bg-white p-6 text-sm text-[var(--color-ink-muted)]">
            هنوز نمونه‌ای ثبت نشده. پس از Join در کلاس زنده، هر ۵ ثانیه گزارش می‌شود.
          </p>
        ) : (
          <div className="overflow-x-auto rounded-xl border border-[var(--color-border)] bg-white">
            <table className="min-w-full text-left text-sm">
              <thead className="border-b border-[var(--color-border)] bg-black/[0.02] text-[var(--color-ink-muted)]">
                <tr>
                  <th className="px-3 py-2 font-medium">زمان</th>
                  <th className="px-3 py-2 font-medium">Session</th>
                  <th className="px-3 py-2 font-medium">Reporter</th>
                  <th className="px-3 py-2 font-medium">Peer</th>
                  <th className="px-3 py-2 font-medium">Loss %</th>
                  <th className="px-3 py-2 font-medium">Lost/Recv</th>
                  <th className="px-3 py-2 font-medium">RTT ms</th>
                </tr>
              </thead>
              <tbody>
                {samples.map((s, idx) => (
                  <tr
                    key={`${s.atUtc}-${s.peerConnectionId}-${idx}`}
                    className="border-b border-[var(--color-border)] last:border-0"
                  >
                    <td className="px-3 py-2 whitespace-nowrap">{formatTime(s.atUtc)}</td>
                    <td className="px-3 py-2">{s.sessionId}</td>
                    <td className="px-3 py-2">{s.reporterUserId}</td>
                    <td className="px-3 py-2">{s.peerUserId}</td>
                    <td
                      className={`px-3 py-2 font-medium ${
                        s.packetLossPercent >= 5
                          ? "text-red-600"
                          : s.packetLossPercent >= 2
                            ? "text-amber-600"
                            : "text-emerald-700"
                      }`}
                    >
                      {s.packetLossPercent.toFixed(2)}
                    </td>
                    <td className="px-3 py-2">
                      {s.packetsLost}/{s.packetsReceived}
                    </td>
                    <td className="px-3 py-2">
                      {s.rttMs == null ? "—" : s.rttMs.toFixed(1)}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </DashboardLayout>
  );
}
