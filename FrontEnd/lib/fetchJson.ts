import { browserApiBaseUrl } from "@lib/api";

/** GET a ServiceResult endpoint through the BFF and unwrap `data` (null on any failure). */
export async function apiGet<T>(path: string): Promise<T | null> {
  try {
    const res = await fetch(`${browserApiBaseUrl}/${path.replace(/^\//, "")}`, { credentials: "include" });
    if (!res.ok) return null;
    const json = (await res.json()) as { isSuccess?: boolean; data?: T };
    return json.isSuccess === false ? null : (json.data ?? null);
  } catch {
    return null;
  }
}
