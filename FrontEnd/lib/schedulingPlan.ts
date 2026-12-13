export type PlanningSummary = {
  classId: number;
  isActive: boolean;
  termStatus?: string | null;
  termStartDate?: string | null;
  termEndDate?: string | null;
  plannedSessionCount?: number | null;
  sessionDurationMinutes?: number | null;
  nonCancelledSessionCount: number;
  cancelledSessionCount: number;
  remainingSessionCount?: number | null;
};
export type GenerationResult = {
  classId: number;
  createdCount: number;
  existingSkippedCount: number;
  fromDateUtc: string;
  toDateExclusiveUtc: string;
  nonCancelledSessionCount: number;
  remainingSessionCount?: number | null;
};
export const utcToday = () => new Date().toISOString().slice(0, 10);
export const boundedDuration = (plan?: PlanningSummary) =>
  plan?.plannedSessionCount != null ? plan.sessionDurationMinutes ?? null : null;
const minuteOf = (s: string) => {
  if (!/^\d{2}:\d{2}$/.test(s)) return NaN;
  const [h,m] = s.split(":").map(Number);
  return h < 24 && m < 60 ? h * 60 + m : NaN;
};
export function endForDuration(start: string, duration: number) {
  const end = minuteOf(start) + duration;
  return Number.isInteger(end) && end >= 0 && end < 1440
    ? String(Math.floor(end / 60)).padStart(2, "0") + ":" + String(end % 60).padStart(2, "0") : "";
}
export function validSlot(start: string, end: string, duration: number | null) {
  const delta = minuteOf(end) - minuteOf(start);
  return delta > 0 && (duration == null || delta === duration);
}
const dayMs = 86400000;
function dateMs(value: string) {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(value)) return NaN;
  const ms = Date.parse(value + "T00:00:00Z");
  return Number.isFinite(ms) && new Date(ms).toISOString().slice(0,10) === value ? ms : NaN;
}
/** Upper bound only: the server rechecks reserved timestamps, clashes and concurrent writes. */
export function generationPreview(plan: PlanningSummary, start: string, weeks: number, days: number[], today = utcToday()) {
  const from = dateMs(start);
  if (!Number.isFinite(from) || from < dateMs(today) || !Number.isInteger(weeks) || weeks < 1 || weeks > 12)
    return { valid: false, upperBound: 0 };
  const bounded = plan.plannedSessionCount != null;
  if (bounded && (!plan.isActive || plan.termStatus !== "Open" || !plan.termStartDate || !plan.termEndDate))
    return { valid: false, upperBound: 0 };
  const effective = bounded ? Math.max(from, dateMs(plan.termStartDate!)) : from;
  const stop = bounded ? Math.min(effective + weeks * 7 * dayMs, dateMs(plan.termEndDate!) + dayMs) : effective + weeks * 7 * dayMs;
  if (!Number.isFinite(effective) || !Number.isFinite(stop) || stop <= effective)
    return { valid: false, upperBound: 0 };
  let candidates = 0;
  for (let d = effective; d < stop; d += dayMs) candidates += days.filter(day => day === new Date(d).getUTCDay()).length;
  return { valid: true, upperBound: Math.min(candidates, plan.remainingSessionCount ?? candidates),
    from: new Date(effective).toISOString().slice(0,10), toExclusive: new Date(stop).toISOString().slice(0,10) };
}
export function validMakeup(plan: PlanningSummary, start: string, minutes: number) {
  const time = new Date(start).getTime();
  if (!Number.isFinite(time) || !Number.isInteger(minutes) || minutes < 15 || minutes > 240) return false;
  if (plan.plannedSessionCount == null) return true;
  if (!plan.isActive || plan.termStatus !== "Open" || (plan.remainingSessionCount ?? 0) <= 0 ||
      !plan.termStartDate || !plan.termEndDate || (boundedDuration(plan) != null && minutes !== boundedDuration(plan))) return false;
  return time >= dateMs(plan.termStartDate) && time + minutes * 60000 <= dateMs(plan.termEndDate) + dayMs;
}
