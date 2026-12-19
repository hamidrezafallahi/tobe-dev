/** Class settings are supplied explicitly; an empty syllabus clears it. */
type ClassPlanForm = {
  id?: number;
  courseId: string;
  plannedSessionCount: string;
  sessionDurationMinutes: string;
  syllabusSummary: string;
};
export function requiresClassPlan(form: ClassPlanForm): boolean {
  return true;
}
export function classPlanPayload(form: ClassPlanForm) {
  return {
    ...(form.courseId ? { courseId: Number(form.courseId) } : {}),
    ...(form.plannedSessionCount ? { plannedSessionCount: Number(form.plannedSessionCount) } : {}),
    ...(form.sessionDurationMinutes ? { sessionDurationMinutes: Number(form.sessionDurationMinutes) } : {}),
    syllabusSummary: form.syllabusSummary.trim(),
  };
}
