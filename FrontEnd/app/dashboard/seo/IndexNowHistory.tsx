"use client";

import { useState } from "react";
import { useApi } from "@lib/useApi";

type IndexNowRecord = {
  id: string; paths: string[]; targetUrls: string[]; submittedUrls: string[] | null;
  createdAtUtc: string; availableAtUtc: string; lastAttemptAtUtc: string | null; completedAtUtc: string | null;
  leaseId: string | null; attempts: number; errorCode: string | null; lastHttpStatus: number | null;
  status: "accepted" | "rejected" | "processing" | "pending" | "retrying" | "completion_unknown";
};
type IndexNowPage = { page: number; pageSize: number; total: number; items: IndexNowRecord[] };

export default function IndexNowHistory({ en }: { en: boolean }) {
  const [page, setPage] = useState(1);
  const history = useApi<IndexNowPage>(`SeoOps/indexnow-history?page=${page}&pageSize=20`, { fresh: true });
  const data = history.currentData;
  const totalPages = Math.max(1, Math.ceil((data?.total ?? 0) / 20));
  const date = (value: string | null) => value ? new Date(value.endsWith("Z") || /[+-]\d{2}:\d{2}$/.test(value) ? value : `${value}Z`).toLocaleString(en ? "en" : "fa-IR") : "—";
  const statuses = en ? { accepted: "Accepted", rejected: "Rejected", processing: "Processing", pending: "Pending", retrying: "Retry pending", completion_unknown: "Legacy completion — HTTP result unavailable" }
    : { accepted: "پذیرفته شده", rejected: "رد شده", processing: "در حال ارسال", pending: "در انتظار ارسال", retrying: "در انتظار تلاش مجدد", completion_unknown: "تکمیل قدیمی — نتیجه HTTP در دسترس نیست" };
  return <section className="card mt-5">
    <div className="flex flex-wrap justify-between items-center gap-3">
      <h2 className="h2">{en ? "IndexNow request history" : "سوابق درخواست‌های IndexNow"}</h2>
      <button className="btn" disabled={history.isFetching} onClick={() => void history.refetch()}>{en ? "Refresh" : "به‌روزرسانی"}</button>
    </div>
    <p>{en ? "Acceptance means the endpoint received the URLs. Indexing is decided by the search engine." : "پذیرش درخواست به معنی دریافت آدرس‌ها توسط سرویس است. نمایه‌سازی توسط موتور جستجو انجام می‌شود."}</p>
    {history.error && <p role="alert">{history.error}</p>}
    {history.isFetching && <p role="status">{en ? "Loading…" : "در حال بارگیری…"}</p>}
    {data?.items.length === 0 && <p>{en ? "No records on this page." : "رکوردی در این صفحه وجود ندارد."}</p>}
    <div className="grid gap-3 my-4">
      {data?.items.map(row => <article className="card grid gap-2" key={row.id}>
        <div className="flex flex-wrap items-center justify-between gap-2"><b>{statuses[row.status]}</b><span>{date(row.createdAtUtc)}</span></div>
        <b>{row.submittedUrls ? (en ? "URLs attempted during last dispatch" : "آدرس‌های تلاش اخیر") : (en ? "Target URLs" : "آدرس‌های هدف")}</b>
        <ul className="grid gap-1" dir="ltr">{(row.submittedUrls ?? (row.targetUrls.length ? row.targetUrls : row.paths)).map((url, i) => <li className="break-all" key={`${url}-${i}`}>{url}</li>)}</ul>
        <dl className="grid gap-2 sm:grid-cols-2">
          <div><dt>{en ? "Attempts" : "تعداد تلاش"}</dt><dd>{row.attempts}</dd></div>
          <div><dt>{en ? "Last HTTP status" : "آخرین وضعیت HTTP"}</dt><dd>{row.lastHttpStatus ?? "—"}</dd></div>
          <div><dt>{en ? "Last attempt" : "آخرین تلاش"}</dt><dd>{date(row.lastAttemptAtUtc)}</dd></div>
          <div><dt>{en ? "Available / lease expiry" : "زمان دسترسی / انقضای نوبت"}</dt><dd>{date(row.availableAtUtc)}</dd></div>
          <div><dt>{en ? "Completed" : "زمان تکمیل"}</dt><dd>{date(row.completedAtUtc)}</dd></div>
          <div><dt>{en ? "Error code" : "کد خطا"}</dt><dd dir="ltr">{row.errorCode ?? "—"}</dd></div>
        </dl>
        <details><summary>{en ? "Record details" : "جزئیات رکورد"}</summary>
          <dl className="grid gap-1 mt-2">
            <dt>{en ? "Record ID" : "شناسهٔ رکورد"}</dt><dd dir="ltr" className="break-all">{row.id}</dd>
            <dt>{en ? "Lease ID" : "شناسهٔ نوبت"}</dt><dd dir="ltr" className="break-all">{row.leaseId ?? "—"}</dd>
            <dt>{en ? "Original paths" : "مسیرهای اولیه"}</dt><dd><ul dir="ltr">{row.paths.map((path, i) => <li className="break-all" key={`${path}-${i}`}>{path}</li>)}</ul></dd>
          </dl>
        </details>
      </article>)}
    </div>
    <nav className="flex flex-wrap justify-between items-center gap-2" aria-label={en ? "IndexNow pagination" : "صفحه‌بندی IndexNow"}>
      <button className="btn" disabled={page === 1 || history.isFetching} onClick={() => setPage(p => p - 1)}>{en ? "Previous" : "قبلی"}</button>
      <span>{page} / {totalPages} {data ? `(${data.total})` : ""}</span>
      <button className="btn" disabled={page >= totalPages || history.isFetching} onClick={() => setPage(p => p + 1)}>{en ? "Next" : "بعدی"}</button>
    </nav>
  </section>;
}
