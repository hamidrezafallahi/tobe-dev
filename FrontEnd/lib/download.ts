import { browserApiBaseUrl } from "@lib/api";

/** Download an authenticated API file (PDF, CSV…) through the BFF. Returns false when the server refused it. */
export async function downloadApiFile(path: string, fileName: string): Promise<boolean> {
  try {
    const res = await fetch(`${browserApiBaseUrl}/${path.replace(/^\//, "")}`, { credentials: "include" });
    if (!res.ok) return false;
    const blob = await res.blob();
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url;
    a.download = fileName;
    document.body.appendChild(a);
    a.click();
    a.remove();
    URL.revokeObjectURL(url);
    return true;
  } catch {
    return false;
  }
}
