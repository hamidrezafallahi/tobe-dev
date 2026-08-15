/**
 * Smoke for P078 packet-loss proxy math (no browser RTC needed).
 * Run: node scripts/session-quality-stats-smoke.mjs
 */
import assert from "node:assert/strict";

function packetLossPercent(lost, received) {
  const total = Math.max(0, lost) + Math.max(0, received);
  if (total <= 0) return 0;
  return Math.min(100, (Math.max(0, lost) / total) * 100);
}

function packetLossProxyFromDelta(prev, curr) {
  const dLost = Math.max(0, curr.packetsLost - prev.packetsLost);
  const dRecv = Math.max(0, curr.packetsReceived - prev.packetsReceived);
  return packetLossPercent(dLost, dRecv);
}

function extractInboundCounters(stats) {
  let packetsLost = 0;
  let packetsReceived = 0;
  let rttMs = null;
  for (const [, report] of stats) {
    if (report.type === "inbound-rtp") {
      packetsLost += Number(report.packetsLost ?? 0);
      packetsReceived += Number(report.packetsReceived ?? 0);
    }
    if (
      report.type === "candidate-pair" &&
      typeof report.currentRoundTripTime === "number"
    ) {
      rttMs = report.currentRoundTripTime * 1000;
    }
  }
  return { packetsLost, packetsReceived, rttMs };
}

assert.equal(packetLossPercent(0, 100), 0);
assert.equal(packetLossPercent(10, 90), 10);
assert.equal(packetLossPercent(0, 0), 0);

const prev = { packetsLost: 5, packetsReceived: 95, rttMs: 40 };
const curr = { packetsLost: 15, packetsReceived: 185, rttMs: 55 };
// delta: lost 10, recv 90 → 10%
assert.equal(packetLossProxyFromDelta(prev, curr), 10);

const map = new Map([
  ["a", { type: "inbound-rtp", packetsLost: 2, packetsReceived: 98 }],
  ["b", { type: "candidate-pair", currentRoundTripTime: 0.042 }],
]);
const extracted = extractInboundCounters(map);
assert.equal(extracted.packetsLost, 2);
assert.equal(extracted.packetsReceived, 98);
assert.equal(extracted.rttMs, 42);

console.log("P078_SESSION_QUALITY_STATS_OK");
