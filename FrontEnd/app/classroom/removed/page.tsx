"use client";

import Link from "next/link";
import { useEffect } from "react";

import { contactPhone } from "@components/site/contact";
import { Icon } from "@components/ui/kit";
import { clearAllClassroomKickedFlags } from "@lib/classroomKick";

export default function ClassroomRemovedPage() {
  useEffect(() => {
    clearAllClassroomKickedFlags();
  }, []);

  return (
    <main style={{ minHeight: "100dvh", display: "grid", placeItems: "center", background: "var(--paper)", padding: 20 }}>
      <div className="card col gap-m" style={{ maxWidth: 480, width: "100%", alignItems: "center", textAlign: "center", padding: "36px 28px" }}>
        <span className="ico l bad" style={{ width: 64, height: 64, borderRadius: "50%" }}>
          <Icon name="door" size="l" />
        </span>
        <h1 className="h2">از کلاس خارج شدید</h1>
        <p className="mut">استاد شما را از جلسه حذف کرد. دیگر به صدا، تصویر و محتوای در حال پخش دسترسی ندارید.</p>
        <Link className="btn pri block" href="/dashboard/classes">
          بازگشت به کلاس‌ها
        </Link>
        <p className="xs mut">
          اگر فکر می‌کنید اشتباهی رخ داده، با پذیرش تماس بگیرید: <b className="num">{contactPhone}</b>
        </p>
      </div>
    </main>
  );
}
