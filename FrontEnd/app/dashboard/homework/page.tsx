"use client";

import { useState } from "react";

import SubmissionDrawer, { type SubmissionTarget } from "@components/learn/SubmissionDrawer";
import DashShell from "@components/shell/DashShell";
import { Empty, ErrorNote, Icon, LoadingCards, PageHead, Pill, Tabs, cx } from "@components/ui/kit";
import { dayDateFa, fa, leftFa } from "@lib/fa";
import { useApi } from "@lib/useApi";
import { isDraftStatus, isReturnedStatus, submissionStatusLabel, type HomeworkInbox, type HomeworkInboxItem } from "@models/index";
import { useAppSelector } from "@store/index";

type Tab = "open" | "past";
const isLatin = (s: string) => /[A-Za-z]/.test(s) && !/[؀-ۿ]/.test(s);

function statusPill(h: HomeworkInboxItem, past: boolean) {
  if (h.score != null) return <Pill tone="ok">نمره: {fa(h.score)} از {fa(h.maxScore)}</Pill>;
  if (h.submissionStatus == null) return <Pill tone={past ? "bad" : ""}>{past ? "تحویل نشد" : "تحویل نشده"}</Pill>;
  if (isDraftStatus(h.submissionStatus)) return <Pill tone="navy">پیش‌نویس</Pill>;
  if (isReturnedStatus(h.submissionStatus)) return <Pill tone="warn">برگشت برای اصلاح</Pill>;
  return <Pill tone="teal">{submissionStatusLabel(h.submissionStatus)}</Pill>;
}

export default function HomeworkInboxPage() {
  const role = useAppSelector((s) => s.auth.role);
  const { data, isLoading, error, refetch } = useApi<HomeworkInbox>(role === "Student" ? "Assignments/inbox" : null, { id: "shell-inbox" });
  const [tab, setTab] = useState<Tab>("open");
  const [target, setTarget] = useState<SubmissionTarget | null>(null);
  const open = data?.open ?? [];
  const past = data?.past ?? [];
  const items = tab === "open" ? open : past;

  return (
    <DashShell title="تکالیف">
      <PageHead title="صندوق تکالیف" sub="تکالیف همهٔ کلاس‌های شما" />
      {role && role !== "Student" ? (
        <Empty icon="inbox" title="این صفحه برای زبان‌آموزان است" text="برای دیدن تکالیف یک کلاس، از صفحهٔ همان کلاس وارد شوید." />
      ) : isLoading ? (
        <LoadingCards n={3} h={90} />
      ) : error ? (
        <ErrorNote onRetry={() => void refetch()} />
      ) : (
        <>
          <Tabs<Tab>
            items={[
              { value: "open", label: "باز", count: open.length },
              { value: "past", label: "گذشته", count: past.length },
            ]}
            value={tab}
            onChange={setTab}
            label="تکالیف"
          />
          {items.length === 0 ? (
            <Empty icon={tab === "open" ? "checkC" : "inbox"} title={tab === "open" ? "تکلیف بازی ندارید" : "تکلیف گذشته‌ای نیست"} />
          ) : (
            <div className="col gap-s">
              {items.map((h) => {
                const isPast = tab === "past";
                const soon = new Date(h.dueAtUtc).getTime() - Date.now() < 86_400_000;
                return (
                  <div key={h.id} className="card s row gap-m wrap-r">
                    <span className={cx("ico", isPast ? (h.score != null ? "ok" : "navy") : soon && "warn")}>
                      <Icon name={isPast ? "checkC" : "inbox"} />
                    </span>
                    <div className="col grow" style={{ gap: 2, minWidth: 220 }}>
                      <b className={cx(isLatin(h.title) && "lat ltr")} style={{ textAlign: "start" }}>
                        {h.title}
                      </b>
                      <span className="xs mut">
                        {h.classTitle} · مهلت {dayDateFa(h.dueAtUtc)} · نمرهٔ کل {fa(h.maxScore)}
                        {h.allowLate ? " · تأخیر مجاز" : ""}
                      </span>
                    </div>
                    <div className="row gap-s wrap-r">
                      {!isPast ? <Pill tone={soon ? "warn" : "teal"}>{leftFa(h.dueAtUtc)}</Pill> : null}
                      {statusPill(h, isPast)}
                      <button type="button" className={cx("btn sm", isPast ? "sec" : "pri")} onClick={() => setTarget(h)}>
                        {isPast ? (h.score != null ? "دیدن بازخورد" : "دیدن تحویل") : "مشاهده و تحویل"}
                      </button>
                    </div>
                  </div>
                );
              })}
            </div>
          )}
        </>
      )}
      <SubmissionDrawer target={target} onClose={() => setTarget(null)} onChanged={() => void refetch()} />
    </DashShell>
  );
}
