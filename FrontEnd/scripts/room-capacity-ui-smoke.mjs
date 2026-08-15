/**
 * Smoke for P082 room occupancy labels (no browser needed).
 * Run: node scripts/room-capacity-ui-smoke.mjs
 */
import assert from "node:assert/strict";

function toFaDigits(n) {
  return new Intl.NumberFormat("fa-IR", { useGrouping: false }).format(
    Number.isFinite(n) ? Math.trunc(n) : 0
  );
}

function isRoomFull(participantCount, maxParticipants) {
  const max = Math.max(1, Math.floor(maxParticipants || 10));
  const count = Math.max(0, Math.floor(participantCount || 0));
  return count >= max;
}

function formatRoomOccupancyFa(participantCount, maxParticipants = 10) {
  const max = Math.max(1, Math.floor(maxParticipants || 10));
  const count = Math.max(0, Math.floor(participantCount || 0));
  const label = `${toFaDigits(count)}/${toFaDigits(max)}`;
  return count >= max ? `${label} پر` : label;
}

function mapClassroomJoinError(message) {
  if (/room is full|max\s*10|ظرفیت.*(پر|کامل)/i.test(message)) {
    return "اتاق پر است (۱۰/۱۰ پر). فعلاً نمی‌توانید وارد شوید.";
  }
  return message;
}

assert.equal(formatRoomOccupancyFa(3, 10), "۳/۱۰");
assert.equal(formatRoomOccupancyFa(10, 10), "۱۰/۱۰ پر");
assert.equal(formatRoomOccupancyFa(11, 10), "۱۱/۱۰ پر");
assert.equal(isRoomFull(10, 10), true);
assert.equal(isRoomFull(9, 10), false);
assert.match(
  mapClassroomJoinError("Room is full (max 10 participants)."),
  /۱۰\/۱۰ پر/
);

console.log("P082_ROOM_CAPACITY_UI_OK");
