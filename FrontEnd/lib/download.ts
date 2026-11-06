import { browserApiBaseUrl } from "@lib/api";
import { NETWORK_FAILURE, failureFromResponse, type ApiFailure } from "@lib/errors";

/** Download an authenticated API file (PDF, CSV…) through the BFF. Returns null on success, or what went wrong. */
export async function downloadApiFile(path: string, fileName: string): Promise<ApiFailure | null> {
  try {
    const res = await fetch(`${browserApiBaseUrl}/${path.replace(/^\//, "")}`, { credentials: "include" });
    if (!res.ok) return await failureFromResponse(res);
    const blob = await res.blob();
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url;
    a.download = fileName;
    document.body.appendChild(a);
    a.click();
    a.remove();
    URL.revokeObjectURL(url);
    return null;
  } catch {
    return NETWORK_FAILURE;
  }
}
