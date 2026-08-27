import { sameUserId } from "@lib/classroomMediaPermission";

export type RosterPeer = {
  connectionId: string;
  userId: number;
  fullName: string;
};

export type RosterRemote = {
  connectionId: string;
  userId: number;
  userName: string;
};

/**
 * Overlay hub names/ids onto WebRTC tiles. Do not invent extra tiles:
 * synthetic roster cards survive Leave and sit next to the real rejoin tile.
 */
export function patchRemotesFromRoster<T extends RosterRemote>(
  remotes: T[],
  peers: RosterPeer[]
): T[] {
  const byConn = new Map(
    peers
      .filter((peer) => Boolean(peer.connectionId))
      .map((peer) => [peer.connectionId, peer] as const)
  );
  return remotes.map((remote) => {
    const peer =
      (remote.connectionId && byConn.get(remote.connectionId)) ||
      (remote.userId > 0
        ? peers.find((row) => sameUserId(row.userId, remote.userId))
        : undefined);
    if (!peer) return remote;
    return {
      ...remote,
      userId: remote.userId > 0 ? remote.userId : peer.userId,
      userName: remote.userName || peer.fullName,
    };
  });
}

export function readUserLeftPayload(payload: unknown): {
  userId: number;
  connectionId: string;
  kicked: boolean;
} {
  const record =
    payload && typeof payload === "object"
      ? (payload as Record<string, unknown>)
      : {};
  const userId = Number(record.userId ?? record.UserId);
  return {
    userId: Number.isFinite(userId) && userId > 0 ? userId : 0,
    connectionId: String(record.connectionId ?? record.ConnectionId ?? "").trim(),
    kicked: record.kicked === true || record.Kicked === true,
  };
}

export function peerSurvivesLeave(
  peer: RosterPeer,
  leftUserId: number,
  leftConnectionId: string
): boolean {
  if (leftConnectionId) {
    if (peer.connectionId === leftConnectionId) return false;
    if (
      leftUserId > 0 &&
      sameUserId(peer.userId, leftUserId) &&
      !peer.connectionId
    ) {
      return false;
    }
    return true;
  }
  if (leftUserId > 0 && sameUserId(peer.userId, leftUserId)) return false;
  return true;
}
