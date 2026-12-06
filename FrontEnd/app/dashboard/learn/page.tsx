"use client";

import ResponsiveList from "@components/ui/ResponsiveList";
import Link from "next/link";

import type { MyClass } from "@components/dash/common";
import DashShell from "@components/shell/DashShell";
import { Bar, Empty, ErrorNote, Icon, LoadingCards, Lvl, PageHead, Pill } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";
import { useApi } from "@lib/useApi";
import type { StudentProgress } from "@models/index";

/** Student: pick a class to open its learning path. */
export default function LearnIndexPage() {
  const { t, pct } = useI18n();
  const classes = useApi<MyClass[]>("Classes/mine", { id: "mine" });
  const progress = useApi<StudentProgress[]>("Progress/mine", { id: "progress-mine" });
  const rows = classes.data ?? [];

  return (
    <DashShell title={t("classLearn.title")}>
      <PageHead title={t("classLearn.title")} sub={t("learnIndex.sub")} />
      {classes.isLoading ? (
        <LoadingCards n={3} />
      ) : classes.error ? (
        <ErrorNote text={classes.error} onRetry={() => void classes.refetch()} />
      ) : rows.length === 0 ? (
        <Empty icon="route" title={t("learnIndex.emptyT")} action={<Link className="btn pri" href="/courses">{t("learnIndex.courses")}</Link>} />
      ) : (
        <div className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-2 desktop:grid-cols-3">
          <ResponsiveList>{rows.map((c) => {
            const p = (progress.data ?? []).find((x) => x.classId === c.id);
            return (
              <Link key={c.id} href={`/dashboard/classes/${c.id}/learn`} className="card flex flex-col gap-4">
                <div className="flex items-center gap-2">
                  <Lvl level={c.level} />
                  <b className="min-w-0 flex-1">{c.title}</b>
                  {c.isLive ? (
                    <Pill tone="live" dot>
                      {t("learnIndex.live")}
                    </Pill>
                  ) : null}
                </div>
                <span className="xs mut">{[c.teacherName, c.termName].filter(Boolean).join(" · ")}</span>
                {p ? (
                  <div className="flex flex-col gap-1">
                    <div className="flex items-center gap-3 justify-between xs">
                      <span className="mut">{t("learnIndex.current")}</span>
                      <b className="tabular-nums">{pct(Math.round(p.finalPercent))}</b>
                    </div>
                    <Bar value={p.finalPercent} />
                    <span className="xs mut">
                      {t("learnIndex.progress", { a: p.assignmentsCompleted, aTotal: p.assignmentCount, q: p.quizzesCompleted, qTotal: p.quizCount })}
                    </span>
                  </div>
                ) : null}
                <span className="lnk sm flex items-center gap-1">
                  {t("learnIndex.open")}
                  <Icon name="chevL" size="s" />
                </span>
              </Link>
            );
          })}</ResponsiveList>
        </div>
      )}
    </DashShell>
  );
}
