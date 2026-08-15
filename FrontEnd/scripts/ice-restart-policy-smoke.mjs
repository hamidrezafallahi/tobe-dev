/**
 * P070 — smoke for ICE restart policy (no browser).
 * Keep constants in sync with FrontEnd/lib/iceRestartPolicy.ts
 * Run: node scripts/ice-restart-policy-smoke.mjs
 */
import assert from "node:assert/strict";

const ICE_DISCONNECT_GRACE_MS = 1500;
const MAX_ICE_RESTART_ATTEMPTS = 3;

function shouldRunIceRestartAfterGrace(state) {
  return state === "disconnected" || state === "failed";
}

function canAttemptIceRestart(attemptsSoFar, maxAttempts = MAX_ICE_RESTART_ATTEMPTS) {
  return attemptsSoFar < maxAttempts;
}

assert.equal(ICE_DISCONNECT_GRACE_MS, 1500);
assert.equal(canAttemptIceRestart(0), true);
assert.equal(canAttemptIceRestart(2), true);
assert.equal(canAttemptIceRestart(3), false);
assert.equal(shouldRunIceRestartAfterGrace("disconnected"), true);
assert.equal(shouldRunIceRestartAfterGrace("failed"), true);
assert.equal(shouldRunIceRestartAfterGrace("connected"), false);
assert.equal(shouldRunIceRestartAfterGrace("connecting"), false);

console.log("P070_ICE_RESTART_POLICY_OK");
