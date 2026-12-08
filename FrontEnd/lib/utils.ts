export function cn(...parts: Array<string | false | null | undefined>) {
  return parts.filter(Boolean).join(" ");
}

/** Educational Staff UI/API consumers. Developer is ops superuser (full staff access). */
export function hasStaffAccess(role?: string | null) {
  return role === "Director" || role === "Staff" || role === "Developer";
}

/** Educational Director reports + elevated ops. Developer included. */
export function hasDirectorAccess(role?: string | null) {
  return role === "Director" || role === "Developer";
}

/** System tools (flags, session quality samples). Developer only. */
export function hasDeveloperAccess(role?: string | null) {
  return role === "Developer";
}

/** May give `target` to an account, or edit an account holding it. Mirrors RoleNames.CanAssignRole. */
export function canAssignRole(me?: string | null, target?: string | null) {
  if (target === "Staff" || target === "Director") return hasDirectorAccess(me);
  return hasStaffAccess(me) && (target === "Teacher" || target === "Student");
}

/** Open/close live classroom sessions. */
export function canOpenLiveSession(role?: string | null) {
  return (
    role === "Teacher" ||
    role === "Director" ||
    role === "Developer"
  );
}

export function formatDateFa(iso: string) {
  try {
    return new Intl.DateTimeFormat("fa-IR", {
      dateStyle: "medium",
      timeStyle: "short",
    }).format(new Date(iso));
  } catch {
    return iso;
  }
}
