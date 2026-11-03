/**
 * LiveKit media telemetry: stats parsing and connection-health classes.
 * Loads FrontEnd/lib/media/telemetry.ts directly (Node 22.18+/23.6+ strips the types).
 * Run: node scripts/livekit-media-unit.mjs
 */
import assert from "node:assert/strict";

import { aggregate, classifyHealth, lossPercent, summarizeStats } from "../lib/media/telemetry.ts";

const thresholds = {
  degraded: { lossPct: 2, rttMs: 250, jitterMs: 30 },
  poor: { lossPct: 8, rttMs: 500, jitterMs: 60 },
};

let passed = 0;
function test(name, fn) {
  fn();
  passed += 1;
  console.log(`ok - ${name}`);
}

// A Chrome-shaped receiver report: Opus audio, VP8 video, selected UDP host pair.
const receiverReport = new Map(
  [
    { id: "T1", type: "transport", selectedCandidatePairId: "CP1" },
    { id: "CP1", type: "candidate-pair", localCandidateId: "L1", remoteCandidateId: "R1", currentRoundTripTime: 0.042, availableIncomingBitrate: 2_500_000 },
    { id: "CP2", type: "candidate-pair", localCandidateId: "L2", remoteCandidateId: "R1", currentRoundTripTime: 0.9 },
    { id: "L1", type: "local-candidate", candidateType: "srflx", protocol: "udp" },
    { id: "L2", type: "local-candidate", candidateType: "relay", protocol: "udp", relayProtocol: "tls" },
    { id: "R1", type: "remote-candidate", candidateType: "host", protocol: "udp" },
    { id: "C1", type: "codec", mimeType: "audio/opus" },
    { id: "C2", type: "codec", mimeType: "video/VP8" },
    { id: "IA", type: "inbound-rtp", kind: "audio", codecId: "C1", packetsReceived: 980, packetsLost: 20, jitter: 0.012 },
    {
      id: "IV",
      type: "inbound-rtp",
      kind: "video",
      codecId: "C2",
      packetsReceived: 5000,
      packetsLost: 0,
      jitter: 0.02,
      framesReceived: 600,
      framesDropped: 3,
      framesPerSecond: 20,
      frameWidth: 640,
      frameHeight: 360,
    },
  ].map((e) => [e.id, e])
);

test("summarizeStats reads codecs, candidate pair and inbound counters", () => {
  const s = summarizeStats(receiverReport);
  assert.deepEqual(s.transport, {
    rttMs: 42,
    availableOutgoingBitrate: null,
    availableIncomingBitrate: 2_500_000,
    localCandidateType: "srflx",
    remoteCandidateType: "host",
    protocol: "udp",
    relayProtocol: null,
  });
  const audio = s.inbound.find((i) => i.kind === "audio");
  const video = s.inbound.find((i) => i.kind === "video");
  assert.equal(audio.codec, "opus");
  assert.equal(audio.jitterMs, 12);
  assert.equal(audio.packetsLost, 20);
  assert.equal(video.codec, "vp8");
  assert.equal(video.frameWidth, 640);
  assert.equal(video.framesDropped, 3);
  assert.equal(s.outbound.length, 0);
});

test("summarizeStats falls back to the selected pair flag (Firefox) and reads relay protocol", () => {
  const s = summarizeStats([
    { id: "CP", type: "candidate-pair", selected: true, localCandidateId: "L", remoteCandidateId: "R", currentRoundTripTime: 0.3 },
    { id: "L", type: "local-candidate", candidateType: "relay", protocol: "udp", relayProtocol: "tls" },
    { id: "R", type: "remote-candidate", candidateType: "host", protocol: "udp" },
  ]);
  assert.equal(s.transport.localCandidateType, "relay");
  assert.equal(s.transport.relayProtocol, "tls");
  assert.equal(s.transport.rttMs, 300);
});

test("summarizeStats reads simulcast layers and the SFU's receiver report", () => {
  const s = summarizeStats([
    { id: "C", type: "codec", mimeType: "video/VP8" },
    { id: "O1", type: "outbound-rtp", kind: "video", rid: "q", codecId: "C", bytesSent: 1000, frameWidth: 320, frameHeight: 180, qualityLimitationReason: "none" },
    { id: "O2", type: "outbound-rtp", kind: "video", rid: "f", codecId: "C", bytesSent: 9000, frameWidth: 1280, frameHeight: 720, qualityLimitationReason: "bandwidth" },
    { id: "RI", type: "remote-inbound-rtp", localId: "O2", fractionLost: 0.05, jitter: 0.004, roundTripTime: 0.08 },
  ]);
  assert.equal(s.outbound.length, 2);
  const top = s.outbound.find((o) => o.rid === "f");
  assert.equal(top.qualityLimitationReason, "bandwidth");
  assert.equal(top.remoteLossPct, 5);
  assert.equal(top.remoteRttMs, 80);
  assert.equal(top.remoteJitterMs, 4);
});

test("lossPercent uses the interval when a previous sample exists", () => {
  assert.equal(lossPercent({ packetsLost: 20, packetsReceived: 980 }), 2);
  assert.equal(lossPercent({ packetsLost: 30, packetsReceived: 1070 }, { packetsLost: 20, packetsReceived: 980 }), 10);
  assert.equal(lossPercent({ packetsLost: 0, packetsReceived: 0 }), 0);
  // Counters reset after a reconnect: never negative.
  assert.equal(lossPercent({ packetsLost: 0, packetsReceived: 10 }, { packetsLost: 50, packetsReceived: 900 }), 0);
});

test("classifyHealth distinguishes the five states", () => {
  const base = { state: "connected", quality: "excellent", lossPct: 0, rttMs: 40, jitterMs: 5 };
  assert.equal(classifyHealth(base, thresholds), "healthy");
  assert.equal(classifyHealth({ ...base, rttMs: 300 }, thresholds), "degraded");
  assert.equal(classifyHealth({ ...base, lossPct: 3 }, thresholds), "degraded");
  assert.equal(classifyHealth({ ...base, jitterMs: 70 }, thresholds), "poor");
  assert.equal(classifyHealth({ ...base, lossPct: 9 }, thresholds), "poor");
  assert.equal(classifyHealth({ ...base, quality: "poor" }, thresholds), "poor");
  assert.equal(classifyHealth({ ...base, quality: "lost" }, thresholds), "poor");
  assert.equal(classifyHealth({ ...base, state: "reconnecting" }, thresholds), "reconnecting");
  assert.equal(classifyHealth({ ...base, state: "signalReconnecting" }, thresholds), "reconnecting");
  assert.equal(classifyHealth({ ...base, state: "disconnected" }, thresholds), "disconnected");
  assert.equal(classifyHealth({ ...base, lossPct: null, rttMs: null, jitterMs: null }, thresholds), "healthy");
});

test("aggregate keeps the worst numbers and ignores missing ones", () => {
  assert.deepEqual(
    aggregate([
      { lossPct: 1, rttMs: 40, jitterMs: null },
      { lossPct: 4, rttMs: null, jitterMs: 12 },
      { lossPct: null, rttMs: 90, jitterMs: null },
    ]),
    { lossPct: 4, rttMs: 90, jitterMs: 12 }
  );
  assert.deepEqual(aggregate([]), { lossPct: null, rttMs: null, jitterMs: null });
});

console.log(`\n${passed} passed`);
