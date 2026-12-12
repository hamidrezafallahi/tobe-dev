/** Blank numeric fields are omitted for legacy classes; an empty syllabus explicitly clears it. */
type ClassPlanForm = {
  id?: number;
  programId: string;
  plannedSessionCount: string;
  sessionDurationMinutes: string;
  syllabusSummary: string;
};
export function requiresClassPlan(form: ClassPlanForm, legacyCourseId?: number | null): boolean {
  return !form.id || Boolean(form.programId && !legacyCourseId);
}
export function classPlanPayload(form: ClassPlanForm) {
  return {
    ...(form.programId ? { programId: Number(form.programId) } : {}),
    ...(form.plannedSessionCount ? { plannedSessionCount: Number(form.plannedSessionCount) } : {}),
    ...(form.sessionDurationMinutes ? { sessionDurationMinutes: Number(form.sessionDurationMinutes) } : {}),
    syllabusSummary: form.syllabusSummary.trim(),
  };
}
