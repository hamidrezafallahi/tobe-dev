"use client";

import Link from "next/link";
import { useEffect, useRef, useState } from "react";

import { Icon, cx, type IconName } from "@components/ui/kit";
import { agoFa, fa } from "@lib/fa";
import { useAction, useApi } from "@lib/useApi";
import type { InAppNotificationItem, InAppNotificationSummary } from "@models/index";

function hrefFor(item: InAppNotificationItem): string {
  if (item.templateKey === "session.soon") return "/dashboard/calendar";
  if (item.templateKey === "assignment.dueSoon") return "/dashboard/homework";
  if (item.templateKey === "invoice.debtReminder") return "/dashboard/invoices";
  return "/dashboard";
}

function iconFor(item: InAppNotificationItem): IconName {
  if (item.templateKey === "session.soon") return "video";
  if (item.templateKey === "assignment.dueSoon") return "inbox";
  if (item.templateKey === "invoice.debtReminder") return "receipt";
  if (item.templateKey === "waitlist.offered") return "flag";
  return "bell";
}

/** Top-bar bell with a dropdown of in-app notifications (existing Notifications API). */
export default function NotificationsMenu() {
  const [open, setOpen] = useState(false);
  const ref = useRef<HTMLDivElement>(null);
  const { data, refetch } = useApi<InAppNotificationSummary>("Notifications/mine", { id: "shell-notifs" });
  const { run } = useAction();
  const items = data?.items ?? [];
  const unread = data?.unreadCount ?? items.filter((i) => !i.isRead).length;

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
        aria-label={unread > 0 ? `اعلان‌ها، ${fa(unread)} مورد جدید` : "اعلان‌ها"}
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
        <div className="card raise notif-pop" role="region" aria-label="اعلان‌ها">
          <div className="row between" style={{ padding: "14px 16px", borderBottom: "1px solid var(--line-2)" }}>
            <b className="h4">اعلان‌ها</b>
            {unread > 0 ? (
              <button type="button" className="lnk sm" onClick={() => void readAll()}>
                همه را خواندم
              </button>
            ) : null}
          </div>
          <div style={{ maxHeight: 380, overflow: "auto" }}>
            {items.length === 0 ? (
              <p className="sm mut" style={{ padding: 16 }}>
                اعلان تازه‌ای ندارید.
              </p>
            ) : (
              items.slice(0, 20).map((item) => (
                <Link
                  key={item.id}
                  href={hrefFor(item)}
                  className="row top"
                  style={{ padding: "12px 16px", borderBottom: "1px solid var(--line-2)", background: item.isRead ? undefined : "var(--teal-0)" }}
                  onClick={() => {
                    if (!item.isRead) void run(`Notifications/${item.id}/read`, "POST", {}, undefined, { silent: true });
                    setOpen(false);
                  }}
                >
                  <span className={cx("ico", item.templateKey === "session.soon" && "bad")}>
                    <Icon name={iconFor(item)} size="s" />
                  </span>
                  <span className="col gap-xs grow" style={{ gap: 2 }}>
                    <b className="sm">{item.title}</b>
                    <span className="xs mut">{item.body}</span>
                    <span className="xs faint">{agoFa(item.sentAt)}</span>
                  </span>
                </Link>
              ))
            )}
          </div>
        </div>
      ) : null}
    </div>
  );
}
