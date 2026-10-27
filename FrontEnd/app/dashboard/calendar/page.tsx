"use client";

import Link from "next/link";
import { useMemo, useState, type FormEvent } from "react";

import type { MyClass } from "@components/dash/common";
import DashShell from "@components/shell/DashShell";
import WeekGrid, { addDays, weekStart, type WeekEvent } from "@components/ui/WeekGrid";
import { Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Pill, Seg, cx } from "@components/ui/kit";
import { Modal } from "@components/ui/overlay";
import { DateTimeField } from "@components/ui/DateTime";
import { fa, relDayFa, satIndex, timeFa, timeRangeFa, WEEKDAYS_FA } from "@lib/fa";
import { useOpenLiveSession } from "@lib/liveSession";
import { isOccurrenceJoinDay } from "@lib/occurrenceJoin";
import { useAction, useApi } from "@lib/useApi";
import { canOpenLiveSession, hasStaffAccess } from "@lib/utils";
import type { OccurrenceItem } from "@models/index";
import { useAppSelector } from "@store/index";

type View = "week" | "list";
type LiveLite = { id: number; classId: number; status: string };
const dayLabel = new Intl.DateTimeFormat("fa-IR-u-ca-persian", { day: "numeric", month: "long" });
const rangeLabel = new Intl.DateTimeFormat("fa-IR-u-ca-persian", { day: "numeric", month: "long", year: "numeric" });
const hours = (d: Date) => d.getHours() + d.getMinutes() / 60;

