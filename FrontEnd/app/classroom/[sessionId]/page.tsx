import type { Metadata } from "next";
import Link from "next/link";

import ClassroomRoom from "@components/classroom/ClassroomRoom";
import { Icon } from "@components/ui/kit";

export const metadata: Metadata = {
  title: "کلاس زنده",
  robots: { index: false, follow: false },
};

export default async function ClassroomPage({ params }: { params: Promise<{ sessionId: string }> }) {
  const sessionId = String((await params).sessionId ?? "").trim();

  if (!/^\d+$/.test(sessionId)) {
    return (
      <main className="room" style={{ display: "grid", placeItems: "center", padding: 20, gridTemplateRows: "1fr" }}>
        <div className="card col gap-m" style={{ maxWidth: 440, width: "100%", alignItems: "center", textAlign: "center", color: "var(--text)" }}>
          <span className="ico l warn" style={{ width: 56, height: 56, borderRadius: "50%" }}>
            <Icon name="alert" size="l" />
          </span>
          <h1 className="h2">شناسهٔ جلسه نامعتبر است</h1>
          <p className="sm mut">
            از داشبورد، روی «ورود به کلاس» یا «شروع کلاس آنلاین» بزنید. نشانی باید شبیه <code className="lat ltr">/classroom/1</code> باشد.
          </p>
          <Link className="btn pri block" href="/dashboard">
            بازگشت به داشبورد
          </Link>
        </div>
      </main>
    );
  }

  return <ClassroomRoom sessionId={sessionId} />;
}
