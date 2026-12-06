"use client";

import { useCallback, useMemo } from "react";

import { useToast } from "@components/ui/overlay";
import { errorText, failureFromRtk, type ApiFailure } from "@lib/errors";
import { useI18n } from "@lib/i18n/useI18n";
import { useCUDDataMutation, useGetData } from "@services/apiService";

/** Read endpoint → typed data (unwraps ServiceResult). */
export function useApi<T>(url: string | null | undefined, opts?: { id?: string | number; skip?: boolean; fresh?: boolean }) {
  const { locale } = useI18n();
  const res = useGetData<T>({ url: url ?? "", id: opts?.id ?? url ?? "none", skip: !url || opts?.skip, fresh: opts?.fresh });
  const ok = res.data?.isSuccess !== false;
  const failure = useMemo(() => (res.isError || !ok ? failureFromRtk({ data: res.data, error: res.error }) : null), [res.isError, res.error, res.data, ok]);
  return {
    data: (ok ? res.data?.data : undefined) as T | undefined,
    currentData: (res.currentData?.isSuccess !== false ? res.currentData?.data : undefined) as T | undefined,
    /** What went wrong, in the visitor's language; null while there is no failure. */
    error: failure ? errorText(failure, locale) : null,
    failure,
    isLoading: res.isLoading,
    isFetching: res.isFetching,
    refetch: res.refetch,
  };
}

export type ActionResult<T> = { ok: boolean; data?: T; error?: string | null; status?: number; failure?: ApiFailure };

/** Mutation helper: POST/PUT/DELETE with toast on error (and optional success toast). */
export function useAction() {
  const { locale } = useI18n();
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
      const failure = failureFromRtk(result);
      if (failure) {
        const text = errorText(failure, locale);
        if (!opts?.silent) toast(text, true);
        return { ok: false, error: text, status: failure.status, failure };
      }
      if (okText) toast(okText);
      const data = "data" in result ? (result.data?.data as T | undefined) : undefined;
      return { ok: true, data };
    },
    [cud, toast, locale]
  );
  return { run, busy: state.isLoading };
}
