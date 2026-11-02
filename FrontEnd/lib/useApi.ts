"use client";

import { useCallback } from "react";

import { useToast } from "@components/ui/overlay";
import { useI18n, type TFunction } from "@lib/i18n/useI18n";
import type { ApiResponse } from "@models/index";
import { apiErrorOf } from "@lib/publicSite";
import { useCUDDataMutation, useGetData } from "@services/apiService";

/** Read endpoint → typed data (unwraps ServiceResult). */
export function useApi<T>(url: string | null | undefined, opts?: { id?: string | number; skip?: boolean }) {
  const { t } = useI18n();
  const res = useGetData<T>({ url: url ?? "", id: opts?.id ?? url ?? "none", skip: !url || opts?.skip });
  const ok = res.data?.isSuccess !== false;
  return {
    data: (ok ? res.data?.data : undefined) as T | undefined,
    error: res.data && !res.data.isSuccess ? res.data.error ?? t("common.error") : res.isError ? "network" : null,
    isLoading: res.isLoading,
    isFetching: res.isFetching,
    refetch: res.refetch,
  };
}

export type ActionResult<T> = { ok: boolean; data?: T; error?: string | null; status?: number };

/** Readable messages for the most common backend errors (other messages come from the API as they are). */
function humanError(t: TFunction, message: string | null | undefined, status?: number): string {
  if (status === 403) return t("api.forbidden");
  if (status === 404) return t("api.notFound");
  if (status === 429) return t("api.tooMany");
  if (!message) return t("api.failed");
  return message;
}

/** Mutation helper: POST/PUT/DELETE with toast on error (and optional success toast). */
export function useAction() {
  const { t } = useI18n();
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
        const text = humanError(t, err.message, err.status);
        if (!opts?.silent) toast(text, true);
        return { ok: false, error: text, status: err.status };
      }
      if (okText) toast(okText);
      const data = "data" in result ? (result.data?.data as T | undefined) : undefined;
      return { ok: true, data };
    },
    [cud, toast, t]
  );
  return { run, busy: state.isLoading };
}
