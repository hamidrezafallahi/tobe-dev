"use client";

import { useEffect, useMemo, useState, type FormEvent } from "react";

import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import WeekGrid, { levelTone, type WeekEvent } from "@components/ui/WeekGrid";
import { Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Pill } from "@components/ui/kit";
import { Modal } from "@components/ui/overlay";
import { fa, faT, WEEKDAYS_FA } from "@lib/fa";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import { useAppSelector } from "@store/index";

type Schedule = { id: number; classId: number; dayOfWeek: number | string; startTime: string; endTime: string; roomOrOnlineNote?: string | null };
type ClassRow = { id: number; title: string; level: string; teacherUserId?: number | null; teacherName?: string | null };
type Slot = { id?: number; day: string; start: string; end: string; note: string };

const DOW: Record<string, number> = { Sunday: 0, Monday: 1, Tuesday: 2, Wednesday: 3, Thursday: 4, Friday: 5, Saturday: 6 };
const jsDay = (d: number | string) => (typeof d === "number" ? d : DOW[d] ?? Number(d));
const satIdx = (d: number | string) => (jsDay(d) + 1) % 7;
const hm = (t: string) => String(t).slice(0, 5);
const toH = (t: string) => {
  const [h, m] = hm(t).split(":").map(Number);
  return h + m / 60;
};
// Saturday-first select options with the .NET DayOfWeek value.
const DAY_OPTIONS = WEEKDAYS_FA.map((name, i) => ({ name, value: (i + 6) % 7 }));

