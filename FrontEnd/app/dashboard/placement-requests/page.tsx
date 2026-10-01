"use client";

import { useState } from "react";

import Badge from "@components/atoms/Badge";
import Button from "@components/atoms/Button";
import DashboardLayout from "@components/templates/DashboardLayout";
import { formatJalaliDateTime } from "@lib/jalali";
import { apiErrorOf, placementStatusLabel } from "@lib/publicSite";
import { hasStaffAccess } from "@lib/utils";
import {
  PLACEMENT_REQUEST_STATUSES,
  type PlacementRequestItem,
  type PlacementRequestList,
  type PlacementRequestStatus,
} from "@models/index";
import { useCUDDataMutation, useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

const modeLabel: Record<PlacementRequestItem["preferredMode"], string> = {
  Any: "فرقی ندارد",
  Online: "آنلاین",
  Private: "خصوصی",
  SemiPrivate: "نیمه‌خصوصی",
  Group: "گروهی",
};

const smsLabel: Record<PlacementRequestItem["smsStatus"], { text: string; tone: "teal" | "danger" | "muted" }> = {
  Sent: { text: "پیامک ارسال شد", tone: "teal" },
  Failed: { text: "خطای پیامک", tone: "danger" },
  Disabled: { text: "پیامک غیرفعال", tone: "muted" },
  NotSent: { text: "ارسال نشده", tone: "muted" },
};

const statusTone: Record<PlacementRequestStatus, "amber" | "navy" | "teal" | "muted" | "danger"> = {
  New: "amber",
  Contacted: "navy",
  Scheduled: "navy",
  Done: "teal",
  Cancelled: "muted",
};

export default function PlacementRequestsDashboardPage() {
  const role = useAppSelector((s) => s.auth.role);
  const allowed = hasStaffAccess(role);
  const [status, setStatus] = useState<"" | PlacementRequestStatus>("");
  const [search, setSearch] = useState("");
  const [query, setQuery] = useState("");

  const params = new URLSearchParams({ take: "100" });
  if (status) params.set("status", status);
  if (query) params.set("search", query);
  const { data, isLoading, isFetching, refetch, isError } = useGetData<PlacementRequestList>({
    url: `PlacementRequests?${params.toString()}`,
    id: "placement-requests",
    skip: !allowed,
  });
  const list = data?.isSuccess ? data.data : undefined;

  if (!allowed) {
    return (
      <DashboardLayout title="درخواست‌های تعیین سطح">
        <p className="text-sm text-[var(--color-danger)]">این صفحه فقط برای مدیر و کارمندان مؤسسه است.</p>
      </DashboardLayout>
    );
  }

  return (
    <DashboardLayout title="درخواست‌های تعیین سطح">
      <div className="mb-4 flex flex-wrap items-end justify-between gap-3">
        <div>
          <h1 className="font-[family-name:var(--font-display)] text-2xl font-bold text-[var(--color-navy)]">
            درخواست‌های تعیین سطح
          </h1>
          <p className="text-sm text-[var(--color-ink-muted)]">
            آخرین فرم‌های ثبت‌شده از صفحه عمومی «تعیین سطح» (جدیدترین بالا).
            {list ? ` · ${list.newCount} درخواست جدید` : ""}
          </p>
        </div>
        <Button variant="outline" size="sm" onClick={() => refetch()} disabled={isFetching}>
          {isFetching ? "در حال به‌روزرسانی…" : "به‌روزرسانی"}
        </Button>
      </div>

      <form
        className="mb-4 flex flex-wrap items-end gap-3 rounded-xl border border-[var(--color-border)] bg-white p-3"
        onSubmit={(e) => {
          e.preventDefault();
          setQuery(search.trim());
        }}
      >
        <label className="flex min-w-[9rem] flex-col gap-1 text-sm">
          <span className="font-medium">وضعیت</span>
          <select
            value={status}
            onChange={(e) => setStatus(e.target.value as "" | PlacementRequestStatus)}
            className="rounded-lg border border-[var(--color-border)] bg-white px-3 py-2"
          >
            <option value="">همه</option>
            {PLACEMENT_REQUEST_STATUSES.map((s) => (
              <option key={s} value={s}>
                {placementStatusLabel[s]}
              </option>
            ))}
          </select>
        </label>
        <label className="flex min-w-0 flex-1 flex-col gap-1 text-sm">
          <span className="font-medium">جستجو (نام، موبایل، زبان)</span>
          <input
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            className="rounded-lg border border-[var(--color-border)] bg-white px-3 py-2"
          />
        </label>
        <Button type="submit" size="md">
          جستجو
        </Button>
      </form>

      {isLoading ? (
        <p role="status" className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
      ) : isError || !list ? (
        <p role="alert" className="text-sm text-[var(--color-danger)]">دریافت فهرست ناموفق بود.</p>
      ) : list.items.length === 0 ? (
        <p className="rounded-xl border border-dashed border-[var(--color-border)] bg-white p-6 text-center text-sm text-[var(--color-ink-muted)]">
          درخواستی یافت نشد.
        </p>
      ) : (
        <>
          <p className="mb-2 text-xs text-[var(--color-ink-muted)]">
            {list.items.length} مورد از {list.total}
          </p>
          <ul className="flex flex-col gap-3">
            {list.items.map((item) => (
              <PlacementRequestRow key={item.id} item={item} />
            ))}
          </ul>
        </>
      )}
    </DashboardLayout>
  );
}

function PlacementRequestRow({ item }: { item: PlacementRequestItem }) {
  const [cud, { isLoading }] = useCUDDataMutation();
  const [status, setStatus] = useState<PlacementRequestStatus>(item.status);
  const [note, setNote] = useState(item.staffNote ?? "");
  const [message, setMessage] = useState<{ ok: boolean; text: string } | null>(null);
  const dirty = status !== item.status || note !== (item.staffNote ?? "");

  async function save() {
    setMessage(null);
    const result = await cud({
      url: `PlacementRequests/${item.id}/status`,
      method: "PUT",
      body: { status, staffNote: note.trim() || null },
      id: "placement-requests",
    });
    const error = apiErrorOf(result);
    setMessage(error ? { ok: false, text: error.message || "ذخیره ناموفق بود." } : { ok: true, text: "ذخیره شد." });
  }

  const sms = smsLabel[item.smsStatus];

  return (
    <li className="min-w-0 rounded-xl border border-[var(--color-border)] bg-white p-4">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="min-w-0">
          <p className="break-words text-base font-semibold text-[var(--color-ink)]">
            {item.firstName} {item.lastName}
            <span className="ms-2 text-sm font-normal text-[var(--color-ink-muted)]">({item.age} سال)</span>
          </p>
          <p className="text-sm">
            <a href={`tel:${item.phone}`} dir="ltr" className="font-medium text-[var(--color-teal-dark)] hover:underline">
              {item.phone}
            </a>
            {item.email ? (
              <a href={`mailto:${item.email}`} dir="ltr" className="ms-3 text-[var(--color-ink-muted)] hover:underline">
                {item.email}
              </a>
            ) : null}
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <Badge tone={statusTone[item.status]}>{placementStatusLabel[item.status]}</Badge>
          <Badge tone={sms.tone}>
            <span title={item.smsError ?? undefined}>{sms.text}</span>
          </Badge>
          <time dateTime={item.createdAt} className="text-xs text-[var(--color-ink-muted)]">
            {formatJalaliDateTime(item.createdAt)}
          </time>
        </div>
      </div>

      <dl className="mt-3 grid gap-x-4 gap-y-1 text-sm sm:grid-cols-2 lg:grid-cols-4">
        <div>
          <dt className="inline text-[var(--color-ink-muted)]">زبان: </dt>
          <dd className="inline font-medium">{item.language}</dd>
        </div>
        <div>
          <dt className="inline text-[var(--color-ink-muted)]">سطح فعلی: </dt>
          <dd className="inline font-medium">{item.currentLevel || "نامشخص"}</dd>
        </div>
        <div>
          <dt className="inline text-[var(--color-ink-muted)]">نوع کلاس: </dt>
          <dd className="inline font-medium">{modeLabel[item.preferredMode] ?? item.preferredMode}</dd>
        </div>
        <div>
          <dt className="inline text-[var(--color-ink-muted)]">زمان مناسب: </dt>
          <dd className="inline font-medium">{item.preferredTime || "—"}</dd>
        </div>
      </dl>
      {item.notes ? (
        <p className="mt-2 whitespace-pre-line break-words rounded-lg bg-[var(--color-surface)] p-2 text-sm">{item.notes}</p>
      ) : null}

      <div className="mt-3 flex flex-wrap items-end gap-2 border-t border-[var(--color-border)] pt-3">
        <label className="flex flex-col gap-1 text-xs">
          <span className="text-[var(--color-ink-muted)]">پیگیری</span>
          <select
            value={status}
            onChange={(e) => setStatus(e.target.value as PlacementRequestStatus)}
            className="rounded-lg border border-[var(--color-border)] bg-white px-2 py-1.5 text-sm"
          >
            {PLACEMENT_REQUEST_STATUSES.map((s) => (
              <option key={s} value={s}>
                {placementStatusLabel[s]}
              </option>
            ))}
          </select>
        </label>
        <label className="flex min-w-0 flex-1 flex-col gap-1 text-xs">
          <span className="text-[var(--color-ink-muted)]">یادداشت کارمند</span>
          <input
            value={note}
            onChange={(e) => setNote(e.target.value)}
            maxLength={1000}
            className="rounded-lg border border-[var(--color-border)] bg-white px-2 py-1.5 text-sm"
          />
        </label>
        <Button size="sm" onClick={save} disabled={!dirty || isLoading}>
          {isLoading ? "…" : "ذخیره"}
        </Button>
        {message ? (
          <span
            role={message.ok ? "status" : "alert"}
            className={message.ok ? "text-xs text-[var(--color-teal-dark)]" : "text-xs text-[var(--color-danger)]"}
          >
            {message.text}
          </span>
        ) : null}
      </div>
    </li>
  );
}
