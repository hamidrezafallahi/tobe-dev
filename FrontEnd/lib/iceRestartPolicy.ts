/**
 * P070 — ICE restart timing (shared for docs / future tests).
 * Short disconnects often self-heal; we wait before renegotiating.
 */
export const ICE_DISCONNECT_GRACE_MS = 1500;
export const MAX_ICE_RESTART_ATTEMPTS = 3;

export type IcePeerConnectionState =
  | "new"
  | "connecting"
  | "connected"
  | "disconnected"
  | "failed"
  | "closed";

/** After grace, restart when still down — not when already recovered. */
export function shouldRunIceRestartAfterGrace(
  state: IcePeerConnectionState
): boolean {
  return state === "disconnected" || state === "failed";
}

export function canAttemptIceRestart(
  attemptsSoFar: number,
  maxAttempts = MAX_ICE_RESTART_ATTEMPTS
): boolean {
  return attemptsSoFar < maxAttempts;
}
