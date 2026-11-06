import { browserApiBaseUrl } from "@lib/api";

/** GET a ServiceResult endpoint through the BFF and unwrap `data` (null on any failure; the caller shows its empty state). */
export async function apiGet<T>(path: string): Promise<T | null> {
  try {
    const res = await fetch(`${browserApiBaseUrl}/${path.replace(/^\//, "")}`, { credentials: "include" });
    if (!res.ok) {
      console.warn(`apiGet ${path}: refused`, res.status);
      return null;
    }
    const json = (await res.json()) as { isSuccess?: boolean; data?: T };
    return json.isSuccess === false ? null : (json.data ?? null);
  } catch (err) {
    console.warn(`apiGet ${path}: failed`, err);
    return null;
  }
}
