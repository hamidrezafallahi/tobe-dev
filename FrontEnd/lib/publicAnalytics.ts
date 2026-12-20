"use client";

export function publicPageKind(path: string): string | null {
  if (path === "/") return "home";
  if (/^\/courses\/[1-9]\d*$/.test(path)) return "course";
  if (/^\/teachers\/[1-9]\d*$/.test(path)) return "teacher";
  if (/^\/articles\/[^/]+$/.test(path)) return "article";
  if (/^\/grammar\/[^/]+$/.test(path)) return "lesson";
  const kind = path.slice(1);
  return ["courses", "teachers", "articles", "grammar", "vocabulary", "schedule", "placement-request", "about", "faq", "contact", "library"].includes(kind) ? kind : null;
}

export function trackPublicEvent(pageKind: string, event: "page_view" | "placement_request_completed" | "contact_request_completed" | "course_enquiry") {
  try {
    if (localStorage.getItem("tobe_analytics_consent") !== "granted" || navigator.doNotTrack === "1") return;
    void fetch("/auth/analytics", { method: "POST", headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ pageKind, event }), keepalive: true }).catch(() => undefined);
  } catch { /* Storage restrictions must not affect education flows. */ }
}
