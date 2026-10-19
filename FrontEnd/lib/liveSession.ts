"use client";

import { useCallback, useState } from "react";

import { useToast } from "@components/ui/overlay";
import type { ApiResponse } from "@models/index";
import { useCUDDataMutation } from "@services/apiService";

type LiveSessionLite = { id?: number; Id?: number; classId?: number };

function idOf(s: LiveSessionLite | null | undefined): number | null {
  const id = s?.id ?? s?.Id;
  return id != null && Number.isFinite(Number(id)) ? Number(id) : null;
}

/**
 * Open (or re-enter) the live room of a class. A live session must attach to an occurrence (P079):
 * pass occurrenceId when known, otherwise today's first occurrence of the class is used.
 */
export function useOpenLiveSession() {
  const [cud] = useCUDDataMutation();
  const toast = useToast();
  const [busy, setBusy] = useState<number | null>(null);

  const open = useCallback(
    async (classId: number, occurrenceId?: number | null) => {
      setBusy(classId);
      try {
        const active = (await cud({ url: "LiveSessions/active", method: "GET" }).unwrap()) as ApiResponse<LiveSessionLite[]>;
        const existing = (active.data ?? []).find((s) => Number(s.classId) === classId);
        const existingId = idOf(existing);
        if (existingId) {
          window.location.href = `/classroom/${existingId}`;
          return true;
        }

        let occId = occurrenceId ?? null;
        if (!occId) {
          const from = new Date();
          from.setUTCHours(0, 0, 0, 0);
          const to = new Date(from);
          to.setUTCDate(to.getUTCDate() + 1);
          const occ = (await cud({
            url: `Occurrences?classId=${classId}&fromUtc=${encodeURIComponent(from.toISOString())}&toUtc=${encodeURIComponent(to.toISOString())}`,
            method: "GET",
          }).unwrap()) as ApiResponse<Array<{ id: number; status: string }>>;
          occId = (occ.data ?? []).find((o) => o.status !== "Cancelled")?.id ?? null;
        }
        if (!occId) {
          toast("امروز جلسه‌ای در تقویم این کلاس نیست. از تقویم یک جلسه انتخاب کنید یا جلسهٔ جبرانی بسازید.", true);
          return false;
        }

        const res = (await cud({ url: "LiveSessions/open", method: "POST", body: { classId, occurrenceId: occId } }).unwrap()) as ApiResponse<LiveSessionLite>;
        const id = idOf(res.data);
        if (res.isSuccess && id) {
          window.location.href = `/classroom/${id}`;
          return true;
        }
        toast(res.error || "باز کردن جلسه ممکن نشد.", true);
        return false;
      } catch (err) {
        const data = (err as { data?: { error?: string } })?.data;
        toast(data?.error || "باز کردن جلسه ممکن نشد.", true);
        return false;
      } finally {
        setBusy(null);
      }
    },
    [cud, toast]
  );

  return { open, busy };
}
