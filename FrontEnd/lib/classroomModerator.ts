type RoomModeratorState = {
  teacherUserId?: number | null;
  selfUserId?: number | null;
  selfIsTeacher?: boolean;
  awaitingAdmission?: boolean;
} | null;

function sameId(a: unknown, b: unknown): boolean {
  const left = Number(a);
  const right = Number(b);
  return Number.isFinite(left) && Number.isFinite(right) && left > 0 && left === right;
}

/**
 * Teacher AV grant UI + whiteboard clear. Prefer hub `selfIsTeacher`, then
 * matching teacher/self ids, then the signed-in Teacher/Director/Developer role
 * so a stale Redux id cannot hide the panel.
 */
export function isClassroomModerator(opts: {
  role?: string | null;
  userId?: string | number | null;
  roomState?: RoomModeratorState;
}): boolean {
  if (opts.roomState?.awaitingAdmission) return false;
  if (opts.roomState?.selfIsTeacher) return true;
  if (sameId(opts.roomState?.selfUserId, opts.roomState?.teacherUserId)) return true;
  if (sameId(opts.userId, opts.roomState?.teacherUserId)) return true;
  return (
    opts.role === "Teacher" ||
    opts.role === "Director" ||
    opts.role === "Developer"
  );
}
