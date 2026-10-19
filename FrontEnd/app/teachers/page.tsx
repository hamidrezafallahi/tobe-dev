import type { Metadata } from "next";

import PublicShell from "@components/shell/PublicShell";
import { Crumbs } from "@components/ui/kit";
import { serverGet } from "@lib/serverApi";
import type { PublicTeacherCard } from "@models/index";

import TeachersClient from "./TeachersClient";

export const revalidate = 300;

export const metadata: Metadata = {
  title: "اساتید زبان",
  description: "با اساتید مؤسسه، زبان‌ها و سطح‌هایی که تدریس می‌کنند، سابقه و شیوهٔ تدریس آن‌ها آشنا شوید.",
  alternates: { canonical: "/teachers" },
};

export default async function TeachersPage() {
  const teachers = (await serverGet<PublicTeacherCard[]>("Teachers")) ?? [];
  return (
    <PublicShell active="teachers">
      <section className="phead">
        <div className="wrap col gap-m">
          <Crumbs items={[["خانه", "/"], ["اساتید"]]} />
          <div className="col gap-s">
            <h1 className="h1">اساتید</h1>
            <p className="lead">با اساتید مؤسسه، زبان‌ها، سطح‌ها و شیوه‌های تدریس آن‌ها آشنا شوید.</p>
          </div>
        </div>
      </section>
      <TeachersClient teachers={teachers} />
    </PublicShell>
  );
}
