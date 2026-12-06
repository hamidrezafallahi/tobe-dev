"use client";

import Link from "next/link";
import { useEffect, useMemo, useRef, useState, type FormEvent } from "react";

import { scheduleToSlots } from "@components/shell/ClassHead";
import DashShell from "@components/shell/DashShell";
import { MODE_KEY, classModeKeys } from "@components/site/levels";
import DataTable from "@components/ui/DataTable";
import { Bar, Chips, Empty, ErrorNote, Field, Icon, LoadingCards, Lvl, PageHead, Pill, SearchBox, Seg, Switch } from "@components/ui/kit";
import { Drawer } from "@components/ui/overlay";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import { CEFR_LEVELS, CLASS_CAPACITY, CLASS_DELIVERY_MODES, CLASS_FORMATS, type ClassDeliveryMode, type ClassFormat } from "@models/index";
import { useAppSelector } from "@store/index";

type ClassRow = {
  id: number;
  title: string;
  level: string;
  capacity: number;
  deliveryMode: ClassDeliveryMode;
  format: ClassFormat;
  teacherUserId?: number | null;
  teacherName?: string | null;
  isActive: boolean;
  enrollmentCount: number;
  termId: number;
  termName?: string | null;
  courseId?: number | null;
  courseName?: string | null;
  waitlistCount: number;
  pendingPaymentCount: number;
  nextSessionAtUtc?: string | null;
};
type Term = { id: number; name: string; code: string; status: string; startDate: string; endDate: string };
type Course = { id: number; name: string; levelCode: string; defaultCapacity: number; programName: string; isActive: boolean };
type Teacher = { id: number; fullName: string; isActive: boolean };
type Schedule = { id: number; classId: number; dayOfWeek: number | string; startTime: string; endTime: string };
type Live = { id: number; classId: number };
type Form = { id?: number; source: "course" | "blank"; courseId: string; title: string; level: string; termId: string; teacherUserId: string; capacity: string; deliveryMode: ClassDeliveryMode; format: ClassFormat; isActive: boolean };

