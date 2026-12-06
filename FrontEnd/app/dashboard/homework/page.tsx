"use client";

import ResponsiveList from "@components/ui/ResponsiveList";
import { useState } from "react";

import SubmissionDrawer, { type SubmissionTarget } from "@components/learn/SubmissionDrawer";
import DashShell from "@components/shell/DashShell";
import { Empty, ErrorNote, Icon, LoadingCards, PageHead, Pill, Tabs, cx } from "@components/ui/kit";
import { useI18n, type TFunction } from "@lib/i18n/useI18n";
import { useApi } from "@lib/useApi";
import { isDraftStatus, isReturnedStatus, submissionStatusKey, type HomeworkInbox, type HomeworkInboxItem } from "@models/index";
import { useAppSelector } from "@store/index";

type Tab = "open" | "past";
const isLatin = (s: string) => /[A-Za-z]/.test(s) && !/[؀-ۿ]/.test(s);

function statusPill(t: TFunction, h: HomeworkInboxItem, past: boolean) {
  if (h.score != null) return <Pill tone="ok">{t("hw.scoreOf", { score: h.score, max: h.maxScore })}</Pill>;
  if (h.submissionStatus == null) return <Pill tone={past ? "bad" : ""}>{past ? t("hw.missed") : t("hw.notSubmitted")}</Pill>;
  if (isDraftStatus(h.submissionStatus)) return <Pill tone="navy">{t("hw.draft")}</Pill>;
  if (isReturnedStatus(h.submissionStatus)) return <Pill tone="warn">{t("hw.returned")}</Pill>;
  return <Pill tone="teal">{t(submissionStatusKey(h.submissionStatus))}</Pill>;
}

export default function HomeworkInboxPage() {
  const { t, fmtDayDate, timeLeft } = useI18n();
  const role = useAppSelector((s) => s.auth.role);
  const { data, isLoading, error, refetch } = useApi<HomeworkInbox>(role === "Student" ? "Assignments/inbox" : null, { id: "shell-inbox" });
  const [tab, setTab] = useState<Tab>("open");
  const [target, setTarget] = useState<SubmissionTarget | null>(null);
  const open = data?.open ?? [];
  const past = data?.past ?? [];
  const items = tab === "open" ? open : past;

  return (
    <DashShell title={t("hw.inboxShell")}>
      <PageHead title={t("hw.inboxTitle")} sub={t("hw.inboxSub")} />
      {role && role !== "Student" ? (
        <Empty icon="inbox" title={t("hw.studentsOnlyT")} text={t("hw.studentsOnlyS")} />
      ) : isLoading ? (
        <LoadingCards n={3} h={90} />
      ) : error ? (
        <ErrorNote text={error} onRetry={() => void refetch()} />
      ) : (
        <>
          <Tabs<Tab>
            items={[
              { value: "open", label: t("hw.tabOpen"), count: open.length },
              { value: "past", label: t("hw.tabPast"), count: past.length },
            ]}
            value={tab}
            onChange={setTab}
            label={t("hw.inboxShell")}
          />
          {items.length === 0 ? (
            <Empty icon={tab === "open" ? "checkC" : "inbox"} title={tab === "open" ? t("hw.noOpen") : t("hw.noPast")} />
          ) : (
            <div className="flex flex-col gap-2">
              <ResponsiveList>{items.map((h) => {
                const isPast = tab === "past";
                const soon = new Date(h.dueAtUtc).getTime() - Date.now() < 86_400_000;
                return (
                  <div key={h.id} className="card s flex items-center gap-4 flex-wrap">
                    <span className={cx("ico", isPast ? (h.score != null ? "ok" : "navy") : soon && "warn")}>
                      <Icon name={isPast ? "checkC" : "inbox"} />
                    </span>
                    <div className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 2, minWidth: 220 }}>
                      <b className={cx(isLatin(h.title) && "lat ltr")} style={{ textAlign: "start" }}>
                        {h.title}
                      </b>
                      <span className="xs mut">
                        {t("hw.classMeta", { class: h.classTitle ?? "", due: fmtDayDate(h.dueAtUtc), max: h.maxScore })}
                        {h.allowLate ? t("hw.lateOk") : ""}
                      </span>
                    </div>
                    <div className="flex items-center gap-2 flex-wrap">
                      {!isPast ? <Pill tone={soon ? "warn" : "teal"}>{timeLeft(h.dueAtUtc)}</Pill> : null}
                      {statusPill(t, h, isPast)}
                      <button type="button" className={cx("btn sm", isPast ? "sec" : "pri")} onClick={() => setTarget(h)}>
                        {isPast ? (h.score != null ? t("hw.seeFeedback") : t("hw.viewSubmission")) : t("hw.viewSubmit")}
                      </button>
                    </div>
                  </div>
                );
              })}</ResponsiveList>
            </div>
          )}
        </>
      )}
      <SubmissionDrawer target={target} onClose={() => setTarget(null)} onChanged={() => void refetch()} />
    </DashShell>
  );
}
