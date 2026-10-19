"use client";

import { useCallback } from "react";

import { useToast } from "@components/ui/overlay";
import type { ApiResponse } from "@models/index";
import { apiErrorOf } from "@lib/publicSite";
import { useCUDDataMutation, useGetData } from "@services/apiService";

/** Read endpoint → typed data (unwraps ServiceResult). */
export function useApi<T>(url: string | null | undefined, opts?: { id?: string | number; skip?: boolean }) {
  const res = useGetData<T>({ url: url ?? "", id: opts?.id ?? url ?? "none", skip: !url || opts?.skip });
  const ok = res.data?.isSuccess !== false;
  return {
    data: (ok ? res.data?.data : undefined) as T | undefined,
    error: res.data && !res.data.isSuccess ? res.data.error ?? "خطا" : res.isError ? "network" : null,
    isLoading: res.isLoading,
    isFetching: res.isFetching,
    refetch: res.refetch,
  };
}

export type ActionResult<T> = { ok: boolean; data?: T; error?: string | null; status?: number };

/** Persian messages for the most common backend errors. */
function humanError(message: string | null | undefined, status?: number): string {
  if (status === 403) return "اجازهٔ این کار را ندارید.";
  if (status === 404) return "مورد پیدا نشد.";
  if (status === 429) return "تعداد درخواست‌ها زیاد است؛ کمی بعد دوباره تلاش کنید.";
  if (!message) return "انجام نشد. دوباره تلاش کنید.";
  return message;
}

/** Mutation helper: POST/PUT/DELETE with toast on error (and optional success toast). */
export function useAction() {
  const [cud, state] = useCUDDataMutation();
  const toast = useToast();
  const run = useCallback(
    async <T = unknown>(
      url: string,
      method: "POST" | "PUT" | "DELETE" | "PATCH" = "POST",
      body?: unknown,
      okText?: string,
      opts?: { silent?: boolean }
    ): Promise<ActionResult<T>> => {
      const result = await cud({ url, method, body: body ?? {}, id: url });
      const err = apiErrorOf(result as { data?: ApiResponse<unknown> } | { error?: unknown });
      if (err) {
        const text = humanError(err.message, err.status);
        if (!opts?.silent) toast(text, true);
        return { ok: false, error: text, status: err.status };
      }
      if (okText) toast(okText);
      const data = "data" in result ? (result.data?.data as T | undefined) : undefined;
      return { ok: true, data };
    },
    [cud, toast]
  );
  return { run, busy: state.isLoading };
}
