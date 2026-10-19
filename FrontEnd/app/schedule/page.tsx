import type { Metadata } from "next";

import PublicShell from "@components/shell/PublicShell";
import { Crumbs } from "@components/ui/kit";
import { serverGet } from "@lib/serverApi";
import type { PublicSchedule } from "@models/redesign";

import ScheduleClient from "./ScheduleClient";

export const revalidate = 120;

export const metadata: Metadata = {
  title: "برنامهٔ کلاس‌های آنلاین",
  description: "برنامهٔ هفتگی کلاس‌های زبان آنلاین با سطح، استاد، ساعت و تعداد جای خالی هر کلاس.",
  alternates: { canonical: "/schedule" },
};

export default async function SchedulePage() {
  const initial = await serverGet<PublicSchedule>("PublicSchedule");
  return (
    <PublicShell active="schedule">
      <section className="phead">
        <div className="wrap col gap-s">
          <Crumbs items={[["خانه", "/"], ["برنامهٔ کلاس‌ها"]]} />
          <h1 className="h1">برنامهٔ کلاس‌ها</h1>
          <p className="lead">{initial?.termName ? `ترم ${initial.termName} · ` : ""}زمان‌ها به وقت دستگاه شما نمایش داده می‌شوند.</p>
        </div>
      </section>
      <ScheduleClient initial={initial} />
    </PublicShell>
  );
}