/** Every class at a glance: fill, waitlist, next session — and create from a catalog course. */
export default function DashboardClassesPage() {
  const { t, num, relDay, fmtTime, fmtSlots } = useI18n();
  const role = useAppSelector((s) => s.auth.role);
  const staff = hasStaffAccess(role);
  const classes = useApi<ClassRow[]>("Classes", { id: "classes-all" });
  const terms = useApi<Term[]>("Terms", { id: "terms" });
  const courses = useApi<Course[]>(staff ? "Courses" : null, { id: "courses" });
  const teachers = useApi<Teacher[]>(staff ? "Users?role=Teacher" : null, { id: "teachers" });
  const schedules = useApi<Schedule[]>("Schedules", { id: "schedules-all" });
  const lives = useApi<Live[]>("LiveSessions/active", { id: "lives-active" });
  const { run, busy } = useAction();
  const [q, setQ] = useState("");
  const [termId, setTermId] = useState("");
  const [band, setBand] = useState("all");
  const [form, setForm] = useState<Form | null>(null);

  const termList = useMemo(() => [...(terms.data ?? [])].sort((a, b) => b.startDate.localeCompare(a.startDate)), [terms.data]);
  // Default to the open term once; afterwards "" is a real choice ("all terms"), not "unset".
  const termDefaulted = useRef(false);
  useEffect(() => {
    if (termDefaulted.current || !termList.length) return;
    termDefaulted.current = true;
    setTermId(String((termList.find((x) => x.status === "Open") ?? termList[0]).id));
  }, [termList]);
  const slotsOf = useMemo(() => {
    const m = new Map<number, Schedule[]>();
    for (const s of schedules.data ?? []) m.set(s.classId, [...(m.get(s.classId) ?? []), s]);
    return m;
  }, [schedules.data]);
  const liveOf = new Map((lives.data ?? []).map((l) => [l.classId, l.id]));
  const all = classes.data ?? [];
  const inTerm = all.filter((c) => !termId || String(c.termId) === termId);
  const rows = inTerm
    .filter((c) => band === "all" || c.level.startsWith(band))
    .filter((c) => !q.trim() || c.title.toLowerCase().includes(q.trim().toLowerCase()) || (c.courseName ?? "").includes(q.trim()) || (c.teacherName ?? "").includes(q.trim()));
  const term = termList.find((x) => String(x.id) === termId);
  const course = (courses.data ?? []).find((c) => String(c.id) === form?.courseId);
  // Only active teachers can be assigned; an inactive one already on the class stays visible so editing doesn't silently drop them.
  const teacherOptions = (teachers.data ?? []).filter((x) => x.isActive || String(x.id) === form?.teacherUserId);
  const editing = all.find((c) => c.id === form?.id);
  const seats = CLASS_CAPACITY[form?.format ?? "Group"];
  // The API refuses to drop a class's capacity below the students already in it.
  const overbooked = editing != null && Number(form?.capacity) < Math.min(editing.capacity, editing.enrollmentCount);
  const capacityHint =
    form?.format === "Private"
      ? t("classesAdmin.capacityPrivate")
      : form?.format === "SemiPrivate"
        ? t("classesAdmin.capacitySemi")
        : form?.deliveryMode === "InPerson"
          ? t("classesAdmin.capacityInPerson")
          : t("classesAdmin.capacityHint");
  /** Seats to suggest when the format changes: what the class already had, the course's default, or the format's most. */
  const seatsFor = (format: ClassFormat) =>
    format === editing?.format ? editing.capacity : format === "Group" ? course?.defaultCapacity ?? CLASS_CAPACITY.Group.max : CLASS_CAPACITY[format].max;

  async function save(e: FormEvent) {
    e.preventDefault();
    if (!form) return;
    if (!form.teacherUserId) return;
    const teacher = Number(form.teacherUserId);
    const how = { deliveryMode: form.deliveryMode, format: form.format };
    const r = form.id
      ? await run(`Classes/${form.id}`, "PUT", { title: form.title.trim(), level: form.level, termId: Number(form.termId), teacherUserId: teacher, capacity: Number(form.capacity), isActive: form.isActive, ...how }, t("classesAdmin.updated"))
      : form.source === "course" && course
        ? await run(`Courses/${course.id}/classes`, "POST", { termId: Number(form.termId), teacherUserId: teacher, title: form.title.trim() || null, capacity: Number(form.capacity) || course.defaultCapacity, ...how }, t("classesAdmin.fromCourse"))
        : await run("Classes", "POST", { title: form.title.trim(), level: form.level, termId: Number(form.termId), teacherUserId: teacher, capacity: Number(form.capacity) || 10, ...how }, t("classesAdmin.created"));
    if (r.ok) {
      setForm(null);
      void classes.refetch();
    }
  }
  async function remove() {
    if (!form?.id || !window.confirm(t("classesAdmin.confirmDelete", { title: form.title }))) return;
    const r = await run(`Classes/${form.id}`, "DELETE", undefined, t("classesAdmin.deleted"));
    if (r.ok) {
      setForm(null);
      void classes.refetch();
    }
  }
  const newForm = (source: Form["source"]): Form => ({ source, courseId: "", title: "", level: "B1", termId, teacherUserId: "", capacity: "10", deliveryMode: "Online", format: "Group", isActive: true });

  return (
    <DashShell title={t("classesAdmin.title")}>
      <PageHead
        title={t("classesAdmin.title")}
        sub={term ? t("classesAdmin.subTerm", { term: term.name, count: inTerm.length }) : t("classesAdmin.subAll", { count: all.length })}
        actions={
          staff ? (
            <>
              <button type="button" className="btn sec" onClick={() => setForm(newForm("course"))}>
                <Icon name="layers" size="s" />
                {t("classesAdmin.byCourse")}
              </button>
              <button type="button" className="btn pri" onClick={() => setForm(newForm("blank"))}>
                <Icon name="plus" size="s" />
                {t("classesAdmin.new")}
              </button>
            </>
          ) : undefined
        }
      />
      {classes.isLoading ? (
        <LoadingCards n={3} />
      ) : classes.error ? (
        <ErrorNote text={classes.error} onRetry={() => void classes.refetch()} />
      ) : (
        <>
          <div className="toolbar">
            <SearchBox value={q} onChange={setQ} placeholder={t("classesAdmin.search")} className="search" />
            <label className="inpw" style={{ maxWidth: 220 }}>
              <span className="sr-only">{t("classesAdmin.term")}</span>
              <select className="inp" value={termId} onChange={(e) => setTermId(e.target.value)}>
                <option value="">{t("classesAdmin.allTerms")}</option>
                {termList.map((x) => (
                  <option key={x.id} value={x.id}>
                    {x.name}
                  </option>
                ))}
              </select>
            </label>
            <Chips<string>
              items={[
                { value: "all", label: t("classesAdmin.all") },
                { value: "A", label: "A" },
                { value: "B", label: "B" },
                { value: "C", label: "C" },
              ]}
              value={band}
              onChange={setBand}
              scroll
              label={t("classesAdmin.level")}
            />
          </div>
          <DataTable
            rows={rows}
            rowKey={(c) => c.id}
            empty={<Empty icon="grid" title={t("classesAdmin.emptyT")} action={staff ? <button type="button" className="btn pri" onClick={() => setForm(newForm("course"))}>{t("classesAdmin.new")}</button> : undefined} />}
            columns={[
              {
                header: t("classesAdmin.colClass"),
                cell: (c) => (
                  <span className="flex items-center gap-2">
                    <Lvl level={c.level} />
                    <span className="flex flex-col gap-3" style={{ gap: 0 }}>
                      <b className="sm">{c.title}</b>
                      <span className="xs mut">
                        {[c.courseName ?? t("classesAdmin.noCourse"), ...classModeKeys(c).map((k) => t(k))].join(" · ")}
                        {c.isActive ? "" : t("classesAdmin.inactive")}
                      </span>
                    </span>
                  </span>
                ),
              },
              { header: t("classesAdmin.colTeacher"), cell: (c) => c.teacherName ?? <span className="xs mut">{t("classesAdmin.unset")}</span> },
              { header: t("classesAdmin.colTime"), hideOnCard: true, cell: (c) => <span className="xs">{fmtSlots(scheduleToSlots(slotsOf.get(c.id))) || "—"}</span> },
              {
                header: t("classesAdmin.colCapacity"),
                cell: (c) => {
                  const fill = Math.round((c.enrollmentCount / Math.max(1, c.capacity)) * 100);
                  return (
                    <span className="flex items-center gap-2" style={{ minWidth: 110 }}>
                      <Bar value={fill} tone={fill < 50 ? "bad" : fill >= 85 ? "warn" : ""} small />
                      <span className="xs tabular-nums">
                        {num(c.enrollmentCount)}/{num(c.capacity)}
                      </span>
                    </span>
                  );
                },
              },
              {
                header: t("classesAdmin.colWaitlist"),
                cell: (c) => (
                  <span className="flex items-center gap-1 flex-wrap">
                    {c.waitlistCount ? <Pill tone="navy">{t("classesAdmin.people", { count: c.waitlistCount })}</Pill> : <span className="xs mut">—</span>}
                    {c.pendingPaymentCount ? <Pill tone="warn">{t("classesAdmin.unpaid", { count: c.pendingPaymentCount })}</Pill> : null}
                  </span>
                ),
              },
              {
                header: t("classesAdmin.colNext"),
                cell: (c) =>
                  liveOf.get(c.id) ? (
                    <Link className="pill live" href={`/classroom/${liveOf.get(c.id)}`}>
                      <span className="dot" />
                      {t("classesAdmin.live")}
                    </Link>
                  ) : c.nextSessionAtUtc ? (
                    <span className="xs">
                      {relDay(c.nextSessionAtUtc)} {fmtTime(c.nextSessionAtUtc)}
                    </span>
                  ) : (
                    <span className="xs mut">—</span>
                  ),
              },
              {
                header: "",
                end: true,
                cell: (c) => (
                  <span className="flex flex-wrap justify-end gap-1">
                    {staff ? <Link className="btn sec xs" href={`/dashboard/classes/${c.id}/survey`}>{t("surveys.title")}</Link> : null}
                    <Link className="btn sec xs" href={`/dashboard/classes/${c.id}/enrollments`}>
                      {t("classesAdmin.enrollments")}
                    </Link>
                    {staff ? (
                      <button type="button" className="btn ghost xs" onClick={() => setForm({ id: c.id, source: "blank", courseId: c.courseId ? String(c.courseId) : "", title: c.title, level: c.level, termId: String(c.termId), teacherUserId: c.teacherUserId ? String(c.teacherUserId) : "", capacity: String(c.capacity), deliveryMode: c.deliveryMode, format: c.format, isActive: c.isActive })}>
                        {t("classesAdmin.edit")}
                      </button>
                    ) : null}
                  </span>
                ),
              },
            ]}
          />
        </>
      )}

      <Drawer
        open={form !== null}
        onClose={() => setForm(null)}
        title={form?.id ? t("classesAdmin.editTitle") : t("classesAdmin.new")}
        footer={
          <>
            {form?.id ? (
              <button type="button" className="btn bad-o" disabled={busy} onClick={() => void remove()}>
                {t("common.delete")}
              </button>
            ) : null}
            <button type="submit" form="class-form" className="btn pri min-w-0 flex-1" disabled={busy || overbooked}>
              {form?.id ? t("common.save") : t("classesAdmin.createClass")}
            </button>
          </>
        }
      >
        {form ? (
          <form id="class-form" className="flex flex-col gap-4" onSubmit={(e) => void save(e)}>
            {!form.id ? (
              <Seg<Form["source"]>
                items={[
                  { value: "course", label: t("classesAdmin.byCourse") },
                  { value: "blank", label: t("classesAdmin.free") },
                ]}
                value={form.source}
                onChange={(v) => setForm({ ...form, source: v })}
                label={t("classesAdmin.source")}
                stretch
              />
            ) : null}
            {form.source === "course" && !form.id ? (
              <Field label={t("classesAdmin.course")} hint={t("classesAdmin.courseHint")}>
                <select
                  className="inp"
                  value={form.courseId}
                  onChange={(e) => {
                    const c = (courses.data ?? []).find((x) => String(x.id) === e.target.value);
                    setForm({ ...form, courseId: e.target.value, level: c?.levelCode ?? form.level, capacity: form.format === "Group" ? String(c?.defaultCapacity ?? form.capacity) : form.capacity });
                  }}
                  required
                >
                  <option value="">{t("classesAdmin.pickCourse")}</option>
                  {(courses.data ?? [])
                    .filter((c) => c.isActive)
                    .map((c) => (
                      <option key={c.id} value={c.id}>
                        {c.name} · {c.levelCode} · {c.programName}
                      </option>
                    ))}
                </select>
              </Field>
            ) : null}
            <Field label={t("classesAdmin.titleLabel")} optional={form.source === "course" && !form.id} hint={form.source === "course" && !form.id ? t("classesAdmin.titleAuto") : t("classesAdmin.titleExample")}>
              <input className="inp" value={form.title} onChange={(e) => setForm({ ...form, title: e.target.value })} maxLength={150} required={!(form.source === "course" && !form.id)} />
            </Field>
            <div className="flex flex-col gap-2">
              <span className="lbl">{t("classesAdmin.delivery")}</span>
              <Seg<ClassDeliveryMode>
                items={CLASS_DELIVERY_MODES.map((m) => ({ value: m, label: t(MODE_KEY[m]) }))}
                value={form.deliveryMode}
                onChange={(v) => setForm({ ...form, deliveryMode: v })}
                label={t("classesAdmin.delivery")}
                stretch
              />
            </div>
            <div className="flex flex-col gap-2">
              <span className="lbl">{t("classesAdmin.format")}</span>
              <Seg<ClassFormat>
                items={CLASS_FORMATS.map((f) => ({ value: f, label: t(MODE_KEY[f]) }))}
                value={form.format}
                onChange={(v) => setForm({ ...form, format: v, capacity: String(seatsFor(v)) })}
                label={t("classesAdmin.format")}
                stretch
              />
            </div>
            <div className="fgrid">
              <Field label={t("classesAdmin.term")}>
                <select className="inp" value={form.termId} onChange={(e) => setForm({ ...form, termId: e.target.value })} required>
                  <option value="">{t("classesAdmin.pickTerm")}</option>
                  {termList.map((x) => (
                    <option key={x.id} value={x.id}>
                      {x.name}
                    </option>
                  ))}
                </select>
              </Field>
              <Field label={t("classesAdmin.level")}>
                <select className="inp" value={form.level} onChange={(e) => setForm({ ...form, level: e.target.value })} disabled={form.source === "course" && !form.id}>
                  {CEFR_LEVELS.map((l) => (
                    <option key={l} value={l}>
                      {l}
                    </option>
                  ))}
                </select>
              </Field>
              <Field label={t("classesAdmin.teacher")}>
                <select className="inp" value={form.teacherUserId} onChange={(e) => setForm({ ...form, teacherUserId: e.target.value })} required>
                  <option value="">{t("classesAdmin.pickTeacher")}</option>
                  {teacherOptions.map((x) => (
                    <option key={x.id} value={x.id}>
                      {x.fullName}
                      {x.isActive ? "" : t("classesAdmin.inactiveParen")}
                    </option>
                  ))}
                </select>
              </Field>
              <Field label={t("classesAdmin.capacity")} hint={capacityHint} error={overbooked ? t("classesAdmin.overbooked", { count: editing?.enrollmentCount ?? 0 }) : undefined}>
                <input className="inp tabular-nums" type="number" min={seats.min} max={seats.max} value={form.capacity} onChange={(e) => setForm({ ...form, capacity: e.target.value })} disabled={seats.min === seats.max} required />
              </Field>
            </div>
            {form.id ? (
              <div className="flex items-center gap-3 justify-between sm m6">
                <span>{t("classesAdmin.isActive")}</span>
                <Switch on={form.isActive} onChange={(v) => setForm({ ...form, isActive: v })} label={t("classesAdmin.activeSwitch")} />
              </div>
            ) : null}
            <p className="xs mut">{t(form.deliveryMode === "InPerson" ? "classesAdmin.afterCreateInPerson" : "classesAdmin.afterCreate")}</p>
          </form>
        ) : null}
      </Drawer>
    </DashShell>
  );
}
