/*
 * Connection-quality telemetry for the LiveKit provider, read from standard WebRTC getStats() reports
 * (RTCRtpSender/RTCRtpReceiver.getStats through the SDK's getRTCStatsReport()). Pure functions with no
 * imports, so scripts/livekit-media-unit.mjs can load this file directly under Node.
 * Nothing here touches audio or video content, names or emails: only counters, codecs and candidate types.
 */

export type ConnectionHealth = "healthy" | "degraded" | "poor" | "reconnecting" | "disconnected";

/** LiveKit's server-computed quality, lower-cased (ConnectionQuality enum values). */
export type LiveKitQuality = "excellent" | "good" | "poor" | "lost" | "unknown";

export type HealthThresholds = {
  degraded: { lossPct: number; rttMs: number; jitterMs: number };
  poor: { lossPct: number; rttMs: number; jitterMs: number };
};

export type StatsEntry = { type?: string; id?: string; [key: string]: unknown };

export type TransportStats = {
  rttMs: number | null;
  availableOutgoingBitrate: number | null;
  availableIncomingBitrate: number | null;
  /** host | srflx | prflx | relay */
  localCandidateType: string | null;
  remoteCandidateType: string | null;
  /** udp | tcp — the transport the selected pair really uses. */
  protocol: string | null;
  /** For relay candidates: udp | tcp | tls between browser and TURN. */
  relayProtocol: string | null;
};

export type InboundStats = {
  kind: "audio" | "video";
  codec: string | null;
  packetsReceived: number;
  packetsLost: number;
  jitterMs: number | null;
  framesReceived: number | null;
  framesDropped: number | null;
  framesPerSecond: number | null;
  frameWidth: number | null;
  frameHeight: number | null;
};

export type OutboundStats = {
  kind: "audio" | "video";
  /** Simulcast layer (q/h/f) when present. */
  rid: string | null;
  codec: string | null;
  bytesSent: number;
  framesPerSecond: number | null;
  frameWidth: number | null;
  frameHeight: number | null;
  /** none | cpu | bandwidth | other */
  qualityLimitationReason: string | null;
  /** From the SFU's receiver report. */
  remoteLossPct: number | null;
  remoteJitterMs: number | null;
  remoteRttMs: number | null;
};

export type StatsSummary = {
  transport: TransportStats | null;
  inbound: InboundStats[];
  outbound: OutboundStats[];
};

function num(v: unknown): number | null {
  return typeof v === "number" && Number.isFinite(v) ? v : null;
}

function str(v: unknown): string | null {
  return typeof v === "string" && v ? v : null;
}

function round(v: number | null, digits = 1): number | null {
  if (v == null) return null;
  const f = 10 ** digits;
  return Math.round(v * f) / f;
}

function toEntries(report: Iterable<StatsEntry> | Iterable<[string, StatsEntry]> | { forEach: unknown }): StatsEntry[] {
  const out: StatsEntry[] = [];
  const maybeMap = report as { forEach?: (cb: (v: StatsEntry) => void) => void };
  if (typeof maybeMap.forEach === "function" && !(Symbol.iterator in Object(report))) {
    maybeMap.forEach((v) => out.push(v));
    return out;
  }
  for (const item of report as Iterable<StatsEntry | [string, StatsEntry]>) {
    out.push(Array.isArray(item) ? item[1] : item);
  }
  return out;
}

/** Codec "audio/opus" → "opus". */
function codecName(byId: Map<string, StatsEntry>, codecId: unknown): string | null {
  const codec = typeof codecId === "string" ? byId.get(codecId) : undefined;
  const mime = str(codec?.mimeType);
  return mime ? mime.split("/").pop()!.toLowerCase() : null;
}

/** The candidate pair actually carrying media: the transport's selected pair, else a nominated succeeded one. */
function selectedPair(entries: StatsEntry[], byId: Map<string, StatsEntry>): StatsEntry | undefined {
  for (const e of entries) {
    if (e.type === "transport" && typeof e.selectedCandidatePairId === "string") {
      const pair = byId.get(e.selectedCandidatePairId);
      if (pair) return pair;
    }
  }
  return (
    entries.find((e) => e.type === "candidate-pair" && e.selected === true) ??
    entries.find((e) => e.type === "candidate-pair" && e.nominated === true && e.state === "succeeded")
  );
}

