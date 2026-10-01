const STORAGE_PREFIX = "classroom:kicked:";

export const CLASSROOM_REMOVED_PATH = "/classroom/removed";

export function classroomKickStorageKey(sessionId: string): string {
  return `${STORAGE_PREFIX}${sessionId}`;
}

export function markClassroomKicked(sessionId: string): void {
  if (typeof sessionStorage === "undefined") return;
  try {
    sessionStorage.setItem(classroomKickStorageKey(sessionId), "1");
  } catch {
    // ignore quota / private mode
  }
}

/** True when this tab was removed from the session earlier (survives reloads until the tab closes). */
export function wasClassroomKicked(sessionId: string): boolean {
  if (typeof sessionStorage === "undefined") return false;
  try {
    return sessionStorage.getItem(classroomKickStorageKey(sessionId)) === "1";
  } catch {
    return false;
  }
}

export function clearAllClassroomKickedFlags(): void {
  if (typeof sessionStorage === "undefined") return;
  try {
    const keys: string[] = [];
    for (let i = 0; i < sessionStorage.length; i += 1) {
      const key = sessionStorage.key(i);
      if (key?.startsWith(STORAGE_PREFIX)) keys.push(key);
    }
    keys.forEach((key) => sessionStorage.removeItem(key));
  } catch {
    // ignore
  }
}

/** Full navigation so SignalR, WebRTC, and leftover media players cannot keep the classroom UI. */
export function leaveClassroomAfterKick(): void {
  window.location.replace(CLASSROOM_REMOVED_PATH);
}
