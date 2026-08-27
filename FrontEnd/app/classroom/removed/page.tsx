"use client";

import Link from "next/link";
import { useEffect } from "react";

import { clearAllClassroomKickedFlags } from "@lib/classroomKick";

export default function ClassroomRemovedPage() {
  useEffect(() => {
    clearAllClassroomKickedFlags();
  }, []);

  return (
    <div className="flex min-h-screen items-center justify-center bg-[#0b0f14] px-4 text-center text-slate-100">
      <div className="max-w-md space-y-4">
        <h1 className="text-xl font-semibold">از کلاس خارج شدید</h1>
        <p className="text-sm text-slate-400">
          استاد شما را از جلسه حذف کرد. دیگر به صدا، تصویر و محتوای در حال پخش
          دسترسی ندارید.
        </p>
        <Link
          href="/dashboard/classes"
          className="inline-block rounded-lg bg-teal-600 px-4 py-2 text-sm hover:bg-teal-500"
        >
          بازگشت به کلاس‌ها
        </Link>
      </div>
    </div>
  );
}
