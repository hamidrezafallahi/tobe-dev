import { browserApiBaseUrl } from "@lib/api";
import { ABORTED_FAILURE, NETWORK_FAILURE, errorText, failureOf, type ApiFailure } from "@lib/errors";
import { endSession, hasSessionFlag, refreshSession } from "@lib/session";

export type UploadOutcome<T> =
  | { ok: true; data: T }
  | { ok: false; error: string; failure: ApiFailure; status: number; aborted?: boolean; tokenRejected?: boolean };

export type UploadHandle<T> = { done: Promise<UploadOutcome<T>>; abort: () => void };

function send<T>(url: string, form: FormData, onProgress: (sent: number, total: number) => void, xhrRef: { current: XMLHttpRequest | null }) {
  return new Promise<UploadOutcome<T>>((resolve) => {
    const xhr = new XMLHttpRequest();
    xhrRef.current = xhr;
    xhr.open("POST", url);
    xhr.withCredentials = true;
    xhr.upload.onprogress = (e) => {
      if (e.lengthComputable) onProgress(e.loaded, e.total);
    };
    xhr.onload = () => {
      let body: { isSuccess?: boolean; data?: T } | null = null;
      try {
        body = JSON.parse(xhr.responseText);
      } catch {
        body = null;
      }
      if (xhr.status >= 200 && xhr.status < 300 && body?.isSuccess !== false)
        resolve({ ok: true, data: body?.data as T });
      else {
        const failure = failureOf(xhr.status, body);
        resolve({
          ok: false,
          status: xhr.status,
          failure,
          error: errorText(failure),
          tokenRejected: xhr.status === 401 && xhr.getResponseHeader("www-authenticate") !== null,
        });
      }
    };
    xhr.onerror = () => resolve({ ok: false, status: 0, failure: NETWORK_FAILURE, error: errorText(NETWORK_FAILURE) });
    xhr.onabort = () => resolve({ ok: false, status: 0, failure: ABORTED_FAILURE, error: errorText(ABORTED_FAILURE), aborted: true });
    xhr.send(form);
  });
}

/**
 * Multipart POST through the BFF with upload progress (fetch cannot report it). On 401 the session is
 * refreshed once and the upload sent again, like the RTK base query does; a session that cannot be renewed
 * sends the user to the login page.
 */
export function uploadWithProgress<T>(path: string, form: FormData, onProgress: (sent: number, total: number) => void): UploadHandle<T> {
  const xhrRef: { current: XMLHttpRequest | null } = { current: null };
  let aborted = false;
  const url = `${browserApiBaseUrl}/${path}`;
  const done = (async (): Promise<UploadOutcome<T>> => {
    const first = await send<T>(url, form, onProgress, xhrRef);
    if (first.ok || !first.tokenRejected || aborted) return first;
    const signedIn = hasSessionFlag();
    const refreshed = await refreshSession();
    if (refreshed === "ended") void endSession(signedIn);
    if (refreshed !== "ok" || aborted) return first;
    const second = await send<T>(url, form, onProgress, xhrRef);
    if (!second.ok && second.tokenRejected) void endSession(signedIn);
    return second;
  })();
  return {
    done,
    abort: () => {
      aborted = true;
      xhrRef.current?.abort();
    },
  };
}
