/** Join is offered for occurrences on the local calendar day, in progress, or starting within 30 minutes. */
export function isOccurrenceJoinDay(
  startsAtUtc: string,
  endsAtUtc: string,
  now = new Date()
): boolean {
  const start = new Date(startsAtUtc);
  const end = new Date(endsAtUtc);
  if (Number.isNaN(start.getTime()) || Number.isNaN(end.getTime())) return false;

  const inProgress = now >= start && now <= end;
  if (inProgress) return true;

  const startOfToday = new Date(now);
  startOfToday.setHours(0, 0, 0, 0);
  const endOfToday = new Date(now);
  endOfToday.setHours(23, 59, 59, 999);
  const onLocalDay = start >= startOfToday && start <= endOfToday;
  if (onLocalDay) return true;

  const msUntilStart = start.getTime() - now.getTime();
  return msUntilStart > 0 && msUntilStart <= 30 * 60 * 1000;
}

export function formatOccurrenceDayFa(iso: string): string {
  try {
    return new Intl.DateTimeFormat("fa-IR", {
      weekday: "long",
      year: "numeric",
      month: "long",
      day: "numeric",
    }).format(new Date(iso));
  } catch {
    return iso;
  }
}

export function formatOccurrenceTimeFa(iso: string): string {
  try {
    return new Intl.DateTimeFormat("fa-IR", {
      hour: "2-digit",
      minute: "2-digit",
    }).format(new Date(iso));
  } catch {
    return iso;
  }
}

export function dayKeyLocal(iso: string): string {
  const d = new Date(iso);
  const y = d.getFullYear();
  const m = String(d.getMonth() + 1).padStart(2, "0");
  const day = String(d.getDate()).padStart(2, "0");
  return `${y}-${m}-${day}`;
}
