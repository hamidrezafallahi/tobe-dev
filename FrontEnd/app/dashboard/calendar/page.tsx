"use client";

import Link from "next/link";
import { useMemo, useState, type FormEvent } from "react";

import type { MyClass } from "@components/dash/common";
import DashShell from "@components/shell/DashShell";
import WeekGrid, { addDays, weekStart, type WeekEvent } from "@components/ui/WeekGrid";
import { Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Pill, Seg, cx } from "@components/ui/kit";
import { Modal } from "@components/ui/overlay";
import { DateTimeField } from "@components/ui/DateTime";
import { satIndex } from "@lib/fa";
import { useI18n } from "@lib/i18n/useI18n";
import { useOpenLiveSession } from "@lib/liveSession";
import { isOccurrenceJoinDay } from "@lib/occurrenceJoin";
import { useAction, useApi } from "@lib/useApi";
import { boundedDuration, validMakeup, type PlanningSummary } from "@lib/schedulingPlan";
import { canOpenLiveSession, hasStaffAccess } from "@lib/utils";
import type { OccurrenceItem } from "@models/index";
import { useAppSelector } from "@store/index";

type View = "week" | "list";
const hours = (d: Date) => d.getHours() + d.getMinutes() / 60;

function localInput(d: Date) {
  const p = (n: number) => String(n).padStart(2, "0");
  return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}T${p(d.getHours())}:${p(d.getMinutes())}`;
}

export default function DashboardCalendarPage() {
  const { t, num, weekdays, fmtIntl, fmtTime, fmtTimeRange, relDay } = useI18n();
  const dayLabel = (d: Date) => fmtIntl(d, { day: "numeric", month: "long" });
  const rangeLabel = (d: Date) => fmtIntl(d, { day: "numeric", month: "long", year: "numeric" });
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
  const classes = useApi<MyClass[]>(teaching ? "Classes/mine" : null, { id: "mine" });
  const { open, busy: opening } = useOpenLiveSession();
  const { run, busy } = useAction();
  const [bulkResult, setBulkResult] = useState<{ createdCount: number; failures?: { classId: number; classTitle: string; statusCode: number }[] } | null>(null);
  const summary = useApi<PlanningSummary>(teaching && makeup?.classId ? `Occurrences/planning-summary?classId=${makeup.classId}` : null, { id: `planning-${makeup?.classId ?? ""}`, fresh: true });
  const plan = summary.currentData?.classId === Number(makeup?.classId) ? summary.currentData : undefined;
  const duration = boundedDuration(plan);
  const makeupMinutes = duration ?? Number(makeup?.minutes);
  const makeupValid = Boolean(makeup && plan && validMakeup(plan, makeup.start, makeupMinutes));

  const rows = useMemo(() => [...(occ.data ?? [])].sort((a, b) => a.startsAtUtc.localeCompare(b.startsAtUtc)), [occ.data]);
  const classIds = useMemo(() => [...new Set(rows.map((r) => r.classId))], [rows]);
  // The server says whether a room is open now; a closed session's id stays on the occurrence for history.
  const isLive = (o: OccurrenceItem) => o.status !== "Cancelled" && Boolean(o.isLive && o.liveSessionId);
  const liveIdOf = (o: OccurrenceItem) => (isLive(o) ? o.liveSessionId ?? null : null);
  const held = (o: OccurrenceItem) => !isLive(o) && (Boolean(o.liveSessionId) || new Date(o.endsAtUtc).getTime() < Date.now());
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
      title: o.titleOverride || o.classTitle || t("cal.session"),
      line: `${fmtTime(s)}${live ? t("cal.live") : o.status === "Cancelled" ? t("cal.cancelled") : ""}`,
      extra: `${t("cal.sessionN", { n: o.sequenceNo })}${o.isMakeup ? t("cal.makeupTag") : ""}`,
      tone: live ? "live" : o.isMakeup ? "c" : (["a", "b", "a"] as const)[classIds.indexOf(o.classId) % 3],
      selected: selected?.id === o.id,
      onClick: () => setSelectedId(o.id),
      label: `${o.classTitle ?? ""} ${relDay(o.startsAtUtc)} ${fmtTimeRange(o.startsAtUtc, o.endsAtUtc)}`,
    };
  });

  async function generate() {
    setBulkResult(null);
    const r = await run<{ createdCount: number; failures?: { classId: number; classTitle: string; statusCode: number }[] }>("Occurrences/generate-mine", "POST", { weeksAhead: 4 });
    if (!r.ok) return;
    setBulkResult(r.data ?? null);
    void occ.refetch();
  }
  async function createMakeup(e: FormEvent) {
    e.preventDefault();
    if (!makeup?.classId || !makeupValid || summary.isFetching) return;
    const s = new Date(makeup.start);
    const en = new Date(s.getTime() + makeupMinutes * 60_000);
    const r = await run("Occurrences/makeup", "POST", { classId: Number(makeup.classId), startsAtUtc: s.toISOString(), endsAtUtc: en.toISOString(), title: makeup.title.trim() || null }, t("cal.makeupCreated"));
    if (r.ok) {
      void summary.refetch();
      setMakeup(null);
      setStart(weekStart(s));
      void occ.refetch();
    }
  }
  async function cancel(o: OccurrenceItem) {
    if (!window.confirm(t("cal.confirmCancel"))) return;
    const r = await run(`Occurrences/${o.id}/cancel`, "POST", {}, t("cal.cancelledToast"));
    if (r.ok) void occ.refetch();
  }

  const detail = selected ? (
    <section className="card flex flex-col gap-4">
      <div className="flex items-center gap-3 justify-between">
        {isLive(selected) ? (
          <Pill tone="live" dot>
            {t("cal.inProgress")}
          </Pill>
        ) : selected.status === "Cancelled" ? (
          <Pill tone="bad">{t("cal.cancelledPill")}</Pill>
        ) : held(selected) ? (
          <Pill tone="out">{t("cal.held")}</Pill>
        ) : (
          <Pill tone="navy">{relDay(selected.startsAtUtc)}</Pill>
        )}
        {selected.isMakeup ? <Pill tone="out">{t("cal.makeup")}</Pill> : null}
      </div>
      <b className="h3">
        {t("cal.titleN", { title: selected.titleOverride || selected.classTitle || "", n: selected.sequenceNo })}
      </b>
      <dl className="kv">
        <dt>{t("cal.time")}</dt>
        <dd>
          {relDay(selected.startsAtUtc)} · {fmtTimeRange(selected.startsAtUtc, selected.endsAtUtc)}
        </dd>
        <dt>{t("cal.mode")}</dt>
        <dd>{selected.deliveryMode === "InPerson" ? [t("modes.InPerson"), selected.place].filter(Boolean).join(" · ") : t("cal.online")}</dd>
      </dl>
      {selected.status === "Cancelled" ? null : (() => {
        const liveId = liveIdOf(selected);
        const joinDay = isOccurrenceJoinDay(selected.startsAtUtc, selected.endsAtUtc);
        const past = held(selected);
        const inPerson = selected.deliveryMode === "InPerson";
        return (
          <>
            {liveId && joinDay ? (
              <Link className="btn pri block" href={`/classroom/${liveId}`}>
                <Icon name="video" />
                {teaching ? t("cal.continueLive") : t("cal.join")}
              </Link>
            ) : canOpen && joinDay && !past && !inPerson ? (
              <button type="button" className="btn pri block" disabled={opening === selected.classId} onClick={() => void open(selected.classId, selected.id)}>
                <Icon name="video" />
                {t("cal.start")}
              </button>
            ) : !teaching && !past && !inPerson ? (
              <span className="btn sec block" aria-disabled="true" style={{ cursor: "default" }}>
                {joinDay ? t("cal.notStarted") : t("cal.fromClassDay")}
              </span>
            ) : null}
            {teaching ? (
              <div className="flex items-center gap-2">
                <Link className="btn sec sm min-w-0 flex-1" href={`/dashboard/attendance/${selected.id}`}>
                  <Icon name="checkC" size="s" />
                  {t("cal.attendance")}
                </Link>
                <button
                  type="button"
                  className="btn sec sm min-w-0 flex-1"
                  onClick={() => {
                    const s = new Date(Math.max(Date.now() + 86_400_000, new Date(selected.startsAtUtc).getTime() + 86_400_000));
                    s.setMinutes(0, 0, 0);
                    setMakeup({ classId: String(selected.classId), start: localInput(s), minutes: String(Math.round((new Date(selected.endsAtUtc).getTime() - new Date(selected.startsAtUtc).getTime()) / 60_000)), title: "" });
                  }}
                >
                  <Icon name="plus" size="s" />
                  {t("cal.makeupSession")}
                </button>
              </div>
            ) : null}
            {teaching && !past && !liveId ? (
              <button type="button" className="lnk xs" style={{ color: "var(--bad)", alignSelf: "flex-start" }} onClick={() => void cancel(selected)}>
                {t("cal.cancelThis")}
              </button>
            ) : null}
          </>
        );
      })()}
    </section>
  ) : null;

  return (
    <DashShell title={t("cal.title")}>
      <PageHead
        title={t("cal.title")}
        sub={t("cal.weekOf", { from: dayLabel(start), to: rangeLabel(addDays(start, 6)) })}
        actions={
          <>
            <Seg<View>
              items={[
                { value: "week", label: t("cal.week") },
                { value: "list", label: t("cal.list") },
              ]}
              value={view}
              onChange={setView}
              label={t("cal.view")}
            />
            <span className="flex items-center gap-1">
              <button type="button" className="btn sec sm ic" aria-label={t("cal.prevWeek")} onClick={() => setStart((d) => addDays(d, -7))}>
                <Icon name="chevR" size="s" />
              </button>
              <button type="button" className="btn sec sm" onClick={() => setStart(weekStart(new Date()))}>
                {t("cal.today")}
              </button>
              <button type="button" className="btn sec sm ic" aria-label={t("cal.nextWeek")} onClick={() => setStart((d) => addDays(d, 7))}>
                <Icon name="chevL" size="s" />
              </button>
            </span>
          </>
        }
      />
      {teaching ? (
        <div className="flex items-center flex-wrap gap-2">
          <button type="button" className="btn sec sm" disabled={busy} onClick={() => void generate()}>
            <Icon name="rotate" size="s" />
            {t("cal.generate")}
          </button>
          <button type="button" className="btn sec sm" disabled={!classes.data?.length} onClick={() => setMakeup({ classId: String(classes.data?.[0]?.id ?? ""), start: localInput(new Date(Date.now() + 86_400_000)), minutes: "90", title: "" })}>
            <Icon name="plus" size="s" />
            {t("cal.makeupSession")}
          </button>
          <Link className="lnk sm" href="/dashboard/schedules" style={{ alignSelf: "center" }}>
            {t("cal.weekly")}
          </Link>
        </div>
      ) : null}

      {bulkResult ? <div role="status" className="well sm">{t("schedAdmin.generated", { count: bulkResult.createdCount })}{bulkResult.failures?.length ? <div className="note bad"><span>{t("cal.bulkFailed")}</span><ul>{bulkResult.failures.map(f => <li key={f.classId}>{f.classTitle} ({f.statusCode})</li>)}</ul></div> : null}</div> : null}
      {occ.isLoading ? (
        <LoadingCards n={2} h={240} />
      ) : occ.error ? (
        <ErrorNote text={occ.error} onRetry={() => void occ.refetch()} />
      ) : (
        <div className="grid grid-cols-1 items-start gap-5 sm:gap-6 desktop:gap-8 desktop:grid-cols-[minmax(0,1fr)_var(--aside,360px)] max-desktop:[&>[data-sticky-aside]]:static" style={{ ["--aside" as string]: "320px" }}>
          <div className="flex flex-col gap-4">
            {rows.length === 0 ? (
              <Empty icon="cal" title={t("cal.emptyT")} text={teaching ? t("cal.emptyTeacher") : t("cal.emptyStudent")} />
            ) : (
              <>
                {view === "week" ? (
                  <WeekGrid days={weekdays.map((_, i) => dayLabel(addDays(start, i)))} todayIndex={todayIdx} events={events} />
                ) : null}
                <div className={cx("flex flex-col gap-4", view === "week" && "m-only")}>
                  {weekdays.map((d, i) => {
                    const day = addDays(start, i);
                    const list = rows.filter((r) => new Date(r.startsAtUtc).toDateString() === day.toDateString());
                    if (!list.length) return null;
                    return (
                      <div key={d} className="flex flex-col gap-2">
                        <b className={cx("sm", todayIdx === i && "tl")}>
                          {d} {dayLabel(day)}
                          {todayIdx === i ? t("cal.todayTag") : ""}
                        </b>
                        {list.map((o) => {
                          const live = isLive(o);
                          return (
                            <button key={o.id} type="button" className="card s flex items-center gap-4" onClick={() => setSelectedId(o.id)} style={{ textAlign: "start", width: "100%", borderColor: live ? "var(--live)" : selected?.id === o.id ? "var(--teal)" : undefined, opacity: o.status === "Cancelled" ? 0.6 : 1 }}>
                              <span className="flex flex-col gap-3" style={{ minWidth: 48, gap: 0 }}>
                                <b className="tabular-nums">{fmtTime(o.startsAtUtc)}</b>
                                <span className="xs mut tabular-nums">{fmtTime(o.endsAtUtc)}</span>
                              </span>
                              <span className="w-px self-stretch bg-(--line)" />
                              <span className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 2 }}>
                                <b className="sm">{o.titleOverride || o.classTitle}</b>
                                <span className="xs mut">
                                  {t("cal.sessionN", { n: o.sequenceNo })}
                                  {o.isMakeup ? t("cal.makeupTag") : ""}
                                </span>
                              </span>
                              {live ? (
                                <Pill tone="live" dot>
                                  {t("cal.livePill")}
                                </Pill>
                              ) : o.status === "Cancelled" ? (
                                <Pill tone="bad">{t("cal.cancelPill")}</Pill>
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
          <aside data-sticky-aside className="flex flex-col gap-4 sm:sticky sm:top-24">
            {detail}
            <div className="card flex flex-col gap-2">
              <b className="h4">{t("cal.thisWeek")}</b>
              <div className="flex items-center gap-3 justify-between sm">
                <span>{t("cal.sessions")}</span>
                <b className="tabular-nums">{num(active.length)}</b>
              </div>
              <div className="flex items-center gap-3 justify-between sm">
                <span>{teaching ? t("cal.teachingHours") : t("cal.classHours")}</span>
                <b className="tabular-nums">{num(Math.round(teachingHours * 10) / 10)}</b>
              </div>
            </div>
          </aside>
        </div>
      )}

      <Modal
        open={makeup !== null}
        onClose={() => setMakeup(null)}
        title={t("cal.makeupSession")}
        footer={
          <>
            <button type="button" className="btn ghost" onClick={() => setMakeup(null)}>
              {t("common.cancel")}
            </button>
            <button type="submit" form="makeup-form" className="btn pri" disabled={busy || summary.isFetching || !makeupValid}>
              {t("cal.createSession")}
            </button>
          </>
        }
      >
        {makeup ? (
          <form id="makeup-form" className="flex flex-col gap-4" onSubmit={(e) => void createMakeup(e)}>
            <Field label={t("cal.class")}>
              <select className="inp" value={makeup.classId} onChange={(e) => setMakeup({ ...makeup, classId: e.target.value })} required>
                {(classes.data ?? []).map((c) => (
                  <option key={c.id} value={c.id}>
                    {c.title}
                  </option>
                ))}
              </select>
            </Field>
            {summary.error ? <ErrorNote text={summary.error} onRetry={() => void summary.refetch()} /> : null}
            {plan?.remainingSessionCount != null ? <p className="well sm">{t("cal.makeupRemaining", { count: plan.remainingSessionCount })}</p> : null}
            {plan && !makeupValid ? <p className="note bad sm">{t("cal.makeupInvalid")}</p> : null}
            <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
              <Field label={t("cal.startLabel")}>
                <DateTimeField value={makeup.start} onChange={(v) => setMakeup({ ...makeup, start: v })} required />
              </Field>
              <Field label={t("cal.minutes")}>
                <input className="inp tabular-nums" type="number" min={15} max={240} step={1} disabled={duration != null} value={duration ?? makeup.minutes} onChange={(e) => setMakeup({ ...makeup, minutes: e.target.value })} required />
              </Field>
            </div>
            <Field label={t("cal.titleLabel")} optional hint={t("cal.titleHint")}>
              <input className="inp" value={makeup.title} onChange={(e) => setMakeup({ ...makeup, title: e.target.value })} maxLength={120} />
            </Field>
            <p className="xs mut">{t("cal.makeupNote")}</p>
          </form>
        ) : null}
      </Modal>
    </DashShell>
  );
}
