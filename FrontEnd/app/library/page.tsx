import type { Metadata } from "next";

import PublicShell from "@components/shell/PublicShell";
import { Crumbs } from "@components/ui/kit";

import LibraryClient from "./LibraryClient";

export const metadata: Metadata = {
  title: "کتابخانهٔ منابع زبان",
  description: "فایل‌های صوتی، PDF، ویدیو و کاربرگ برای تمرین داخل و بیرون از کلاس؛ منابع کلاس‌ها با ورود باز می‌شوند.",
  alternates: { canonical: "/library" },
};

export default function LibraryPage() {
  return (
    <PublicShell active="library">
      <section className="phead">
        <div className="wrap col gap-m">
          <Crumbs items={[["خانه", "/"], ["کتابخانه"]]} />
          <div className="col gap-s">
            <h1 className="h1">کتابخانه</h1>
            <p className="lead">منابع چندرسانه‌ای برای تمرین داخل و بیرون از کلاس.</p>
          </div>
        </div>
      </section>
      <LibraryClient />
    </PublicShell>
  );
}
