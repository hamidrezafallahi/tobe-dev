import { serverApiBaseUrl } from "@lib/api";

// Fail closed if configuration is unavailable. The API independently enforces the same gate.
export async function publicRegistrationEnabled(): Promise<boolean> {
  try {
    const response = await fetch(`${serverApiBaseUrl}/Identity/registration-status`, {
      cache: "no-store", signal: AbortSignal.timeout(3000),
    });
    if (!response.ok) return false;
    const value = await response.json();
    return value?.enabled === true;
  } catch { return false; }
}
