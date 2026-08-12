"use client";

import { useParams } from "next/navigation";

import ClassroomShell from "@components/organisms/ClassroomShell";

export default function ClassroomPage() {
  const params = useParams<{ sessionId: string }>();
  const sessionId = String(params?.sessionId ?? "").trim();

  if (!/^\d+$/.test(sessionId)) {
    return (
      <div className="flex min-h-screen items-center justify-center bg-[#0b0f14] px-4 text-center text-slate-100">
        <div className="max-w-md space-y-3">
          <h1 className="text-xl font-semibold">شناسه جلسه نامعتبر است</h1>
          <p className="text-sm text-slate-400">
            از داشبورد → کلاس‌ها، روی «ورود به کلاس» یا «شروع کلاس آنلاین» بزنید.
            آدرس باید شبیه{" "}
            <code className="rounded bg-white/10 px-1">/classroom/1</code> باشد.
          </p>
          <a
            href="/dashboard/classes"
            className="inline-block rounded-lg bg-teal-600 px-4 py-2 text-sm hover:bg-teal-500"
          >
            بازگشت به کلاس‌ها
          </a>
        </div>
      </div>
    );
  }

  return <ClassroomShell sessionId={sessionId} />;
}