/** Weekly slots per class, teacher conflicts, and generating real sessions for 1–12 weeks. */
export default function SchedulesPage() {
  const role = useAppSelector((s) => s.auth.role);
  const staff = hasStaffAccess(role);
  const schedules = useApi<Schedule[]>("Schedules", { id: "schedules-all" });
  const classes = useApi<ClassRow[]>(staff ? "Classes" : "Classes/mine", { id: staff ? "classes-all" : "mine" });
  const { run, busy } = useAction();
  const [classId, setClassId] = useState("");
  const [slot, setSlot] = useState<Slot>({ day: "6", start: "18:00", end: "19:30", note: "آنلاین" });
  const [editing, setEditing] = useState<Slot | null>(null);
  const [weeks, setWeeks] = useState(8);

  const classList = useMemo(() => [...(classes.data ?? [])].sort((a, b) => a.title.localeCompare(b.title)), [classes.data]);
  useEffect(() => {
    if (!classId && classList.length) setClassId(String(classList[0].id));
  }, [classList, classId]);
  const cls = classList.find((c) => String(c.id) === classId);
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

  const teacherWeek: WeekEvent[] = cls?.teacherUserId
    ? all
        .filter((s) => classOf.get(s.classId)?.teacherUserId === cls.teacherUserId)
        .map((s) => ({
          key: s.id,
          day: satIdx(s.dayOfWeek),
          start: toH(s.startTime),
          end: toH(s.endTime),
          title: classOf.get(s.classId)?.title ?? "",
          line: `${faT(hm(s.startTime))}–${faT(hm(s.endTime))}`,
          tone: String(s.classId) === classId ? "live" : levelTone(classOf.get(s.classId)?.level),
          onClick: () => setClassId(String(s.classId)),
          label: classOf.get(s.classId)?.title,
        }))
    : [];

  async function add(e: FormEvent) {
    e.preventDefault();
    if (!classId || slot.end <= slot.start) return;
    const r = await run("Schedules", "POST", { classId: Number(classId), dayOfWeek: Number(slot.day), startTime: `${slot.start}:00`, endTime: `${slot.end}:00`, roomOrOnlineNote: slot.note.trim() || null, recurringDescription: null }, "زمان هفتگی اضافه شد");
    if (r.ok) void schedules.refetch();
  }
  async function saveEdit(e: FormEvent) {
    e.preventDefault();
    if (!editing?.id || editing.end <= editing.start) return;
    const r = await run(`Schedules/${editing.id}`, "PUT", { dayOfWeek: Number(editing.day), startTime: `${editing.start}:00`, endTime: `${editing.end}:00`, roomOrOnlineNote: editing.note.trim() || null, recurringDescription: null }, "زمان به‌روز شد");
    if (r.ok) {
      setEditing(null);
      void schedules.refetch();
    }
  }
  async function remove(s: Schedule) {
    if (!window.confirm("این زمان هفتگی حذف شود؟ جلسه‌هایی که قبلاً ساخته شده‌اند باقی می‌مانند.")) return;
    const r = await run(`Schedules/${s.id}`, "DELETE", undefined, "حذف شد");
    if (r.ok) void schedules.refetch();
  }
  async function generate() {
    if (!classId) return;
    const r = await run<{ createdCount?: number }>("Occurrences/generate", "POST", { classId: Number(classId), weeksAhead: weeks });
    if (r.ok) {
      const n = Number(r.data?.createdCount ?? 0);
      window.alert(n ? `${fa(n)} جلسهٔ تازه ساخته شد.` : "جلسهٔ تازه‌ای لازم نبود؛ تقویم به‌روز است.");
    }
  }

  return (
    <DashShell title="برنامهٔ هفتگی">
      <PageHead
        title="برنامهٔ هفتگی"
        sub="زمان‌بندی هفتگی هر کلاس و ساخت جلسه‌های تقویم"
        actions={
          <label className="inpw" style={{ minWidth: 240 }}>
            <span className="sr">کلاس</span>
            <select className="inp" value={classId} onChange={(e) => setClassId(e.target.value)}>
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
        <ErrorNote onRetry={() => void schedules.refetch()} />
      ) : !cls ? (
        <Empty icon="grid" title="کلاسی برای زمان‌بندی نیست" />
      ) : (
        <>
          {conflicts.map(({ a, b }) => (
            <div key={`${a.id}-${b.id}`} className="note bad">
              <Icon name="alert" />
              <span className="sm">
                <b>تداخل:</b> {cls.teacherName} {WEEKDAYS_FA[satIdx(a.dayOfWeek)]} {faT(hm(a.startTime))} تا {faT(hm(a.endTime))} در {cls.title} و «{classOf.get(b.classId)?.title}» هم‌زمان کلاس دارد.
              </span>
            </div>
          ))}
          <div className="split t-stack" style={{ ["--aside" as string]: "360px" }}>
            <section className="card col gap-m">
              <b className="h3">جلسات هفتگی {cls.title}</b>
              <DataTable
                rows={mine}
                rowKey={(s) => s.id}
                empty={<p className="sm mut">هنوز زمانی ثبت نشده است.</p>}
                columns={[
                  { header: "روز", cell: (s) => <b>{WEEKDAYS_FA[satIdx(s.dayOfWeek)]}</b> },
                  { header: "شروع", cell: (s) => <span className="num">{faT(hm(s.startTime))}</span> },
                  { header: "پایان", cell: (s) => <span className="num">{faT(hm(s.endTime))}</span> },
                  { header: "مکان", cell: (s) => s.roomOrOnlineNote || "آنلاین" },
                  {
                    header: "",
                    end: true,
                    cell: (s) => (
                      <span className="row gap-xs" style={{ justifyContent: "flex-end" }}>
                        {conflictIds.has(s.id) ? <Pill tone="bad">تداخل</Pill> : null}
                        <button type="button" className="btn ghost xs ic" aria-label="ویرایش" onClick={() => setEditing({ id: s.id, day: String(jsDay(s.dayOfWeek)), start: hm(s.startTime), end: hm(s.endTime), note: s.roomOrOnlineNote ?? "" })}>
                          <Icon name="edit" size="s" />
                        </button>
                        <button type="button" className="btn ghost xs ic" aria-label="حذف" onClick={() => void remove(s)}>
                          <Icon name="trash" size="s" />
                        </button>
                      </span>
                    ),
                  },
                ]}
              />
              <form className="row wrap-r gap-s" style={{ alignItems: "flex-end" }} onSubmit={(e) => void add(e)}>
                <div style={{ flex: "1 1 120px" }}>
                  <Field label="روز">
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
                  <Field label="شروع">
                    <input className="inp ltr" type="time" value={slot.start} onChange={(e) => setSlot({ ...slot, start: e.target.value })} required />
                  </Field>
                </div>
                <div style={{ flex: "1 1 100px" }}>
                  <Field label="پایان">
                    <input className="inp ltr" type="time" value={slot.end} onChange={(e) => setSlot({ ...slot, end: e.target.value })} required />
                  </Field>
                </div>
                <button type="submit" className="btn soft" style={{ height: 46 }} disabled={busy || slot.end <= slot.start}>
                  <Icon name="plus" size="s" />
                  افزودن
                </button>
              </form>
            </section>
            <section className="card col gap-m">
              <b className="h3">ساخت جلسات</b>
              <span className="sm mut">از روی برنامهٔ هفتگی، جلسه‌های واقعی در تقویم ساخته می‌شود.</span>
              <div className="row gap-s">
                <button type="button" className="btn sec ic" onClick={() => setWeeks((w) => Math.max(1, w - 1))} aria-label="کمتر">
                  <Icon name="chevR" size="s" />
                </button>
                <b className="h2 num grow" style={{ textAlign: "center" }}>
                  {fa(weeks)} هفته
                </b>
                <button type="button" className="btn sec ic" onClick={() => setWeeks((w) => Math.min(12, w + 1))} aria-label="بیشتر">
                  <Icon name="chevL" size="s" />
                </button>
              </div>
              <div className="well sm">
                {mine.length ? `حداکثر ${fa(mine.length * weeks)} جلسه برای ${fa(weeks)} هفتهٔ آینده ساخته می‌شود. جلسه‌های موجود تکرار نمی‌شوند.` : "اول یک زمان هفتگی اضافه کنید."}
              </div>
              <button type="button" className="btn pri block" disabled={busy || !mine.length} onClick={() => void generate()}>
                ساخت جلسه‌ها
              </button>
            </section>
          </div>
          {teacherWeek.length ? (
            <section className="col gap-s d-only">
              <b className="h3">هفتهٔ {cls.teacherName}</b>
              <WeekGrid days={WEEKDAYS_FA.map(() => "")} events={teacherWeek} label={`برنامهٔ هفتگی ${cls.teacherName}`} />
            </section>
          ) : null}
        </>
      )}

      <Modal
        open={editing !== null}
        onClose={() => setEditing(null)}
        title="ویرایش زمان هفتگی"
        footer={
          <>
            <button type="button" className="btn ghost" onClick={() => setEditing(null)}>
              انصراف
            </button>
            <button type="submit" form="slot-form" className="btn pri" disabled={busy}>
              ذخیره
            </button>
          </>
        }
      >
        {editing ? (
          <form id="slot-form" className="fgrid" onSubmit={(e) => void saveEdit(e)}>
            <Field label="روز">
              <select className="inp" value={editing.day} onChange={(e) => setEditing({ ...editing, day: e.target.value })}>
                {DAY_OPTIONS.map((d) => (
                  <option key={d.value} value={d.value}>
                    {d.name}
                  </option>
                ))}
              </select>
            </Field>
            <Field label="مکان" optional>
              <input className="inp" value={editing.note} onChange={(e) => setEditing({ ...editing, note: e.target.value })} maxLength={120} />
            </Field>
            <Field label="شروع">
              <input className="inp ltr" type="time" value={editing.start} onChange={(e) => setEditing({ ...editing, start: e.target.value })} required />
            </Field>
            <Field label="پایان" error={editing.end <= editing.start ? "پایان باید بعد از شروع باشد" : undefined}>
              <input className="inp ltr" type="time" value={editing.end} onChange={(e) => setEditing({ ...editing, end: e.target.value })} required />
            </Field>
          </form>
        ) : null}
      </Modal>
    </DashShell>
  );
}
