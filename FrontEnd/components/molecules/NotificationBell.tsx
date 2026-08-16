"use client";

import Link from "next/link";
import { useEffect, useRef, useState } from "react";

import { cn, formatDateFa } from "@lib/utils";
import { useI18n } from "@lib/i18n/useI18n";
import type { InAppNotificationItem, InAppNotificationSummary } from "@models/index";
import { useCUDDataMutation, useGetData } from "@services/apiService";

function notificationHref(item: InAppNotificationItem): string {
  if (item.templateKey === "session.soon") return "/dashboard/calendar";
  if (item.templateKey === "assignment.dueSoon") return "/dashboard/homework";
  if (item.templateKey === "invoice.debtReminder") return "/dashboard/invoices";
  if (item.templateKey === "waitlist.offered") return "/dashboard";
  return "/dashboard";
}

export default function NotificationBell() {
  const { t } = useI18n();
  const [open, setOpen] = useState(false);
  const panelRef = useRef<HTMLDivElement>(null);
  const { data, refetch } = useGetData<InAppNotificationSummary>({
    url: "Notifications/mine",
    id: "mine",
  });
  const { data: countData, refetch: refetchCount } = useGetData<{ unreadCount: number }>({
    url: "Notifications/unread-count",
    id: "count",
  });
  const [cud] = useCUDDataMutation();

  const summary = data?.data;
  const items = summary?.items ?? [];
  const unread =
    countData?.data?.unreadCount ??
    summary?.unreadCount ??
    items.filter((n) => !n.isRead).length;

  useEffect(() => {
    function onDocClick(e: MouseEvent) {
      if (!panelRef.current?.contains(e.target as Node)) setOpen(false);
    }
    function onKey(e: KeyboardEvent) {
      if (e.key === "Escape") setOpen(false);
    }
    if (open) {
      document.addEventListener("mousedown", onDocClick);
      document.addEventListener("keydown", onKey);
    }
    return () => {
      document.removeEventListener("mousedown", onDocClick);
      document.removeEventListener("keydown", onKey);
    };
  }, [open]);

  async function refresh() {
    await Promise.all([refetch(), refetchCount()]);
  }

  async function markRead(id: number) {
    await cud({ url: `Notifications/${id}/read`, method: "POST" }).unwrap();
    await refresh();
  }

  async function markAllRead() {
    await cud({ url: "Notifications/read-all", method: "POST" }).unwrap();
    await refresh();
  }

  async function toggleOpen() {
    const next = !open;
    setOpen(next);
    if (next) await refresh();
  }

  return (
    <div className="relative" ref={panelRef}>
      <button
        type="button"
        aria-label={
          unread > 0 ? `${t("a11y.notifications")}: ${unread}` : t("a11y.notifications")
        }
        aria-expanded={open}
        aria-controls="notification-panel"
        aria-haspopup="true"
        onClick={toggleOpen}
        className="relative rounded-lg p-2 text-[var(--color-ink-muted)] transition hover:bg-black/5 hover:text-[var(--color-ink)]"
      >
        <svg
          xmlns="http://www.w3.org/2000/svg"
          viewBox="0 0 24 24"
          fill="none"
          stroke="currentColor"
          strokeWidth="1.75"
          className="h-5 w-5"
          aria-hidden
        >
          <path
            strokeLinecap="round"
            strokeLinejoin="round"
            d="M15 17h5l-1.405-1.405A2.032 2.032 0 0118 14.158V11a6 6 0 10-12 0v3.159c0 .538-.214 1.055-.595 1.436L4 17h5m6 0v1a3 3 0 11-6 0v-1m6 0H9"
          />
        </svg>
        {unread > 0 ? (
          <span
            aria-hidden
            className="absolute -right-0.5 -top-0.5 flex h-4 min-w-4 items-center justify-center rounded-full bg-[var(--color-danger)] px-1 text-[10px] font-bold text-white"
          >
            {unread > 9 ? "9+" : unread}
          </span>
        ) : null}
      </button>

      {open ? (
        <div
          id="notification-panel"
          role="region"
          aria-label={t("a11y.notificationsPanel")}
          className="absolute left-0 top-full z-50 mt-2 w-80 overflow-hidden rounded-xl border border-[var(--color-border)] bg-white shadow-lg"
        >
          <div className="flex items-center justify-between border-b border-[var(--color-border)] px-3 py-2">
            <p className="text-sm font-semibold text-[var(--color-ink)]">{t("a11y.notifications")}</p>
            {unread > 0 ? (
              <button
                type="button"
                onClick={markAllRead}
                className="text-xs text-[var(--color-teal-dark)] hover:underline"
              >
                {t("a11y.markAllRead")}
              </button>
            ) : null}
          </div>
          <ul className="max-h-80 overflow-y-auto">
            {items.length === 0 ? (
              <li className="px-3 py-4 text-sm text-[var(--color-ink-muted)]">
                {t("a11y.noNotifications")}
              </li>
            ) : (
              items.map((item) => (
                <li
                  key={item.id}
                  className={cn(
                    "border-b border-[var(--color-border)] last:border-0",
                    !item.isRead && "bg-[var(--color-teal-soft)]/40"
                  )}
                >
                  <Link
                    href={notificationHref(item)}
                    onClick={() => {
                      if (!item.isRead) void markRead(item.id);
                      setOpen(false);
                    }}
                    className="block px-3 py-3 hover:bg-black/[0.03]"
                  >
                    <p className="text-sm font-medium text-[var(--color-navy)]">
                      {item.title}
                    </p>
                    <p className="mt-0.5 text-xs text-[var(--color-ink-muted)]">
                      {item.body}
                    </p>
                    <p className="mt-1 text-[10px] text-[var(--color-ink-muted)]">
                      {formatDateFa(item.sentAt)}
                    </p>
                  </Link>
                </li>
              ))
            )}
          </ul>
        </div>
      ) : null}
    </div>
  );
}
