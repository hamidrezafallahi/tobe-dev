"use client";

import { useEffect, useMemo, useState, type FormEvent } from "react";

import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import WeekGrid, { levelTone, type WeekEvent } from "@components/ui/WeekGrid";
import { Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Pill } from "@components/ui/kit";
import { Modal } from "@components/ui/overlay";
import { DateField, TimeField } from "@components/ui/DateTime";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import { boundedDuration, endForDuration, generationPreview, utcToday, validSlot, type PlanningSummary, type GenerationResult } from "@lib/schedulingPlan";
import { hasStaffAccess } from "@lib/utils";
import { useAppSelector } from "@store/index";

type Schedule = { id: number; classId: number; dayOfWeek: number | string; startTime: string; endTime: string; roomOrOnlineNote?: string | null };
type ClassRow = { id: number; title: string; level: string; teacherUserId?: number | null; teacherName?: string | null; deliveryMode?: string };
type Slot = { id?: number; day: string; start: string; end: string; note: string };

const DOW: Record<string, number> = { Sunday: 0, Monday: 1, Tuesday: 2, Wednesday: 3, Thursday: 4, Friday: 5, Saturday: 6 };
const jsDay = (d: number | string) => (typeof d === "number" ? d : DOW[d] ?? Number(d));
const satIdx = (d: number | string) => (jsDay(d) + 1) % 7;
const hm = (t: string) => String(t).slice(0, 5);
const toH = (t: string) => {
  const [h, m] = hm(t).split(":").map(Number);
  return h + m / 60;
};

