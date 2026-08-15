/**
 * P082 — clear live-room occupancy labels (mesh max typically 10).
 */

export function toFaDigits(n: number): string {
  return new Intl.NumberFormat("fa-IR", { useGrouping: false }).format(
    Number.isFinite(n) ? Math.trunc(n) : 0
  );
}

export function isRoomFull(participantCount: number, maxParticipants: number): boolean {
  const max = Math.max(1, Math.floor(maxParticipants || 10));
  const count = Math.max(0, Math.floor(participantCount || 0));
  return count >= max;
}

/** DoD: when full show «۱۰/۱۰ پر»; otherwise «۳/۱۰». */
export function formatRoomOccupancyFa(
  participantCount: number,
  maxParticipants = 10
): string {
  const max = Math.max(1, Math.floor(maxParticipants || 10));
  const count = Math.max(0, Math.floor(participantCount || 0));
  const label = `${toFaDigits(count)}/${toFaDigits(max)}`;
  return count >= max ? `${label} پر` : label;
}

/** Map hub/API full-room errors to a clear Persian message. */
export function mapClassroomJoinError(message: string): string {
  if (/room is full|max\s*10|ظرفیت.*(پر|کامل)/i.test(message)) {
    return "اتاق پر است (۱۰/۱۰ پر). فعلاً نمی‌توانید وارد شوید.";
  }
  return message;
}
