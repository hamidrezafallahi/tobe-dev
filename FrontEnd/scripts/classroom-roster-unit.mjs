/**
 * Keep in sync with FrontEnd/lib/classroomRoster.ts
 * Run: node scripts/classroom-roster-unit.mjs
 */
function sameUserId(a, b) {
  const left = Number(a);
  const right = Number(b);
  return Number.isFinite(left) && Number.isFinite(right) && left > 0 && left === right;
}

function patchRemotesFromRoster(remotes, peers) {
  const byConn = new Map(
    peers.filter((peer) => Boolean(peer.connectionId)).map((peer) => [peer.connectionId, peer])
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

function readUserLeftPayload(payload) {
  const record = payload && typeof payload === "object" ? payload : {};
  const userId = Number(record.userId ?? record.UserId);
  return {
    userId: Number.isFinite(userId) && userId > 0 ? userId : 0,
    connectionId: String(record.connectionId ?? record.ConnectionId ?? "").trim(),
    kicked: record.kicked === true || record.Kicked === true,
  };
}

function peerSurvivesLeave(peer, leftUserId, leftConnectionId) {
  if (leftConnectionId) {
    if (peer.connectionId === leftConnectionId) return false;
    if (leftUserId > 0 && sameUserId(peer.userId, leftUserId) && !peer.connectionId) {
      return false;
    }
    return true;
  }
  if (leftUserId > 0 && sameUserId(peer.userId, leftUserId)) return false;
  return true;
}

function assert(cond, msg) {
  if (!cond) throw new Error(msg);
}

const leftover = { connectionId: "old", userId: 0, userName: "??" };
const live = { connectionId: "new", userId: 9, userName: "Ali" };
const peersAfterLeave = [];
assert(
  patchRemotesFromRoster([leftover], peersAfterLeave).length === 1,
  "merge must not invent tiles; leftover remote is WebRTC's job to drop"
);
assert(
  patchRemotesFromRoster([live], [{ connectionId: "", userId: 9, fullName: "Ali" }]).length === 1,
  "empty connectionId roster must not add a second card"
);

const patched = patchRemotesFromRoster(
  [{ connectionId: "abc", userId: 0, userName: "" }],
  [{ connectionId: "abc", userId: 9, fullName: "Sara" }]
);
assert(patched[0].userId === 9, "same connectionId may copy userId");
assert(patched.length === 1, "patch must not duplicate");

const left = readUserLeftPayload({ UserId: "9", ConnectionId: "abc" });
assert(left.userId === 9, "UserLeft PascalCase userId");
assert(left.connectionId === "abc", "UserLeft PascalCase connectionId");
assert(left.kicked === false, "UserLeft without kicked stays false");
assert(
  readUserLeftPayload({ userId: 9, kicked: true }).kicked === true,
  "kick UserLeft must set kicked"
);
assert(
  !peerSurvivesLeave({ connectionId: "", userId: 9, fullName: "Ali" }, 9, "abc"),
  "empty-connectionId stub must drop on UserLeft by userId"
);
assert(
  peerSurvivesLeave({ connectionId: "new", userId: 9, fullName: "Ali" }, 9, "old"),
  "refresh: new connection of same user must survive old UserLeft"
);
assert(
  !peerSurvivesLeave({ connectionId: "old", userId: 9, fullName: "Ali" }, 9, "old"),
  "old connection drops"
);
assert(
  peerSurvivesLeave({ connectionId: "other", userId: 8, fullName: "B" }, 9, "abc"),
  "other students stay"
);

console.log("CLASSROOM_ROSTER_UNIT_OK");
