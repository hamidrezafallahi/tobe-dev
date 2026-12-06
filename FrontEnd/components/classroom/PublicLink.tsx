"use client";

import { useState } from "react";

import { Icon } from "@components/ui/kit";
import { Modal, useToast } from "@components/ui/overlay";
import { useAction, useApi } from "@lib/useApi";

type PublicLink = { sessionId: number; token: string | null };

/** Teacher: create, copy or turn off the shareable link of this live class. */
export function PublicLinkModal({ open, sessionId, onClose }: { open: boolean; sessionId: string; onClose: () => void }) {
  const toast = useToast();
  const { run, busy } = useAction();
  const { data, refetch } = useApi<PublicLink>(open ? `LiveSessions/${sessionId}/public-link` : null, { id: `public-link-${sessionId}` });
  // undefined = nothing changed here yet, show what the server has.
  const [changed, setToken] = useState<string | null | undefined>(undefined);
  const token = changed !== undefined ? changed : data?.token ?? null;

  const url = token && typeof window !== "undefined" ? `${window.location.origin}/join/${token}` : "";

  async function enable() {
    const r = await run<PublicLink>(`LiveSessions/${sessionId}/public-link`, "POST", {}, "لینک عمومی کلاس ساخته شد");
    if (r.ok && r.data) setToken(r.data.token);
  }

  async function disable() {
    const r = await run(`LiveSessions/${sessionId}/public-link`, "DELETE", undefined, "لینک عمومی غیرفعال شد");
    if (r.ok) {
      setToken(null);
      void refetch();
    }
  }

  async function copy() {
    try {
      await navigator.clipboard.writeText(url);
      toast("لینک کپی شد");
    } catch {
      toast("کپی نشد؛ لینک را دستی انتخاب و کپی کنید.", true);
    }
  }

  return (
    <Modal
      open={open}
      onClose={onClose}
      title="لینک عمومی کلاس"
      footer={
        token ? (
          <>
            <button type="button" className="btn bad-o" disabled={busy} onClick={() => void disable()}>
              غیرفعال کردن لینک
            </button>
            <button type="button" className="btn pri min-w-0 flex-1" onClick={() => void copy()}>
              <Icon name="copy" size="s" />
              کپی لینک
            </button>
          </>
        ) : (
          <>
            <button type="button" className="btn sec min-w-0 flex-1" onClick={onClose}>
              انصراف
            </button>
            <button type="button" className="btn pri min-w-0 flex-1" disabled={busy} onClick={() => void enable()}>
              <Icon name="link" size="s" />
              ساخت لینک
            </button>
          </>
        )
      }
    >
      <div className="flex flex-col gap-4">
        <p className="sm">
          هر کس این لینک را داشته باشد می‌تواند به همین جلسه بیاید؛ با حساب کاربری‌اش، یا بدون حساب و فقط با نوشتن نامش به‌عنوان مهمان. مهمان‌ها با برچسب «(مهمان)» کنار نامشان دیده می‌شوند و جز همین کلاس به بخش دیگری دسترسی ندارند. قفل ورود، اتاق انتظار و ظرفیت کلاس برای آن‌ها هم اعمال می‌شود.
        </p>
        {token ? (
          <input className="inp ltr lat" value={url} readOnly onFocus={(e) => e.currentTarget.select()} aria-label="لینک عمومی کلاس" />
        ) : null}
        <p className="xs mut">با غیرفعال کردن لینک یا پایان کلاس، لینک دیگر کار نمی‌کند.</p>
      </div>
    </Modal>
  );
}