function localInput(d: Date) {
  const p = (n: number) => String(n).padStart(2, "0");
  return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}T${p(d.getHours())}:${p(d.getMinutes())}`;
}

export default function DashboardCalendarPage() {
  const role = useAppSelector((s) => s.auth.role);
  const teaching = role === "Teacher" || hasStaffAccess(role);
  const canOpen = canOpenLiveSession(role);
  const [start, setStart] = useState(() => weekStart(new Date()));
  const [view, setView] = useState<View>("week");
  const [selectedId, setSelectedId] = useState<number | null>(null);
  const [makeup, setMakeup] = useState<{ classId: string; start: string; minutes: string; title: string } | null>(null);
  const end = addDays(start, 7);
  const url = `Occurrences/mine?fromUtc=${encodeURIComponent(start.toISOString())}&toUtc=${encodeURIComponent(end.toISOString())}`;
  const occ = useApi<OccurrenceItem[]>(url, { id: url });
  const lives = useApi<LiveLite[]>("LiveSessions/active", { id: "lives-active" });
  const classes = useApi<MyClass[]>(teaching ? "Classes/mine" : null, { id: "mine" });
  const { open, busy: opening } = useOpenLiveSession();
  const { run, busy } = useAction();

  const rows = useMemo(() => [...(occ.data ?? [])].sort((a, b) => a.startsAtUtc.localeCompare(b.startsAtUtc)), [occ.data]);
  const classIds = useMemo(() => [...new Set(rows.map((r) => r.classId))], [rows]);
  const liveIdOf = (o: OccurrenceItem) => o.liveSessionId ?? (lives.data ?? []).find((s) => s.classId === o.classId)?.id ?? null;
  const isLive = (o: OccurrenceItem) => o.status !== "Cancelled" && Boolean(liveIdOf(o)) && new Date(o.endsAtUtc).getTime() > Date.now() - 30 * 60_000 && isOccurrenceJoinDay(o.startsAtUtc, o.endsAtUtc);
  const todayIdx = new Date() >= start && new Date() < end ? satIndex(new Date().getDay()) : null;
  const selected = rows.find((r) => r.id === selectedId) ?? rows.find((r) => isLive(r)) ?? rows.find((r) => new Date(r.endsAtUtc).getTime() > Date.now()) ?? null;
  const active = rows.filter((r) => r.status !== "Cancelled");
  const teachingHours = active.reduce((h, r) => h + (new Date(r.endsAtUtc).getTime() - new Date(r.startsAtUtc).getTime()) / 3_600_000, 0);

  const events: WeekEvent[] = rows.map((o) => {
    const s = new Date(o.startsAtUtc);
    const e = new Date(o.endsAtUtc);
    const live = isLive(o);
    return {
      key: o.id,
      day: satIndex(s.getDay()),
      start: hours(s),
      end: Math.max(hours(s) + 0.5, hours(e)),
      title: o.titleOverride || o.classTitle || "جلسه",
      line: `${timeFa(s)}${live ? " · زنده" : o.status === "Cancelled" ? " · لغو" : ""}`,
      extra: `جلسهٔ ${fa(o.sequenceNo)}${o.isMakeup ? " · جبرانی" : ""}`,
      tone: live ? "live" : o.isMakeup ? "c" : (["a", "b", "a"] as const)[classIds.indexOf(o.classId) % 3],
      selected: selected?.id === o.id,
      onClick: () => setSelectedId(o.id),
      label: `${o.classTitle ?? ""} ${relDayFa(o.startsAtUtc)} ${timeRangeFa(o.startsAtUtc, o.endsAtUtc)}`,
    };
  });

  async function generate() {
    const r = await run<{ createdCount?: number; classesSkippedNoSchedule?: number; skippedClassTitles?: string[] }>("Occurrences/generate-mine", "POST", { weeksAhead: 4 });
    if (!r.ok) return;
    void occ.refetch();
  }
  async function createMakeup(e: FormEvent) {
    e.preventDefault();
    if (!makeup?.classId || !makeup.start) return;
    const s = new Date(makeup.start);
    const en = new Date(s.getTime() + Number(makeup.minutes || 90) * 60_000);
    const r = await run("Occurrences/makeup", "POST", { classId: Number(makeup.classId), startsAtUtc: s.toISOString(), endsAtUtc: en.toISOString(), title: makeup.title.trim() || null }, "جلسهٔ جبرانی ساخته شد");
    if (r.ok) {
      setMakeup(null);
      setStart(weekStart(s));
      void occ.refetch();
    }
  }
  async function cancel(o: OccurrenceItem) {
    if (!window.confirm("این جلسه لغو شود؟ زبان‌آموزان در تقویمشان «لغو شد» می‌بینند.")) return;
    const r = await run(`Occurrences/${o.id}/cancel`, "POST", {}, "جلسه لغو شد");
    if (r.ok) void occ.refetch();
  }

  const detail = selected ? (
    <section className="card col gap-m">
      <div className="row between">
        {isLive(selected) ? (
          <Pill tone="live" dot>
            در حال برگزاری
          </Pill>
        ) : selected.status === "Cancelled" ? (
          <Pill tone="bad">لغو شد</Pill>
        ) : new Date(selected.endsAtUtc).getTime() < Date.now() ? (
          <Pill tone="out">برگزار شد</Pill>
        ) : (
          <Pill tone="navy">{relDayFa(selected.startsAtUtc)}</Pill>
        )}
        {selected.isMakeup ? <Pill tone="out">جبرانی</Pill> : null}
      </div>
      <b className="h3">
        {selected.titleOverride || selected.classTitle} · جلسهٔ {fa(selected.sequenceNo)}
      </b>
      <dl className="kv">
        <dt>زمان</dt>
        <dd>
          {relDayFa(selected.startsAtUtc)} · {timeRangeFa(selected.startsAtUtc, selected.endsAtUtc)}
        </dd>
        <dt>برگزاری</dt>
        <dd>آنلاین</dd>
      </dl>
      {selected.status === "Cancelled" ? null : (() => {
        const liveId = liveIdOf(selected);
        const joinDay = isOccurrenceJoinDay(selected.startsAtUtc, selected.endsAtUtc);
        const past = new Date(selected.endsAtUtc).getTime() < Date.now();
        return (
          <>
            {liveId && joinDay ? (
              <Link className="btn pri block" href={`/classroom/${liveId}`}>
                <Icon name="video" />
                {teaching ? "ادامهٔ جلسهٔ زنده" : "ورود به کلاس"}
              </Link>
            ) : canOpen && joinDay && !past ? (
              <button type="button" className="btn pri block" disabled={opening === selected.classId} onClick={() => void open(selected.classId, selected.id)}>
                <Icon name="video" />
                شروع کلاس آنلاین
              </button>
            ) : !teaching && !past ? (
              <span className="btn sec block" aria-disabled="true" style={{ cursor: "default" }}>
                {joinDay ? "استاد هنوز کلاس را شروع نکرده است" : "ورود از روز کلاس فعال می‌شود"}
              </span>
            ) : null}
            {teaching ? (
              <div className="row gap-s">
                <Link className="btn sec sm grow" href={`/dashboard/attendance/${selected.id}`}>
                  <Icon name="checkC" size="s" />
                  حضور و غیاب
                </Link>
                <button
                  type="button"
                  className="btn sec sm grow"
                  onClick={() => {
                    const s = new Date(Math.max(Date.now() + 86_400_000, new Date(selected.startsAtUtc).getTime() + 86_400_000));
                    s.setMinutes(0, 0, 0);
                    setMakeup({ classId: String(selected.classId), start: localInput(s), minutes: String(Math.round((new Date(selected.endsAtUtc).getTime() - new Date(selected.startsAtUtc).getTime()) / 60_000)), title: "" });
                  }}
                >
                  <Icon name="plus" size="s" />
                  جلسهٔ جبرانی
                </button>
              </div>
            ) : null}
            {teaching && !past && !liveId ? (
              <button type="button" className="lnk xs" style={{ color: "var(--bad)", alignSelf: "flex-start" }} onClick={() => void cancel(selected)}>
                لغو این جلسه
              </button>
            ) : null}
          </>
        );
      })()}
    </section>
  ) : null;

  return (
    <DashShell title="تقویم">
      <PageHead
        title="تقویم"
        sub={`هفتهٔ ${dayLabel.format(start)} تا ${rangeLabel.format(addDays(start, 6))}`}
        actions={
          <>
            <Seg<View>
              items={[
                { value: "week", label: "هفته" },
                { value: "list", label: "فهرست" },
              ]}
              value={view}
              onChange={setView}
              label="نمای تقویم"
            />
            <span className="row gap-xs">
              <button type="button" className="btn sec sm ic" aria-label="هفتهٔ قبل" onClick={() => setStart((d) => addDays(d, -7))}>
                <Icon name="chevR" size="s" />
              </button>
              <button type="button" className="btn sec sm" onClick={() => setStart(weekStart(new Date()))}>
                امروز
              </button>
              <button type="button" className="btn sec sm ic" aria-label="هفتهٔ بعد" onClick={() => setStart((d) => addDays(d, 7))}>
                <Icon name="chevL" size="s" />
              </button>
            </span>
          </>
        }
      />
      {teaching ? (
        <div className="row wrap-r gap-s">
          <button type="button" className="btn sec sm" disabled={busy} onClick={() => void generate()}>
            <Icon name="rotate" size="s" />
            ساخت جلسه‌های ۴ هفتهٔ آینده از برنامهٔ هفتگی
          </button>
          <button type="button" className="btn sec sm" disabled={!classes.data?.length} onClick={() => setMakeup({ classId: String(classes.data?.[0]?.id ?? ""), start: localInput(new Date(Date.now() + 86_400_000)), minutes: "90", title: "" })}>
            <Icon name="plus" size="s" />
            جلسهٔ جبرانی
          </button>
          <Link className="lnk sm" href="/dashboard/schedules" style={{ alignSelf: "center" }}>
            برنامهٔ هفتگی کلاس‌ها
          </Link>
        </div>
      ) : null}

      {occ.isLoading ? (
        <LoadingCards n={2} h={240} />
      ) : occ.error ? (
        <ErrorNote onRetry={() => void occ.refetch()} />
      ) : (
        <div className="split t-stack" style={{ ["--aside" as string]: "320px" }}>
          <div className="col gap-m">
            {rows.length === 0 ? (
              <Empty icon="cal" title="این هفته جلسه‌ای نیست" text={teaching ? "اگر کلاس برنامهٔ هفتگی دارد، «ساخت جلسه‌ها» را بزنید." : "هفته‌های دیگر را ببینید."} />
            ) : (
              <>
                {view === "week" ? (
                  <WeekGrid days={WEEKDAYS_FA.map((_, i) => dayLabel.format(addDays(start, i)))} todayIndex={todayIdx} events={events} />
                ) : null}
                <div className={cx("col gap-m", view === "week" && "m-only")}>
                  {WEEKDAYS_FA.map((d, i) => {
                    const day = addDays(start, i);
                    const list = rows.filter((r) => new Date(r.startsAtUtc).toDateString() === day.toDateString());
                    if (!list.length) return null;
                    return (
                      <div key={d} className="col gap-s">
                        <b className={cx("sm", todayIdx === i && "tl")}>
                          {d} {dayLabel.format(day)}
                          {todayIdx === i ? " · امروز" : ""}
                        </b>
                        {list.map((o) => {
                          const live = isLive(o);
                          return (
                            <button key={o.id} type="button" className="card s row gap-m" onClick={() => setSelectedId(o.id)} style={{ textAlign: "start", width: "100%", borderColor: live ? "var(--live)" : selected?.id === o.id ? "var(--teal)" : undefined, opacity: o.status === "Cancelled" ? 0.6 : 1 }}>
                              <span className="col" style={{ minWidth: 48, gap: 0 }}>
                                <b className="num">{timeFa(o.startsAtUtc)}</b>
                                <span className="xs mut num">{timeFa(o.endsAtUtc)}</span>
                              </span>
                              <span className="vline" />
                              <span className="col grow" style={{ gap: 2 }}>
                                <b className="sm">{o.titleOverride || o.classTitle}</b>
                                <span className="xs mut">
                                  جلسهٔ {fa(o.sequenceNo)}
                                  {o.isMakeup ? " · جبرانی" : ""}
                                </span>
                              </span>
                              {live ? (
                                <Pill tone="live" dot>
                                  زنده
                                </Pill>
                              ) : o.status === "Cancelled" ? (
                                <Pill tone="bad">لغو</Pill>
                              ) : null}
                            </button>
                          );
                        })}
                      </div>
                    );
                  })}
                </div>
              </>
            )}
          </div>
          <aside className="col gap-m sticky">
            {detail}
            <div className="card col gap-s">
              <b className="h4">این هفته</b>
              <div className="row between sm">
                <span>جلسه</span>
                <b className="num">{fa(active.length)}</b>
              </div>
              <div className="row between sm">
                <span>{teaching ? "ساعت تدریس" : "ساعت کلاس"}</span>
                <b className="num">{fa(Math.round(teachingHours * 10) / 10)}</b>
              </div>
            </div>
          </aside>
        </div>
      )}

      <Modal
        open={makeup !== null}
        onClose={() => setMakeup(null)}
        title="جلسهٔ جبرانی"
        footer={
          <>
            <button type="button" className="btn ghost" onClick={() => setMakeup(null)}>
              انصراف
            </button>
            <button type="submit" form="makeup-form" className="btn pri" disabled={busy}>
              ساخت جلسه
            </button>
          </>
        }
      >
        {makeup ? (
          <form id="makeup-form" className="col gap-m" onSubmit={(e) => void createMakeup(e)}>
            <Field label="کلاس">
              <select className="inp" value={makeup.classId} onChange={(e) => setMakeup({ ...makeup, classId: e.target.value })} required>
                {(classes.data ?? []).map((c) => (
                  <option key={c.id} value={c.id}>
                    {c.title}
                  </option>
                ))}
              </select>
            </Field>
            <div className="g" style={{ ["--c" as string]: 2, ["--ct" as string]: 2, ["--cm" as string]: 1, gap: 12 }}>
              <Field label="شروع">
                <DateTimeField value={makeup.start} onChange={(v) => setMakeup({ ...makeup, start: v })} required />
              </Field>
              <Field label="مدت (دقیقه)">
                <input className="inp num" type="number" min={15} max={240} step={15} value={makeup.minutes} onChange={(e) => setMakeup({ ...makeup, minutes: e.target.value })} required />
              </Field>
            </div>
            <Field label="عنوان" optional hint="مثلاً «جبرانی جلسهٔ ۵»">
              <input className="inp" value={makeup.title} onChange={(e) => setMakeup({ ...makeup, title: e.target.value })} maxLength={120} />
            </Field>
            <p className="xs mut">جلسه در تقویم زبان‌آموزان این کلاس نمایش داده می‌شود.</p>
          </form>
        ) : null}
      </Modal>
    </DashShell>
  );
}
