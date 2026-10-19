"use client";

import Link from "next/link";
import { useMemo, useState } from "react";

import WeekGrid, { addDays, hhmm, levelTone, weekStart, ymd, type WeekEvent } from "@components/ui/WeekGrid";
import { Chips, Empty, Icon, Lvl, Pill } from "@components/ui/kit";
import { dateFa, fa, satIndex, WEEKDAYS_FA } from "@lib/fa";
import { useApi } from "@lib/useApi";
import type { PublicSchedule, PublicScheduleItem } from "@models/redesign";

type Band = "all" | "A" | "B" | "C";
const hours = (iso: string) => {
  const d = new Date(iso);
  return d.getHours() + d.getMinutes() / 60;
};

export default function ScheduleClient({ initial }: { initial: PublicSchedule | null }) {
  const thisWeek = useMemo(() => weekStart(new Date()), []);
  const [offset, setOffset] = useState(0);
  const start = addDays(thisWeek, offset * 7);
  const { data, isFetching } = useApi<PublicSchedule>(offset === 0 ? null : `PublicSchedule?from=${ymd(start)}`, { id: `sched-${offset}` });
  const sched = offset === 0 ? initial : data;
  const [band, setBand] = useState<Band>("all");
  const [teacher, setTeacher] = useState("all");
  const todayIdx = offset === 0 ? satIndex(new Date().getDay()) : null;
  const [day, setDay] = useState<number>(todayIdx ?? 0);

  const items = (sched?.items ?? []).filter(
    (i) => (band === "all" || (i.level ?? "").startsWith(band)) && (teacher === "all" || i.teacherName === teacher)
  );
  const teachers = [...new Set((sched?.items ?? []).map((i) => i.teacherName).filter(Boolean) as string[])];

  const dayOf = (i: PublicScheduleItem) => satIndex(new Date(i.startsAtUtc).getDay());
  const events: WeekEvent[] = items.map((i) => ({
    key: i.occurrenceId,
    day: dayOf(i),
    start: hours(i.startsAtUtc),
    end: hours(i.endsAtUtc),
    title: i.courseName ?? i.classTitle,
    line: `${hhmm(hours(i.startsAtUtc))} · ${i.level}`,
    extra: i.seatsLeft ? `${fa(i.seatsLeft)} جای خالی` : "تکمیل",
    tone: i.isLive ? "live" : levelTone(i.level),
    full: i.seatsLeft === 0,
    href: i.courseId ? `/courses/${i.courseId}` : undefined,
    label: `${i.courseName ?? i.classTitle}، ${i.teacherName ?? ""}، ${i.seatsLeft ? `${fa(i.seatsLeft)} جای خالی` : "تکمیل"}`,
  }));
  const dayLabels = Array.from({ length: 7 }, (_, i) => dateFa(addDays(start, i), false));
  const dayItems = items.filter((i) => dayOf(i) === day).sort((a, b) => a.startsAtUtc.localeCompare(b.startsAtUtc));

  return (
    <section className="sect s">
      <div className="wrap col gap-m">
        <div className="row between wrap-r gap-m">
          <div className="row wrap-r gap-s">
            <Chips<Band>
              items={[
                { value: "all", label: "همهٔ سطح‌ها" },
                { value: "A", label: "A" },
                { value: "B", label: "B" },
                { value: "C", label: "C" },
              ]}
              value={band}
              onChange={setBand}
              label="سطح"
            />
            {teachers.length > 1 ? (
              <>
                <span className="vline dt-only" />
                <label className="inpw dt-only">
                  <span className="sr">استاد</span>
                  <select className="inp" style={{ height: 36, fontSize: 13.5, width: "auto" }} value={teacher} onChange={(e) => setTeacher(e.target.value)}>
                    <option value="all">همهٔ اساتید</option>
                    {teachers.map((t) => (
                      <option key={t} value={t}>
                        {t}
                      </option>
                    ))}
                  </select>
                </label>
              </>
            ) : null}
          </div>
          <div className="row gap-s">
            <button type="button" className="btn sec sm ic" aria-label="هفتهٔ قبل" onClick={() => setOffset(offset - 1)} disabled={offset <= 0}>
              <Icon name="chevR" size="s" />
            </button>
            <b className="sm num">
              {dateFa(start, false)} تا {dateFa(addDays(start, 6), false)}
            </b>
            <button type="button" className="btn sec sm ic" aria-label="هفتهٔ بعد" onClick={() => setOffset(offset + 1)} disabled={offset >= 6}>
              <Icon name="chevL" size="s" />
            </button>
            {offset !== 0 ? (
              <button type="button" className="btn ghost sm" onClick={() => setOffset(0)}>
                این هفته
              </button>
            ) : null}
          </div>
        </div>

        {isFetching && !sched ? <p className="sm mut">در حال بارگذاری…</p> : null}
        {items.length === 0 ? (
          <Empty icon="cal" title="کلاسی در این هفته نیست" text="هفتهٔ دیگری را ببینید یا برای تعیین سطح درخواست بدهید تا پذیرش کلاس مناسب را پیشنهاد کند." action={<Link className="btn pri sm" href="/placement-request">درخواست تعیین سطح</Link>} />
        ) : (
          <>
            <div className="dt-only">
              <WeekGrid days={dayLabels} todayIndex={todayIdx} events={events} />
            </div>
            <div className="m-only col gap-m">
              <Chips
                scroll
                items={WEEKDAYS_FA.map((d, i) => ({ value: String(i), label: `${d} ${dayLabels[i].split(" ")[0]}`, count: items.filter((x) => dayOf(x) === i).length || undefined }))}
                value={String(day)}
                onChange={(v) => setDay(Number(v))}
                label="روز"
              />
              <div className="col gap-s">
                {dayItems.length === 0 ? (
                  <Empty icon="cal" title="کلاسی در این روز نیست" text="روز دیگری را انتخاب کنید." />
                ) : (
                  dayItems.map((i) => (
                    <Link key={i.occurrenceId} className="card s row gap-m" href={i.courseId ? `/courses/${i.courseId}` : "/placement-request"}>
                      <span className="col" style={{ alignItems: "center", minWidth: 52, gap: 0 }}>
                        <b className="num">{hhmm(hours(i.startsAtUtc))}</b>
                        <span className="xs mut num">{hhmm(hours(i.endsAtUtc))}</span>
                      </span>
                      <span className="vline" />
                      <span className="col grow" style={{ gap: 2 }}>
                        <span className="row gap-s">
                          <Lvl level={i.level} />
                          <b className="sm">{i.courseName ?? i.classTitle}</b>
                        </span>
                        <span className="xs mut">{i.teacherName}</span>
                      </span>
                      {i.seatsLeft ? <Pill tone={i.seatsLeft < 2 ? "warn" : "teal"}>{fa(i.seatsLeft)} جا</Pill> : <Pill tone="out">تکمیل</Pill>}
                    </Link>
                  ))
                )}
              </div>
            </div>
            <div className="row wrap-r gap-l xs mut dt-only">
              <span className="row gap-xs">
                <i style={{ width: 12, height: 12, borderRadius: 3, background: "var(--teal-0)", borderInlineStart: "3px solid var(--teal)" }} />
                سطح A
              </span>
              <span className="row gap-xs">
                <i style={{ width: 12, height: 12, borderRadius: 3, background: "var(--navy-1)", borderInlineStart: "3px solid var(--navy)" }} />
                سطح B
              </span>
              <span className="row gap-xs">
                <i style={{ width: 12, height: 12, borderRadius: 3, background: "var(--warn-1)", borderInlineStart: "3px solid var(--warn)" }} />
                سطح C
              </span>
              <span className="row gap-xs">
                <i style={{ width: 12, height: 12, borderRadius: 3, background: "var(--live-1)", borderInlineStart: "3px solid var(--live)" }} />
                در حال برگزاری
              </span>
              <span>کم‌رنگ = ظرفیت تکمیل</span>
            </div>
          </>
        )}
      </div>
    </section>
  );
}
