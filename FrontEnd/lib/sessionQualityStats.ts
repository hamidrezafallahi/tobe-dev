/**
 * P078 — packet-loss proxy helpers from WebRTC getStats counters.
 * Prefer delta between polls for a current-quality signal.
 */

export type RtpCounters = {
  packetsLost: number;
  packetsReceived: number;
  rttMs: number | null;
};

export type SessionQualityPeerSample = {
  peerConnectionId: string;
  peerUserId: number;
  packetLossPercent: number;
  packetsLost: number;
  packetsReceived: number;
  rttMs: number | null;
};

/** Cumulative loss fraction as percent (0–100). */
export function packetLossPercent(lost: number, received: number): number {
  const total = Math.max(0, lost) + Math.max(0, received);
  if (total <= 0) return 0;
  return Math.min(100, (Math.max(0, lost) / total) * 100);
}

/** Instantaneous proxy from counter deltas between two polls. */
export function packetLossProxyFromDelta(
  prev: RtpCounters,
  curr: RtpCounters
): number {
  const dLost = Math.max(0, curr.packetsLost - prev.packetsLost);
  const dRecv = Math.max(0, curr.packetsReceived - prev.packetsReceived);
  return packetLossPercent(dLost, dRecv);
}

type StatsLike = {
  type?: string;
  packetsLost?: number;
  packetsReceived?: number;
  currentRoundTripTime?: number;
};

/** Extract inbound-rtp (+ candidate-pair RTT) counters from a getStats map/iterable. */
export function extractInboundCounters(
  stats: Iterable<[string, StatsLike]> | Map<string, StatsLike>
): RtpCounters {
  let packetsLost = 0;
  let packetsReceived = 0;
  let rttMs: number | null = null;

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

export function buildPeerQualitySample(
  peerConnectionId: string,
  peerUserId: number,
  prev: RtpCounters | undefined,
  curr: RtpCounters
): SessionQualityPeerSample {
  const packetLossPercentValue = prev
    ? packetLossProxyFromDelta(prev, curr)
    : packetLossPercent(curr.packetsLost, curr.packetsReceived);

  return {
    peerConnectionId,
    peerUserId,
    packetLossPercent: Math.round(packetLossPercentValue * 100) / 100,
    packetsLost: curr.packetsLost,
    packetsReceived: curr.packetsReceived,
    rttMs: curr.rttMs == null ? null : Math.round(curr.rttMs * 10) / 10,
  };
}
