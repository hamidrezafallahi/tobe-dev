"use client";

import Link from "next/link";

import type { MyClass } from "@components/dash/common";
import DashShell from "@components/shell/DashShell";
import { Bar, Empty, ErrorNote, Icon, LoadingCards, Lvl, PageHead, Pill } from "@components/ui/kit";
import { fa, pct } from "@lib/fa";
import { useApi } from "@lib/useApi";
import type { StudentProgress } from "@models/index";

/** Student: pick a class to open its learning path. */
export default function LearnIndexPage() {
  const classes = useApi<MyClass[]>("Classes/mine", { id: "mine" });
  const progress = useApi<StudentProgress[]>("Progress/mine", { id: "progress-mine" });
  const rows = classes.data ?? [];

  return (
    <DashShell title="مسیر یادگیری">
      <PageHead title="مسیر یادگیری" sub="کلاسی را انتخاب کنید تا محتوای منتشرشده، تکالیف و آزمون‌هایش را ببینید." />
      {classes.isLoading ? (
        <LoadingCards n={3} />
      ) : classes.error ? (
        <ErrorNote onRetry={() => void classes.refetch()} />
      ) : rows.length === 0 ? (
        <Empty icon="route" title="هنوز در کلاسی ثبت‌نام نشده‌اید" action={<Link className="btn pri" href="/courses">دیدن دوره‌ها</Link>} />
      ) : (
        <div className="g" style={{ ["--c" as string]: 3, ["--ct" as string]: 2, ["--cm" as string]: 1 }}>
          {rows.map((c) => {
            const p = (progress.data ?? []).find((x) => x.classId === c.id);
            return (
              <Link key={c.id} href={`/dashboard/classes/${c.id}/learn`} className="card col gap-m">
                <div className="row gap-s">
                  <Lvl level={c.level} />
                  <b className="grow">{c.title}</b>
                  {c.isLive ? (
                    <Pill tone="live" dot>
                      زنده
                    </Pill>
                  ) : null}
                </div>
                <span className="xs mut">{[c.teacherName, c.termName].filter(Boolean).join(" · ")}</span>
                {p ? (
                  <div className="col gap-xs">
                    <div className="row between xs">
                      <span className="mut">نمرهٔ فعلی</span>
                      <b className="num">{pct(Math.round(p.finalPercent))}</b>
                    </div>
                    <Bar value={p.finalPercent} />
                    <span className="xs mut">
                      {fa(p.assignmentsCompleted)} از {fa(p.assignmentCount)} تکلیف · {fa(p.quizzesCompleted)} از {fa(p.quizCount)} آزمون
                    </span>
                  </div>
                ) : null}
                <span className="lnk sm row gap-xs">
                  باز کردن مسیر
                  <Icon name="chevL" size="s" />
                </span>
              </Link>
            );
          })}
        </div>
      )}
    </DashShell>
  );
}
