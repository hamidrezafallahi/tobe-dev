export function cn(...parts: Array<string | false | null | undefined>) {
  return parts.filter(Boolean).join(" ");
}

export function hasStaffAccess(role?: string | null) {
  return role === "Director" || role === "Staff" || role === "Developer";
}

export function hasDirectorAccess(role?: string | null) {
  return role === "Director" || role === "Developer";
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