export function summarizeStats(report: Iterable<StatsEntry> | Iterable<[string, StatsEntry]> | { forEach: unknown }): StatsSummary {
  const entries = toEntries(report);
  const byId = new Map<string, StatsEntry>();
  for (const e of entries) if (typeof e.id === "string") byId.set(e.id, e);

  const pair = selectedPair(entries, byId);
  const local = pair && typeof pair.localCandidateId === "string" ? byId.get(pair.localCandidateId) : undefined;
  const remote = pair && typeof pair.remoteCandidateId === "string" ? byId.get(pair.remoteCandidateId) : undefined;
  const rttSeconds = num(pair?.currentRoundTripTime);
  const transport: TransportStats | null = pair
    ? {
        rttMs: rttSeconds == null ? null : round(rttSeconds * 1000),
        availableOutgoingBitrate: num(pair.availableOutgoingBitrate),
        availableIncomingBitrate: num(pair.availableIncomingBitrate),
        localCandidateType: str(local?.candidateType),
        remoteCandidateType: str(remote?.candidateType),
        protocol: str(local?.protocol) ?? str(remote?.protocol),
        relayProtocol: str(local?.relayProtocol),
      }
    : null;

  const remoteInboundByLocal = new Map<string, StatsEntry>();
  for (const e of entries) {
    if (e.type === "remote-inbound-rtp" && typeof e.localId === "string") remoteInboundByLocal.set(e.localId, e);
  }

  const inbound: InboundStats[] = [];
  const outbound: OutboundStats[] = [];
  for (const e of entries) {
    const kind = e.kind === "audio" || e.kind === "video" ? e.kind : null;
    if (!kind) continue;
    if (e.type === "inbound-rtp") {
      const jitter = num(e.jitter);
      inbound.push({
        kind,
        codec: codecName(byId, e.codecId),
        packetsReceived: num(e.packetsReceived) ?? 0,
        packetsLost: Math.max(0, num(e.packetsLost) ?? 0),
        jitterMs: jitter == null ? null : round(jitter * 1000),
        framesReceived: num(e.framesReceived),
        framesDropped: num(e.framesDropped),
        framesPerSecond: num(e.framesPerSecond),
        frameWidth: num(e.frameWidth),
        frameHeight: num(e.frameHeight),
      });
    } else if (e.type === "outbound-rtp") {
      const ri = typeof e.id === "string" ? remoteInboundByLocal.get(e.id) : undefined;
      const fraction = num(ri?.fractionLost);
      const rj = num(ri?.jitter);
      const rr = num(ri?.roundTripTime);
      outbound.push({
        kind,
        rid: str(e.rid),
        codec: codecName(byId, e.codecId),
        bytesSent: num(e.bytesSent) ?? 0,
        framesPerSecond: num(e.framesPerSecond),
        frameWidth: num(e.frameWidth),
        frameHeight: num(e.frameHeight),
        qualityLimitationReason: str(e.qualityLimitationReason),
        remoteLossPct: fraction == null ? null : round(fraction * 100, 2),
        remoteJitterMs: rj == null ? null : round(rj * 1000),
        remoteRttMs: rr == null ? null : round(rr * 1000),
      });
    }
  }
  return { transport, inbound, outbound };
}

export type LossCounters = { packetsLost: number; packetsReceived: number };

/** Loss over the last interval when a previous sample exists, else over the whole call; 0–100. */
export function lossPercent(curr: LossCounters, prev?: LossCounters | null): number {
  const lost = prev ? Math.max(0, curr.packetsLost - prev.packetsLost) : Math.max(0, curr.packetsLost);
  const recv = prev ? Math.max(0, curr.packetsReceived - prev.packetsReceived) : Math.max(0, curr.packetsReceived);
  const total = lost + recv;
  return total <= 0 ? 0 : Math.min(100, Math.round((lost / total) * 10_000) / 100);
}

export type HealthInput = {
  /** Room connection state: connecting | connected | reconnecting | disconnected (LiveKit ConnectionState). */
  state: string;
  quality: LiveKitQuality;
  lossPct: number | null;
  rttMs: number | null;
  jitterMs: number | null;
};

/**
 * Five states the classroom can show or log. Network numbers and LiveKit's own quality score are combined;
 * the worse of the two wins, so a server-side "poor" is not hidden by a quiet local sample.
 */
export function classifyHealth(input: HealthInput, t: HealthThresholds): ConnectionHealth {
  if (input.state === "reconnecting" || input.state === "signalReconnecting") return "reconnecting";
  if (input.state !== "connected") return "disconnected";
  const over = (limits: HealthThresholds["poor"]) =>
    (input.lossPct ?? 0) >= limits.lossPct || (input.rttMs ?? 0) >= limits.rttMs || (input.jitterMs ?? 0) >= limits.jitterMs;
  if (input.quality === "lost" || input.quality === "poor" || over(t.poor)) return "poor";
  if (over(t.degraded)) return "degraded";
  return "healthy";
}

/** Merge several transports' numbers: worst RTT/jitter, combined loss. */
export function aggregate(samples: Array<{ lossPct: number | null; rttMs: number | null; jitterMs: number | null }>) {
  const pick = (k: "lossPct" | "rttMs" | "jitterMs") => {
    const vals = samples.map((s) => s[k]).filter((v): v is number => v != null);
    return vals.length ? Math.max(...vals) : null;
  };
  return { lossPct: pick("lossPct"), rttMs: pick("rttMs"), jitterMs: pick("jitterMs") };
}
