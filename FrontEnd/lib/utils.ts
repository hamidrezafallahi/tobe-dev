export function cn(...parts: Array<string | false | null | undefined>) {
  return parts.filter(Boolean).join(" ");
}

/** Educational Staff UI/API consumers. P097: Developer is not Staff. */
export function hasStaffAccess(role?: string | null) {
  return role === "Director" || role === "Staff";
}

/** Educational Director reports. P097: Developer is not a shadow Director. */
export function hasDirectorAccess(role?: string | null) {
  return role === "Director";
}

/** System tools only (flags, session quality, seed notes). */
export function hasDeveloperAccess(role?: string | null) {
  return role === "Developer";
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
