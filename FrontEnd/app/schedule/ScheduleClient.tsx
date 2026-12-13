"use client";

import Link from "next/link";
import { useMemo, useState } from "react";

import { catalogClassHref } from "@lib/programSeo";
import { classModeKeys } from "@components/site/levels";
import WeekGrid, { addDays, clockHM, levelTone, weekStart, ymd, type WeekEvent } from "@components/ui/WeekGrid";
import { Chips, Empty, Icon, Lvl, Pill } from "@components/ui/kit";
import { satIndex } from "@lib/fa";
import { useI18n } from "@lib/i18n/useI18n";
import { useApi } from "@lib/useApi";
import type { PublicSchedule, PublicScheduleItem } from "@models/redesign";

type Band = "all" | "A" | "B" | "C";
const hours = (iso: string) => {
  const d = new Date(iso);
  return d.getHours() + d.getMinutes() / 60;
};

export default function ScheduleClient({ initial }: { initial: PublicSchedule | null }) {
  const { t, digits, fmtDate, fmtIntl, weekdays } = useI18n();
  const hhmm = (h: number) => digits(clockHM(h));
  const thisWeek = useMemo(() => weekStart(new Date()), []);
  const [offset, setOffset] = useState(0);
  const start = addDays(thisWeek, offset * 7);
  const { currentData, isFetching } = useApi<PublicSchedule>(offset === 0 ? null : `PublicSchedule?from=${ymd(start)}`, { id: `sched-${offset}`, fresh:true });
  const sched = offset === 0 ? initial : currentData;
  const [band, setBand] = useState<Band>("all");
  const [teacher, setTeacher] = useState("all");
  const todayIdx = offset === 0 ? satIndex(new Date().getDay()) : null;
  const [day, setDay] = useState<number>(todayIdx ?? 0);

  const items = (sched?.items ?? []).filter(
    (i) => (band === "all" || (i.level ?? "").startsWith(band)) && (teacher === "all" || i.teacherName === teacher)
  );
  const teachers = [...new Set((sched?.items ?? []).map((i) => i.teacherName).filter(Boolean) as string[])];

  const dayOf = (i: PublicScheduleItem) => satIndex(new Date(i.startsAtUtc).getDay());
  const modes = (i: PublicScheduleItem) => classModeKeys(i).map((k) => t(k));
  const events: WeekEvent[] = items.map((i) => ({
    key: i.occurrenceId,
    day: dayOf(i),
    start: hours(i.startsAtUtc),
    end: hours(i.endsAtUtc),
    title: i.programName ?? i.courseName ?? i.classTitle,
    line: [hhmm(hours(i.startsAtUtc)), i.level, ...modes(i)].join(" · "),
    extra: i.seatsLeft ? t("schedulePage.seatsLeft", { count: i.seatsLeft }) : t("schedulePage.full"),
    tone: i.isLive ? "live" : levelTone(i.level),
    full: i.seatsLeft === 0,
    href: catalogClassHref(i),
    label: [i.programName ?? i.courseName ?? i.classTitle, i.teacherName ?? "", ...modes(i), i.seatsLeft ? t("schedulePage.seatsLeft", { count: i.seatsLeft }) : t("schedulePage.full")].join(t("fmt.listSep")),
  }));
  const dayLabels = Array.from({ length: 7 }, (_, i) => fmtDate(addDays(start, i), false));
  const dayNums = Array.from({ length: 7 }, (_, i) => fmtIntl(addDays(start, i), { day: "numeric" }));
  const dayItems = items.filter((i) => dayOf(i) === day).sort((a, b) => a.startsAtUtc.localeCompare(b.startsAtUtc));

  return (
    <section className="py-8 sm:py-12">
      <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-4">
        <div className="flex items-center justify-between flex-wrap gap-4">
          <div className="flex items-center flex-wrap gap-2">
            <Chips<Band>
              items={[
                { value: "all", label: t("schedulePage.allLevels") },
                { value: "A", label: "A" },
                { value: "B", label: "B" },
                { value: "C", label: "C" },
              ]}
              value={band}
              onChange={setBand}
              label={t("schedulePage.level")}
            />
            {teachers.length > 1 ? (
              <>
                <span className="w-px self-stretch bg-(--line) dt-only" />
                <label className="inpw dt-only">
                  <span className="sr-only">{t("schedulePage.teacher")}</span>
                  <select className="inp" style={{ height: 36, fontSize: 13.5, width: "auto" }} value={teacher} onChange={(e) => setTeacher(e.target.value)}>
                    <option value="all">{t("schedulePage.allTeachers")}</option>
                    {teachers.map((name) => (
                      <option key={name} value={name}>
                        {name}
                      </option>
                    ))}
                  </select>
                </label>
              </>
            ) : null}
          </div>
          <div className="flex items-center gap-2">
            <button type="button" className="btn sec sm ic" aria-label={t("schedulePage.prevWeek")} onClick={() => setOffset(offset - 1)} disabled={offset <= 0}>
              <Icon name="chevR" size="s" />
            </button>
            <b className="sm tabular-nums">
              {t("fmt.range", { from: fmtDate(start, false), to: fmtDate(addDays(start, 6), false) })}
            </b>
            <button type="button" className="btn sec sm ic" aria-label={t("schedulePage.nextWeek")} onClick={() => setOffset(offset + 1)} disabled={offset >= 6}>
              <Icon name="chevL" size="s" />
            </button>
            {offset !== 0 ? (
              <button type="button" className="btn ghost sm" onClick={() => setOffset(0)}>
                {t("schedulePage.thisWeek")}
              </button>
            ) : null}
          </div>
        </div>

        {isFetching && !sched ? <p className="sm mut">{t("common.loading")}</p> : null}
        {items.length === 0 ? (
          <Empty icon="cal" title={t("schedulePage.emptyWeekT")} text={t("schedulePage.emptyWeekS")} action={<Link className="btn pri sm" href="/placement-request">{t("schedulePage.placement")}</Link>} />
        ) : (
          <>
            <div className="dt-only">
              <WeekGrid days={dayLabels} todayIndex={todayIdx} events={events} />
            </div>
            <div className="m-only flex flex-col gap-4">
              <Chips
                scroll
                items={weekdays.map((d, i) => ({ value: String(i), label: `${d} ${dayNums[i]}`, count: items.filter((x) => dayOf(x) === i).length || undefined }))}
                value={String(day)}
                onChange={(v) => setDay(Number(v))}
                label={t("schedulePage.day")}
              />
              <div className="flex flex-col gap-2">
                {dayItems.length === 0 ? (
                  <Empty icon="cal" title={t("schedulePage.emptyDayT")} text={t("schedulePage.emptyDayS")} />
                ) : (
                  dayItems.map((i) => (
                    <Link key={i.occurrenceId} className="card s flex items-center gap-4" href={catalogClassHref(i) ?? "/placement-request"}>
                      <span className="flex flex-col gap-3" style={{ alignItems: "center", minWidth: 52, gap: 0 }}>
                        <b className="tabular-nums">{hhmm(hours(i.startsAtUtc))}</b>
                        <span className="xs mut tabular-nums">{hhmm(hours(i.endsAtUtc))}</span>
                      </span>
                      <span className="w-px self-stretch bg-(--line)" />
                      <span className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 2 }}>
                        <span className="flex items-center gap-2">
                          <Lvl level={i.level} />
                          <b className="sm">{i.programName ?? i.courseName ?? i.classTitle}</b>
                        </span>
                        <span className="xs mut">{[i.teacherName, ...modes(i)].filter(Boolean).join(" · ")}</span>
                      </span>
                      {i.seatsLeft ? <Pill tone={i.seatsLeft < 2 ? "warn" : "teal"}>{t("schedulePage.seats", { count: i.seatsLeft })}</Pill> : <Pill tone="out">{t("schedulePage.full")}</Pill>}
                    </Link>
                  ))
                )}
              </div>
            </div>
            <div className="flex items-center flex-wrap gap-6 xs mut dt-only">
              <span className="flex items-center gap-1">
                <i style={{ width: 12, height: 12, borderRadius: 3, background: "var(--teal-0)", borderInlineStart: "3px solid var(--teal)" }} />
                {t("schedulePage.levelA")}
              </span>
              <span className="flex items-center gap-1">
                <i style={{ width: 12, height: 12, borderRadius: 3, background: "var(--navy-1)", borderInlineStart: "3px solid var(--navy)" }} />
                {t("schedulePage.levelB")}
              </span>
              <span className="flex items-center gap-1">
                <i style={{ width: 12, height: 12, borderRadius: 3, background: "var(--warn-1)", borderInlineStart: "3px solid var(--warn)" }} />
                {t("schedulePage.levelC")}
              </span>
              <span className="flex items-center gap-1">
                <i style={{ width: 12, height: 12, borderRadius: 3, background: "var(--live-1)", borderInlineStart: "3px solid var(--live)" }} />
                {t("schedulePage.live")}
              </span>
              <span>{t("schedulePage.fadedFull")}</span>
            </div>
          </>
        )}
      </div>
    </section>
  );
}
