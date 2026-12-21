"use client";

import { useState } from "react";
import IndexNowHistory from "./IndexNowHistory";
import DashShell from "@components/shell/DashShell";
import { useApi, useAction } from "@lib/useApi";
import { useI18n } from "@lib/i18n/useI18n";
import type { SeoSetting } from "@lib/seo";

const inventoryLabels: Record<string, [string, string]> = {
  courses: ["دوره‌های فعال", "Active courses"],
  teachers: ["مدرسان منتشرشده", "Published teachers"],
  articles: ["مقالات منتشرشده", "Published articles"],
  grammar: ["درس‌های گرامر منتشرشده", "Published grammar lessons"],
  vocabulary: ["واژگان منتشرشده", "Published vocabulary"],
  pendingIndexNow: ["درخواست‌های تکمیل‌نشده IndexNow", "Uncompleted IndexNow requests"],
  rejectedIndexNow: ["درخواست‌های رد شده IndexNow", "Rejected IndexNow requests"],
  retryingIndexNow: ["درخواست‌های در حال تلاش مجدد IndexNow", "Retrying IndexNow requests"],
};

const empty: SeoSetting = { id: 0, routePath: "/", matchPrefix: false, robotsIndex: true, robotsFollow: true, isActive: true, priority: 0 };

export default function SeoAdminPage() {
  const { locale } = useI18n();
  const en = locale === "en";
  const list = useApi<SeoSetting[]>("SeoSettings", { fresh: true });
  const inventory = useApi<Record<string, number | string>>("SeoOps/inventory", { fresh: true });
  const [draft, setDraft] = useState<SeoSetting>(empty);
  const [report, setReport] = useState("metadata");
  const [articleId, setArticleId] = useState("");
  const details = useApi<unknown>(`SeoOps/${report}?articleId=${Number(articleId) || 0}`);
  const { run, busy } = useAction();
  async function save() {
    const result = await run("SeoSettings", "PUT", draft);
    if (result.ok) { setDraft(empty); void list.refetch(); }
  }
  return <DashShell title={en ? "SEO administration" : "مدیریت سئو"}>
    <IndexNowHistory en={en} />
    <h1 className="h1">{en ? "Public page metadata" : "فرادادهٔ صفحات عمومی"}</h1>
    {list.error ? <p role="alert">{list.error}</p> : null}
    <div className="grid gap-3 md:grid-cols-3">{Object.entries(inventory.data ?? {}).filter(([, value]) => typeof value === "number").map(([key, value]) =>
      <div className="card" key={key}><b>{inventoryLabels[key]?.[en ? 1 : 0] ?? key}</b><p>{typeof value === "number" ? value.toLocaleString(en ? "en" : "fa-IR") : value}</p></div>)}</div>
    <form className="card grid gap-3 mt-5" onSubmit={e => { e.preventDefault(); void save(); }}>
      {([ ["routePath", "مسیر", "Path"], ["titleFa", "عنوان فارسی", "Persian title"], ["titleEn", "عنوان انگلیسی", "English title"],
        ["descriptionFa", "توضیح فارسی", "Persian description"], ["descriptionEn", "توضیح انگلیسی", "English description"],
        ["canonicalPath", "مسیر کانونیکال", "Canonical path"], ["ogImageUrl", "تصویر اشتراک‌گذاری", "Share image"] ] as const).map(([field, fa, label]) =>
          <label key={field}>{en ? label : fa}<input className="input w-full" value={draft[field] ?? ""} maxLength={field.startsWith("title") ? 200 : 500}
            onChange={e => setDraft({ ...draft, [field]: e.target.value || (field === "routePath" ? "/" : null) })} /></label>)}
      <label>{en ? "Priority" : "اولویت"}<input className="input" type="number" min={-1000} max={1000} value={draft.priority} onChange={e => setDraft({ ...draft, priority: Number(e.target.value) })} /></label>
      {([ ["matchPrefix", "شامل زیـرمسیرها", "Include subpages"], ["robotsIndex", "نمایه‌سازی", "Index"], ["robotsFollow", "دنبال‌کردن پیوندها", "Follow links"], ["isActive", "فعال", "Active"] ] as const).map(([field, fa, label]) =>
        <label key={field}><input type="checkbox" checked={draft[field]} onChange={e => setDraft({ ...draft, [field]: e.target.checked })} /> {en ? label : fa}</label>)}
      <button className="btn pri" disabled={busy}>{en ? "Save" : "ذخیره"}</button>
      <button type="button" className="btn" onClick={() => setDraft(empty)}>{en ? "New rule" : "قاعدهٔ جدید"}</button>
    </form>
    <div className="grid gap-3 mt-5">{(list.data ?? []).map(row => <article className="card flex gap-3 items-center" key={row.id}>
      <b dir="ltr">{row.routePath}{row.matchPrefix ? "/*" : ""}</b><span>{row.titleFa || row.titleEn}</span><span>{row.robotsIndex ? "index" : "noindex"}</span>
      <button className="btn" onClick={() => setDraft(row)}>{en ? "Edit" : "ویرایش"}</button>
      <button className="btn" disabled={busy} onClick={async () => { if ((await run(`SeoSettings/${row.id}`, "DELETE")).ok) void list.refetch(); }}>{en ? "Delete" : "حذف"}</button>
    </article>)}</div>
    <section className="card mt-5"><h2 className="h2">{en ? "SEO reports" : "گزارش‌های سئو"}</h2>
      <select className="input" value={report} onChange={e => setReport(e.target.value)}>
        <option value="education-metadata">{en ? "Course and teacher metadata" : "فرادادهٔ دوره و استاد"}</option><option value="metadata">{en ? "Metadata audit" : "ممیزی فراداده"}</option><option value="refresh">{en ? "Stale articles" : "مقالات نیازمند بازبینی"}</option>
        <option value="links">{en ? "Internal link suggestions" : "پیشنهاد پیوند داخلی"}</option><option value="health">{en ? "Site health" : "سلامت سایت"}</option>
      </select>
      {report === "links" ? <label>{en ? "Article ID" : "شناسهٔ مقاله"}<input className="input" type="number" min="1" value={articleId} onChange={e => setArticleId(e.target.value)} /></label> : null}
      {details.error ? <p role="alert">{details.error}</p> : <pre className="overflow-auto whitespace-pre-wrap" dir="ltr">{JSON.stringify(details.data, null, 2)}</pre>}
    </section>
  </DashShell>;
}