/** Weekly slots per class, teacher conflicts, and generating real sessions for 1–12 weeks. */
export default function SchedulesPage() {
  const { t, digits, weekdays } = useI18n();
  // Saturday-first select options with the .NET DayOfWeek value.
  const DAY_OPTIONS = weekdays.map((name, i) => ({ name, value: (i + 6) % 7 }));
  const role = useAppSelector((s) => s.auth.role);
  const staff = hasStaffAccess(role);
  const schedules = useApi<Schedule[]>("Schedules", { id: "schedules-all" });
  const classes = useApi<ClassRow[]>(staff ? "Classes" : "Classes/mine", { id: staff ? "classes-all" : "mine" });
  const { run, busy } = useAction();
  const [classId, setClassId] = useState("");
  const [slot, setSlot] = useState<Slot>({ day: "6", start: "18:00", end: "19:30", note: "" });
  const [editing, setEditing] = useState<Slot | null>(null);
  const [weeks, setWeeks] = useState(8);
  const [fromDate, setFromDate] = useState(utcToday);
  const [result, setResult] = useState<GenerationResult | null>(null);
  const summary = useApi<PlanningSummary>(classId ? `Occurrences/planning-summary?classId=${classId}` : null, { id: `planning-${classId}`, fresh: true });
  const plan = summary.currentData?.classId === Number(classId) ? summary.currentData : undefined;
  const duration = boundedDuration(plan);
  useEffect(() => { setEditing(null); setResult(null); setFromDate(utcToday()); }, [classId]);
  useEffect(() => { if (duration != null) setSlot(s => ({ ...s, end: endForDuration(s.start, duration) })); }, [duration]);

  const classList = useMemo(() => [...(classes.data ?? [])].sort((a, b) => a.title.localeCompare(b.title)), [classes.data]);
  useEffect(() => {
    if (!classId && classList.length) setClassId(String(classList[0].id));
  }, [classList, classId]);
  const cls = classList.find((c) => String(c.id) === classId);
  const inPerson = cls?.deliveryMode === "InPerson";
  const classOf = new Map(classList.map((c) => [c.id, c]));
  const all = schedules.data ?? [];
  const mine = all.filter((s) => String(s.classId) === classId).sort((a, b) => satIdx(a.dayOfWeek) - satIdx(b.dayOfWeek) || hm(a.startTime).localeCompare(hm(b.startTime)));

  // Same teacher, same day, overlapping times across different classes.
  const conflicts = useMemo(() => {
    if (!cls?.teacherUserId) return [] as Array<{ a: Schedule; b: Schedule }>;
    const teacherSlots = all.filter((s) => classOf.get(s.classId)?.teacherUserId === cls.teacherUserId);
    const out: Array<{ a: Schedule; b: Schedule }> = [];
    for (const a of mine)
      for (const b of teacherSlots)
        if (b.classId !== a.classId && jsDay(b.dayOfWeek) === jsDay(a.dayOfWeek) && toH(a.startTime) < toH(b.endTime) && toH(b.startTime) < toH(a.endTime)) out.push({ a, b });
    return out;
  }, [all, mine, cls, classOf]);
  const conflictIds = new Set(conflicts.map((c) => c.a.id));
  const preview = plan ? generationPreview(plan, fromDate, weeks, mine.map(s => jsDay(s.dayOfWeek))) : null;
  const mismatch = duration != null && mine.some(s => !validSlot(hm(s.startTime), hm(s.endTime), duration));
  const slotValid = validSlot(slot.start, slot.end, duration);

  const teacherWeek: WeekEvent[] = cls?.teacherUserId
    ? all
        .filter((s) => classOf.get(s.classId)?.teacherUserId === cls.teacherUserId)
        .map((s) => ({
          key: s.id,
          day: satIdx(s.dayOfWeek),
          start: toH(s.startTime),
          end: toH(s.endTime),
          title: classOf.get(s.classId)?.title ?? "",
          line: `${digits(hm(s.startTime))}–${digits(hm(s.endTime))}`,
          tone: String(s.classId) === classId ? "live" : levelTone(classOf.get(s.classId)?.level),
          onClick: () => setClassId(String(s.classId)),
          label: classOf.get(s.classId)?.title,
        }))
    : [];

  async function add(e: FormEvent) {
    e.preventDefault();
    if (!classId || !plan || !slotValid) return;
    const r = await run("Schedules", "POST", { classId: Number(classId), dayOfWeek: Number(slot.day), startTime: `${slot.start}:00`, endTime: `${slot.end}:00`, roomOrOnlineNote: inPerson ? slot.note.trim() || null : null, recurringDescription: null }, t("schedAdmin.added"));
    if (r.ok) void schedules.refetch();
  }
  async function saveEdit(e: FormEvent) {
    e.preventDefault();
    if (!editing?.id || !plan || !validSlot(editing.start, editing.end, duration)) return;
    const r = await run(`Schedules/${editing.id}`, "PUT", { dayOfWeek: Number(editing.day), startTime: `${editing.start}:00`, endTime: `${editing.end}:00`, roomOrOnlineNote: editing.note.trim() || null, recurringDescription: null }, t("schedAdmin.updated"));
    if (r.ok) {
      setEditing(null);
      void schedules.refetch();
    }
  }
  async function remove(s: Schedule) {
    if (!window.confirm(t("schedAdmin.confirmDelete"))) return;
    const r = await run(`Schedules/${s.id}`, "DELETE", undefined, t("schedAdmin.deleted"));
    if (r.ok) void schedules.refetch();
  }
  async function generate() {
    if (!classId || !plan || !preview?.valid || preview.upperBound === 0 || mismatch || summary.isFetching || summary.error) return;
    setResult(null);
    const r = await run<GenerationResult>("Occurrences/generate", "POST", { classId: Number(classId), weeksAhead: weeks, fromDateUtc: fromDate });
    if (r.ok && r.data) setResult(r.data);
    void summary.refetch();
  }

  return (
    <DashShell title={t("schedAdmin.title")}>
      <PageHead
        title={t("schedAdmin.title")}
        sub={t("schedAdmin.sub")}
        actions={
          <label className="inpw" style={{ minWidth: 240 }}>
            <span className="sr-only">{t("schedAdmin.class")}</span>
            <select data-testid="schedule-class" className="inp" value={classId} disabled={busy} onChange={(e) => setClassId(e.target.value)}>
              {classList.map((c) => (
                <option key={c.id} value={c.id}>
                  {c.title}
                  {c.teacherName ? ` · ${c.teacherName}` : ""}
                </option>
              ))}
            </select>
          </label>
        }
      />
      {schedules.isLoading || classes.isLoading ? (
        <LoadingCards n={2} />
      ) : schedules.error ? (
        <ErrorNote text={schedules.error} onRetry={() => void schedules.refetch()} />
      ) : classes.error ? (
        <ErrorNote text={classes.error} onRetry={() => void classes.refetch()} />
      ) : !cls ? (
        <Empty icon="grid" title={t("schedAdmin.noClass")} />
      ) : (
        <>
          {summary.error ? <ErrorNote text={summary.error} onRetry={() => void summary.refetch()} /> : null}
          {conflicts.map(({ a, b }) => (
            <div key={`${a.id}-${b.id}`} className="note bad">
              <Icon name="alert" />
              <span className="sm">
                <b>{t("schedAdmin.conflict")}</b>{" "}
                {t("schedAdmin.conflictText", {
                  teacher: cls.teacherName ?? "",
                  day: weekdays[satIdx(a.dayOfWeek)],
                  from: digits(hm(a.startTime)),
                  to: digits(hm(a.endTime)),
                  class: cls.title,
                  other: classOf.get(b.classId)?.title ?? "",
                })}
              </span>
            </div>
          ))}
          <div className="grid grid-cols-1 items-start gap-5 sm:gap-6 desktop:gap-8 desktop:grid-cols-[minmax(0,1fr)_var(--aside,360px)] max-desktop:[&>[data-sticky-aside]]:static" style={{ ["--aside" as string]: "360px" }}>
            <section className="card flex flex-col gap-4">
              <b className="h3">{t("schedAdmin.weeklyOf", { class: cls.title })}</b>
              <DataTable
                rows={mine}
                rowKey={(s) => s.id}
                empty={<p className="sm mut">{t("schedAdmin.noSlots")}</p>}
                columns={[
                  { header: t("schedAdmin.day"), cell: (s) => <b>{weekdays[satIdx(s.dayOfWeek)]}</b> },
                  { header: t("schedAdmin.start"), cell: (s) => <span className="tabular-nums">{digits(hm(s.startTime))}</span> },
                  { header: t("schedAdmin.end"), cell: (s) => <span className="tabular-nums">{digits(hm(s.endTime))}</span> },
                  { header: t("schedAdmin.place"), cell: (s) => s.roomOrOnlineNote || t(inPerson ? "schedAdmin.inPerson" : "schedAdmin.online") },
                  {
                    header: "",
                    end: true,
                    cell: (s) => (
                      <span className="flex items-center gap-1" style={{ justifyContent: "flex-end" }}>
                        {conflictIds.has(s.id) ? <Pill tone="bad">{t("schedAdmin.conflictPill")}</Pill> : null}
                        <button type="button" className="btn ghost xs ic" aria-label={t("schedAdmin.edit")} disabled={busy || !plan} onClick={() => setEditing({ id: s.id, day: String(jsDay(s.dayOfWeek)), start: hm(s.startTime), end: duration == null ? hm(s.endTime) : endForDuration(hm(s.startTime), duration), note: s.roomOrOnlineNote ?? "" })}>
                          <Icon name="edit" size="s" />
                        </button>
                        <button type="button" className="btn ghost xs ic" aria-label={t("schedAdmin.delete")} disabled={busy || !plan} onClick={() => void remove(s)}>
                          <Icon name="trash" size="s" />
                        </button>
                      </span>
                    ),
                  },
                ]}
              />
              <form className="flex items-center flex-wrap gap-2" style={{ alignItems: "flex-end" }} onSubmit={(e) => void add(e)}>
                <div style={{ flex: "1 1 120px" }}>
                  <Field label={t("schedAdmin.day")}>
                    <select className="inp" value={slot.day} onChange={(e) => setSlot({ ...slot, day: e.target.value })}>
                      {DAY_OPTIONS.map((d) => (
                        <option key={d.value} value={d.value}>
                          {d.name}
                        </option>
                      ))}
                    </select>
                  </Field>
                </div>
                <div style={{ flex: "1 1 100px" }}>
                  <Field label={t("schedAdmin.start")}>
                    <TimeField value={slot.start} onChange={(v) => setSlot({ ...slot, start: v, end: duration == null ? slot.end : endForDuration(v, duration) })} required />
                  </Field>
                </div>
                <div style={{ flex: "1 1 100px" }}>
                  <Field label={t("schedAdmin.end")}>
                    <TimeField value={slot.end} onChange={(v) => setSlot({ ...slot, end: v })} disabled={duration != null} required />
                  </Field>
                </div>
                {inPerson ? (
                  <div style={{ flex: "1 1 140px" }}>
                    <Field label={t("schedAdmin.place")} optional>
                      <input className="inp" value={slot.note} onChange={(e) => setSlot({ ...slot, note: e.target.value })} placeholder={t("schedAdmin.placeHint")} maxLength={120} />
                    </Field>
                  </div>
                ) : null}
                <button type="submit" className="btn soft" style={{ height: 46 }} disabled={busy || !plan || !slotValid}>
                  <Icon name="plus" size="s" />
                  {t("schedAdmin.add")}
                </button>
              </form>
            </section>
            <section className="card flex flex-col gap-4">
              <b className="h3">{t("schedAdmin.generateH")}</b>
              <span className="sm mut">{t("schedAdmin.generateS")}</span>
              {plan ? (
                <div data-testid="planning-summary" className="well flex flex-col gap-2 sm">
                  <div className="flex justify-between gap-2"><span>{t("schedAdmin.planned")}</span><b data-testid="planned-count">{plan.plannedSessionCount == null ? t("schedAdmin.unbounded") : digits(String(plan.plannedSessionCount))}</b></div>
                  <div className="flex justify-between gap-2"><span>{t("schedAdmin.existing")}</span><b data-testid="existing-count">{digits(String(plan.nonCancelledSessionCount))}</b></div>
                  <div className="flex justify-between gap-2"><span>{t("schedAdmin.cancelledCount")}</span><b>{digits(String(plan.cancelledSessionCount))}</b></div>
                  <div className="flex justify-between gap-2"><span>{t("schedAdmin.remaining")}</span><b data-testid="remaining-count">{plan.remainingSessionCount == null ? "—" : digits(String(plan.remainingSessionCount))}</b></div>
                  {duration != null ? <span>{t("schedAdmin.durationHint", { minutes: duration })}</span> : null}
                  {plan.plannedSessionCount != null ? <span>{t("schedAdmin.termRange", { from: plan.termStartDate ?? "—", to: plan.termEndDate ?? "—" })}</span> : null}
                </div>
              ) : summary.isFetching ? <LoadingCards n={1} /> : null}
              <Field label={t("schedAdmin.fromDate")} hint={t("schedAdmin.utcHint")}>
                <DateField value={fromDate} onChange={setFromDate} required />
              </Field>
              {mismatch ? <div className="note bad sm">{t("schedAdmin.durationMismatch")}</div> : null}
              {preview && !preview.valid ? <div className="note bad sm">{t("schedAdmin.invalidWindow")}</div> : null}
              <div className="flex items-center gap-2">
                <button type="button" className="btn sec ic" onClick={() => setWeeks((w) => Math.max(1, w - 1))} aria-label={t("schedAdmin.fewer")}>
                  <Icon name="chevR" size="s" />
                </button>
                <b className="h2 tabular-nums min-w-0 flex-1" style={{ textAlign: "center" }}>
                  {t("schedAdmin.weeks", { count: weeks })}
                </b>
                <button type="button" className="btn sec ic" onClick={() => setWeeks((w) => Math.min(12, w + 1))} aria-label={t("schedAdmin.more")}>
                  <Icon name="chevL" size="s" />
                </button>
              </div>
              <div className="well sm">
                {!mine.length ? t("schedAdmin.addFirst") : preview?.valid ? t("schedAdmin.previewBound", { count: preview.upperBound }) : t("schedAdmin.previewUnavailable")}
              </div>
              <button type="button" className="btn pri block" data-testid="generate-sessions" disabled={busy || summary.isFetching || !!summary.error || !plan || !mine.length || !preview?.valid || preview.upperBound === 0 || mismatch} onClick={() => void generate()}>
                {t("schedAdmin.generate")}
              </button>
              {result?.classId === Number(classId) ? <div role="status" data-testid="generation-result" className="well sm">{t("schedAdmin.result", { created: result.createdCount, skipped: result.existingSkippedCount })}</div> : null}
            </section>
          </div>
          {teacherWeek.length ? (
            <section className="flex flex-col gap-2 d-only">
              <b className="h3">{t("schedAdmin.weekOf", { teacher: cls.teacherName ?? "" })}</b>
              <WeekGrid days={weekdays.map(() => "")} events={teacherWeek} label={t("schedAdmin.weekGridOf", { teacher: cls.teacherName ?? "" })} />
            </section>
          ) : null}
        </>
      )}

      <Modal
        open={editing !== null}
        onClose={() => setEditing(null)}
        title={t("schedAdmin.editTitle")}
        footer={
          <>
            <button type="button" className="btn ghost" onClick={() => setEditing(null)}>
              {t("common.cancel")}
            </button>
            <button type="submit" form="slot-form" className="btn pri" disabled={busy || !plan || !editing || !validSlot(editing.start, editing.end, duration)}>
              {t("common.save")}
            </button>
          </>
        }
      >
        {editing ? (
          <form id="slot-form" className="fgrid" onSubmit={(e) => void saveEdit(e)}>
            <Field label={t("schedAdmin.day")}>
              <select className="inp" value={editing.day} onChange={(e) => setEditing({ ...editing, day: e.target.value })}>
                {DAY_OPTIONS.map((d) => (
                  <option key={d.value} value={d.value}>
                    {d.name}
                  </option>
                ))}
              </select>
            </Field>
            <Field label={t("schedAdmin.place")} optional>
              <input className="inp" value={editing.note} onChange={(e) => setEditing({ ...editing, note: e.target.value })} maxLength={120} />
            </Field>
            <Field label={t("schedAdmin.start")}>
              <TimeField value={editing.start} onChange={(v) => setEditing({ ...editing, start: v, end: duration == null ? editing.end : endForDuration(v, duration) })} required />
            </Field>
            <Field label={t("schedAdmin.end")} error={editing.end <= editing.start ? t("schedAdmin.endAfterStart") : undefined}>
              <TimeField value={editing.end} onChange={(v) => setEditing({ ...editing, end: v })} required />
            </Field>
          </form>
        ) : null}
      </Modal>
    </DashShell>
  );
}
