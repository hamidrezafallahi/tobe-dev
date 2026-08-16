"use client";

import { FormEvent, useMemo, useState } from "react";

import Button from "@components/atoms/Button";
import Input from "@components/atoms/Input";
import DashboardLayout from "@components/templates/DashboardLayout";
import { hasDirectorAccess } from "@lib/utils";
import { useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

type AuditLogItem = {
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

type AuditSearchResponse = {
  items: AuditLogItem[];
};

const ACTION_OPTIONS = [
  "",
  "EnrollmentCreated",
  "PaymentRecorded",
  "RoleChanged",
  "GradeChanged",
  "SessionKick",
] as const;

function formatTime(value: string) {
  const d = new Date(value);
  if (Number.isNaN(d.getTime())) return value;
  return new Intl.DateTimeFormat("fa-IR", {
    dateStyle: "short",
    timeStyle: "medium",
  }).format(d);
}

function previewJson(value: string | null) {
  if (!value) return "—";
  return value.length > 120 ? `${value.slice(0, 117)}…` : value;
}

export default function DashboardAuditPage() {
  const role = useAppSelector((s) => s.auth.role);
  const canView = hasDirectorAccess(role);

  const [action, setAction] = useState("");
  const [entityType, setEntityType] = useState("");
  const [entityId, setEntityId] = useState("");
  const [q, setQ] = useState("");
  const [applied, setApplied] = useState({
    action: "",
    entityType: "",
    entityId: "",
    q: "",
  });

  const listUrl = useMemo(() => {
    const params = new URLSearchParams();
    params.set("take", "100");
    if (applied.action) params.set("action", applied.action);
    if (applied.entityType) params.set("entityType", applied.entityType);
    if (applied.entityId) params.set("entityId", applied.entityId);
    if (applied.q) params.set("q", applied.q);
    return `AuditLogs?${params.toString()}`;
  }, [applied]);

  const { data, isLoading, isError, refetch } = useGetData<AuditSearchResponse>({
    url: listUrl,
    id: `audit-${listUrl}`,
    skip: !canView,
  });

  const items = Array.isArray(data?.data?.items) ? data.data.items : [];

  function onSearch(e: FormEvent) {
    e.preventDefault();
    setApplied({
      action: action.trim(),
      entityType: entityType.trim(),
      entityId: entityId.trim(),
      q: q.trim(),
    });
  }

  if (!canView) {
    return (
      <DashboardLayout title="گزارش حسابرسی">
        <p className="text-sm text-[var(--color-ink-muted)]">
          فقط Director به جستجوی AuditLog دسترسی دارد.
        </p>
      </DashboardLayout>
    );
  }

  return (
    <DashboardLayout title="گزارش حسابرسی">
      <div className="space-y-4">
        <p className="text-sm text-[var(--color-ink-muted)]">
          ثبت رویدادهای حساس: ثبت‌نام، پرداخت، تغییر نقش، نمره، اخراج از جلسه.
        </p>

        <form
          onSubmit={onSearch}
          className="flex flex-wrap items-end gap-3 rounded-xl border border-[var(--color-border)] bg-white p-4"
        >
          <div className="flex min-w-0 flex-1 flex-col gap-1 text-sm sm:min-w-[10rem] sm:flex-none">
            <span className="font-medium text-[var(--color-ink)]">Action</span>
            <select
              className="rounded-lg border border-[var(--color-border)] bg-white px-3 py-2"
              value={action}
              onChange={(e) => setAction(e.target.value)}
            >
              {ACTION_OPTIONS.map((opt) => (
                <option key={opt || "all"} value={opt}>
                  {opt || "همه"}
                </option>
              ))}
            </select>
          </div>
          <Input
            className="min-w-0 w-full sm:min-w-[10rem]"
            label="Entity type"
            value={entityType}
            onChange={(e) => setEntityType(e.target.value)}
            placeholder="مثلاً Invoice"
          />
          <Input
            className="min-w-0 w-full sm:min-w-[8rem]"
            label="Entity id"
            value={entityId}
            onChange={(e) => setEntityId(e.target.value)}
            placeholder="123"
            inputMode="numeric"
          />
          <Input
            className="min-w-0 w-full flex-1 sm:min-w-[12rem]"
            label="جستجو"
            value={q}
            onChange={(e) => setQ(e.target.value)}
            placeholder="متن در action / JSON"
          />
          <Button type="submit">جستجو</Button>
          <button
            type="button"
            className="rounded-lg border border-[var(--color-border)] bg-white px-3 py-2 text-sm hover:bg-black/5"
            onClick={() => void refetch?.()}
          >
            تازه‌سازی
          </button>
        </form>

        {isLoading ? (
          <p className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
        ) : null}
        {isError ? (
          <p className="text-sm text-red-600">خطا در دریافت AuditLog.</p>
        ) : null}

        {items.length === 0 && !isLoading ? (
          <p className="rounded-xl border border-dashed border-[var(--color-border)] bg-white p-6 text-sm text-[var(--color-ink-muted)]">
            ردیفی یافت نشد. فیلتر را تغییر دهید یا یک عملیات حساس انجام دهید.
          </p>
        ) : (
          <div className="overflow-x-auto rounded-xl border border-[var(--color-border)] bg-white">
            <table className="min-w-full text-left text-sm">
              <thead className="border-b border-[var(--color-border)] bg-black/[0.02] text-[var(--color-ink-muted)]">
                <tr>
                  <th className="px-3 py-2 font-medium">زمان</th>
                  <th className="px-3 py-2 font-medium">Actor</th>
                  <th className="px-3 py-2 font-medium">Action</th>
                  <th className="px-3 py-2 font-medium">Entity</th>
                  <th className="px-3 py-2 font-medium">Before</th>
                  <th className="px-3 py-2 font-medium">After</th>
                </tr>
              </thead>
              <tbody>
                {items.map((row) => (
                  <tr
                    key={row.id}
                    className="border-b border-[var(--color-border)] last:border-0 align-top"
                  >
                    <td className="px-3 py-2 whitespace-nowrap">{formatTime(row.at)}</td>
                    <td className="px-3 py-2">
                      {row.actorName ?? "—"}
                      {row.actorUserId != null ? (
                        <span className="block text-xs text-[var(--color-ink-muted)]">
                          #{row.actorUserId}
                        </span>
                      ) : null}
                    </td>
                    <td className="px-3 py-2 font-medium">{row.action}</td>
                    <td className="px-3 py-2 whitespace-nowrap">
                      {row.entityType} #{row.entityId}
                    </td>
                    <td className="px-3 py-2 max-w-[14rem] break-all font-mono text-xs text-[var(--color-ink-muted)]">
                      {previewJson(row.beforeJson)}
                    </td>
                    <td className="px-3 py-2 max-w-[14rem] break-all font-mono text-xs">
                      {previewJson(row.afterJson)}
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
