"use client";

import { useEffect, useRef, useState } from "react";
import { usePathname } from "next/navigation";
import { publicPageKind, trackPublicEvent } from "@lib/publicAnalytics";
import { useI18n } from "@lib/i18n/useI18n";

export default function PublicAnalytics({ enabled }: { enabled: boolean }) {
  const path = usePathname();
  const { locale } = useI18n();
  const [consent, setConsent] = useState<string | null>(null);
  const last = useRef<string | null>(null);
  const kind = publicPageKind(path);
  useEffect(() => {
    try { setConsent(localStorage.getItem("tobe_analytics_consent") || "unset"); } catch { setConsent("denied"); }
  }, []);
  useEffect(() => {
    if (!enabled || !kind || consent !== "granted" || last.current === path) return;
    last.current = path; trackPublicEvent(kind, "page_view");
  }, [enabled, kind, consent, path]);
  function choose(value: string) {
    try { localStorage.setItem("tobe_analytics_consent", value); } catch { return; }
    setConsent(value);
  }
  if (!enabled || !kind || consent !== "unset") return null;
  const en = locale === "en";
  return <aside className="fixed bottom-3 inset-x-3 z-50 card flex flex-wrap items-center gap-3" aria-label={en ? "Anonymous statistics" : "آمار ناشناس"}>
    <p>{en ? "Allow anonymous page and enquiry counts? We store daily totals without visitor identifiers." : "با شمارش ناشناس بازدید و درخواست‌ها موافقید؟ فقط مجموع روزانه، بدون شناسهٔ بازدیدکننده ذخیره می‌شود."}</p>
    <button className="btn pri" onClick={() => choose("granted")}>{en ? "Allow" : "موافقم"}</button>
    <button className="btn" onClick={() => choose("denied")}>{en ? "Decline" : "نمی‌خواهم"}</button>
  </aside>;
}
