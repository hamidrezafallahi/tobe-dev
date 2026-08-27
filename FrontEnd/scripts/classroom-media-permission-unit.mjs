/**
 * Keep in sync with FrontEnd/lib/classroomMediaPermission.ts
 * Run: node scripts/classroom-media-permission-unit.mjs
 */
function isGrantedFlag(value) {
  return value === true;
}

function sameUserId(a, b) {
  const left = Number(a);
  const right = Number(b);
  return Number.isFinite(left) && Number.isFinite(right) && left > 0 && left === right;
}

function studentCanPublish(isModerator, granted) {
  return isModerator || isGrantedFlag(granted);
}

function flagForUser(map, userId) {
  if (!map) return false;
  const direct = Number(userId);
  if (Number.isFinite(direct) && map[direct] === true) return true;
  return Object.entries(map).some(
    ([id, value]) => value === true && sameUserId(id, userId)
  );
}

function pick(record, ...keys) {
  for (const key of keys) {
    if (record[key] !== undefined && record[key] !== null) return record[key];
  }
  return undefined;
}

function readMediaPermissionPayload(payload) {
  const record = payload && typeof payload === "object" ? payload : {};
  return {
    userId: Number(pick(record, "userId", "UserId")) || 0,
    hasAudio: isGrantedFlag(pick(record, "hasAudio", "HasAudio")),
    hasVideo: isGrantedFlag(pick(record, "hasVideo", "HasVideo")),
  };
}

function asRecord(payload) {
  let value = payload;
  if (typeof value === "string") {
    try {
      value = JSON.parse(value);
    } catch {
      return {};
    }
  }
  if (!value || typeof value !== "object") return {};
  const record = value;
  const nested = pick(record, "payload", "Payload");
  if (
    nested &&
    typeof nested === "object" &&
    pick(record, "userId", "UserId") == null
  ) {
    return nested;
  }
  return record;
}

function readMediaRequestPayload(payload) {
  const record = asRecord(payload);
  return {
    userId: Number(pick(record, "userId", "UserId")) || 0,
    audio: isGrantedFlag(pick(record, "audio", "Audio")),
    video: isGrantedFlag(pick(record, "video", "Video")),
    fullName: String(pick(record, "fullName", "FullName") ?? "").trim(),
  };
}

function assert(cond, msg) {
  if (!cond) throw new Error(msg);
}

assert(!studentCanPublish(false, undefined), "missing video grant must stay locked");
assert(!studentCanPublish(false, false), "false video grant must stay locked");
assert(!studentCanPublish(false, "true"), "string true must not unlock video");
assert(!studentCanPublish(false, 1), "numeric 1 must not unlock video");
assert(studentCanPublish(false, true), "explicit true must unlock");
assert(studentCanPublish(true, false), "moderator can publish without grant");

const camel = readMediaPermissionPayload({
  userId: 7,
  hasAudio: false,
  hasVideo: true,
});
assert(camel.userId === 7, "camel userId");
assert(camel.hasAudio === false, "camel audio false");
assert(camel.hasVideo === true, "camel video true");

const pascal = readMediaPermissionPayload({
  UserId: 7,
  HasAudio: false,
  HasVideo: true,
});
assert(pascal.hasVideo === true, "PascalCase HasVideo must count as grant");
assert(pascal.hasAudio === false, "PascalCase HasAudio false");

const garbage = readMediaPermissionPayload({
  userId: 7,
  hasAudio: false,
  hasVideo: {},
});
assert(garbage.hasVideo === false, "non-boolean hasVideo must not grant");

assert(sameUserId("7", 7), "string/number user ids match");
assert(!sameUserId(7, undefined), "undefined user id must not match");
assert(!sameUserId(0, 0), "zero ids must not match");

const reqCamel = readMediaRequestPayload({
  userId: "9",
  audio: true,
  video: true,
  fullName: "Ali",
});
assert(reqCamel.userId === 9, "request camel userId");
assert(reqCamel.audio === true, "request camel audio");
assert(reqCamel.fullName === "Ali", "request fullName");

const reqPascal = readMediaRequestPayload({
  UserId: 9,
  Audio: true,
  Video: false,
  FullName: "Sara",
});
assert(reqPascal.audio === true, "request PascalCase Audio");
assert(reqPascal.video === false, "request PascalCase Video");
assert(reqPascal.fullName === "Sara", "request PascalCase FullName");

const reqNested = readMediaRequestPayload({
  payload: { userId: 4, audio: true, video: true, fullName: "Nested" },
});
assert(reqNested.userId === 4, "nested payload userId");
assert(reqNested.audio === true, "nested payload audio");
assert(reqNested.fullName === "Nested", "nested payload fullName");

assert(flagForUser({ 12: true }, "12"), "flagForUser string/number key");
assert(!flagForUser({ 12: true }, 13), "flagForUser misses other id");

console.log("MEDIA_PERMISSION_UNIT_OK");
