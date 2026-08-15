"use client";

import { useSearchParams } from "next/navigation";
import { Suspense, useState } from "react";

import Button from "@components/atoms/Button";
import DashboardLayout from "@components/templates/DashboardLayout";
import { hasStaffAccess } from "@lib/utils";
import { useCUDDataMutation } from "@services/apiService";
import { useAppSelector } from "@store/index";

function SandboxInner() {
  const role = useAppSelector((s) => s.auth.role);
  const canManage = hasStaffAccess(role);
  const params = useSearchParams();
  const authority = params.get("authority") ?? "";
  const [cud] = useCUDDataMutation();
  const [message, setMessage] = useState("");
  const [busy, setBusy] = useState(false);
  const [done, setDone] = useState(false);

  async function finish(success: boolean) {
    if (!authority) {
      setMessage("authority موجود نیست.");
      return;
    }
    setBusy(true);
    setMessage("");
    try {
      const result = await cud({
        url: "Invoices/gateway/verify",
        method: "POST",
        body: { authority, success },
        id: authority,
      });
      if ("data" in result && result.data?.isSuccess) {
        setDone(true);
        setMessage(
          success
            ? "پرداخت sandbox با موفقیت ثبت شد."
            : "پرداخت sandbox لغو شد؛ فاکتور بدون تغییر ماند."
        );
      } else {
        const err = "data" in result ? result.data?.error : null;
        setMessage(err || "تأیید پرداخت ناموفق بود.");
      }
    } finally {
      setBusy(false);
    }
  }

  if (!canManage) {
    return (
      <p className="text-sm text-[var(--color-ink-muted)]">
        دسترسی به sandbox درگاه ندارید.
      </p>
    );
  }

  return (
    <div className="mx-auto max-w-lg space-y-4 rounded-xl border border-[var(--color-border)] bg-white p-6">
      <p className="text-sm text-[var(--color-ink-muted)]">
        درگاه محلی sandbox (P064) — بدون PSP واقعی. فقط برای تست.
      </p>
      <p className="break-all text-sm font-medium text-[var(--color-ink)]">
        Authority: {authority || "—"}
      </p>
      {message ? (
        <p className="text-sm text-[var(--color-ink-muted)]">{message}</p>
      ) : null}
      {!done ? (
        <div className="flex flex-wrap gap-2">
          <Button disabled={busy || !authority} onClick={() => void finish(true)}>
            پرداخت موفق
          </Button>
          <Button
            variant="outline"
            disabled={busy || !authority}
            onClick={() => void finish(false)}
          >
            لغو / ناموفق
          </Button>
        </div>
      ) : null}
    </div>
  );
}

export default function GatewaySandboxPage() {
  return (
    <DashboardLayout title="Sandbox درگاه آنلاین">
      <Suspense
        fallback={
          <p className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
        }
      >
        <SandboxInner />
      </Suspense>
    </DashboardLayout>
  );
}
