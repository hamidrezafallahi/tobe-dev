"use client";

import Link from "next/link";
import { useEffect, useRef, useState } from "react";

import PushToggle from "@components/pwa/PushToggle";
import { Icon, cx, type IconName } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";
import { setUnreadBadge } from "@lib/push";
import { useAction, useApi } from "@lib/useApi";
import type { InAppNotificationItem, InAppNotificationSummary } from "@models/index";

/** Where the event asked to send the reader; only ever a page of this site. */
function urlFromPayload(item: InAppNotificationItem): string | null {
  if (!item.payloadJson) return null;
  try {
    const url = (JSON.parse(item.payloadJson) as { url?: unknown }).url;
    return typeof url === "string" && url.startsWith("/") && !url.startsWith("//") ? url : null;
  } catch {
    return null;
  }
}

function hrefFor(item: InAppNotificationItem): string {
  const fromEvent = urlFromPayload(item);
  if (fromEvent) return fromEvent;
  if (item.templateKey === "session.soon") return "/dashboard/calendar";
  if (item.templateKey === "session.startingSoon") return "/dashboard";
  if (item.templateKey === "assignment.dueSoon") return "/dashboard/homework";
  if (item.templateKey === "invoice.debtReminder") return "/dashboard/invoices";
  return "/dashboard";
}

const ICON_BY_GROUP: Record<string, IconName> = {
  session: "video",
  assignment: "inbox",
  quiz: "quiz",
  invoice: "receipt",
  payment: "card",
  waitlist: "flag",
  institute: "megaphone",
  placement: "target",
  contact: "phone",
  review: "star",
  enrollment: "users",
  class: "users",
  attendance: "checkC",
  certificate: "file",
  staff: "note",
  backup: "db",
  feedback: "bulb",
  student: "users",
};

function iconFor(item: InAppNotificationItem): IconName {
  if (item.templateKey === "class.announcement") return "bell";
  return ICON_BY_GROUP[item.templateKey.split(".")[0]] ?? "bell";
}

const URGENT = new Set(["session.soon", "session.live", "session.cancelled", "session.notStarted", "invoice.overdue", "backup.failed"]);

/** Top-bar bell with a dropdown of in-app notifications (existing Notifications API). */
export default function NotificationsMenu() {
  const { t, ago } = useI18n();
  const [open, setOpen] = useState(false);
  const ref = useRef<HTMLDivElement>(null);
  const { data, refetch } = useApi<InAppNotificationSummary>("Notifications/mine", { id: "shell-notifs" });
  const { run } = useAction();
  const items = data?.items ?? [];
  const unread = data?.unreadCount ?? items.filter((i) => !i.isRead).length;

  useEffect(() => {
    if (data) setUnreadBadge(unread);
  }, [data, unread]);

  useEffect(() => {
    if (!open) return;
    function onDoc(e: MouseEvent) {
      if (!ref.current?.contains(e.target as Node)) setOpen(false);
    }
    function onKey(e: KeyboardEvent) {
      if (e.key === "Escape") setOpen(false);
    }
    document.addEventListener("mousedown", onDoc);
    document.addEventListener("keydown", onKey);
    return () => {
      document.removeEventListener("mousedown", onDoc);
      document.removeEventListener("keydown", onKey);
    };
  }, [open]);

  async function readAll() {
    await run("Notifications/read-all", "POST", {}, undefined, { silent: true });
    void refetch();
  }

  return (
    <div ref={ref} style={{ position: "static" }}>
      <button
        type="button"
        className={cx("btn ghost ic bell", unread > 0 && "dot")}
        aria-label={unread > 0 ? t("notif.unread", { count: unread }) : t("notif.title")}
        aria-expanded={open}
        aria-haspopup="true"
        onClick={() => {
          setOpen((o) => !o);
          if (!open) void refetch();
        }}
      >
        <Icon name="bell" />
      </button>
      {open ? (
        <div className="card raise notif-pop" role="region" aria-label={t("notif.title")}>
          <div className="flex items-center gap-3 justify-between" style={{ padding: "14px 16px", borderBottom: "1px solid var(--line-2)" }}>
            <b className="h4">{t("notif.title")}</b>
            {unread > 0 ? (
              <button type="button" className="lnk sm" onClick={() => void readAll()}>
                {t("notif.readAll")}
              </button>
            ) : null}
          </div>
          <div style={{ maxHeight: 380, overflow: "auto" }}>
            {items.length === 0 ? (
              <p className="sm mut" style={{ padding: 16 }}>
                {t("notif.empty")}
              </p>
            ) : (
              items.slice(0, 20).map((item) => (
                <Link
                  key={item.id}
                  href={hrefFor(item)}
                  className="flex items-start gap-3"
                  style={{ padding: "12px 16px", borderBottom: "1px solid var(--line-2)", background: item.isRead ? undefined : "var(--teal-0)" }}
                  onClick={() => {
                    if (!item.isRead) void run(`Notifications/${item.id}/read`, "POST", {}, undefined, { silent: true });
                    setOpen(false);
                  }}
                >
                  <span className={cx("ico", URGENT.has(item.templateKey) && "bad")}>
                    <Icon name={iconFor(item)} size="s" />
                  </span>
                  <span className="flex flex-col gap-1 min-w-0 flex-1" style={{ gap: 2 }}>
                    <b className="sm">{item.title}</b>
                    <span className="xs mut">{item.body}</span>
                    <span className="xs faint">{ago(item.sentAt)}</span>
                  </span>
                </Link>
              ))
            )}
          </div>
          <PushToggle />
          <Link
            href="/dashboard/notification-settings"
            className="flex items-center gap-3 lnk sm"
            style={{ padding: "12px 16px", borderTop: "1px solid var(--line-2)", gap: 8 }}
            onClick={() => setOpen(false)}
          >
            <Icon name="sliders" size="s" />
            {t("notif.settings")}
          </Link>
        </div>
      ) : null}
    </div>
  );
}
