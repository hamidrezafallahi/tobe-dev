"use client";
import { useState } from "react";
import { useI18n } from "@lib/i18n/useI18n";

export default function Copy({ value }: { value: string }) {
  const { locale } = useI18n();
  const [status, setStatus] = useState("");
  return <div className="card"><pre dir="ltr" className="overflow-x-auto whitespace-pre-wrap"><code>{value}</code></pre><button type="button" className="btn sec" onClick={async () => { try { await navigator.clipboard.writeText(value); setStatus(locale === "fa" ? "کپی شد" : "Copied"); } catch { setStatus(locale === "fa" ? "متن را انتخاب و کپی کنید" : "Select and copy the text"); } }}>{locale === "fa" ? "کپی" : "Copy"}</button><span role="status">{status}</span></div>;
}
