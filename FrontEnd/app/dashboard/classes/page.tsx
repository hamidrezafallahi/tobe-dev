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
import { classPlanPayload, requiresClassPlan } from "@lib/classPlan";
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
  programId?: number | null;
  programName?: string | null;
  plannedSessionCount?: number | null;
  sessionDurationMinutes?: number | null;
  syllabusSummary?: string | null;
  waitlistCount: number;
  pendingPaymentCount: number;
  nextSessionAtUtc?: string | null;
};
type Term = { id: number; name: string; code: string; status: string; startDate: string; endDate: string };
type Program = { id: number; name: string; isActive: boolean };
type Teacher = { id: number; fullName: string; isActive: boolean };
type Schedule = { id: number; classId: number; dayOfWeek: number | string; startTime: string; endTime: string };
type Live = { id: number; classId: number };
type Form = { id?: number; programId: string; plannedSessionCount: string; sessionDurationMinutes: string; syllabusSummary: string; title: string; level: string; termId: string; teacherUserId: string; capacity: string; deliveryMode: ClassDeliveryMode; format: ClassFormat; isActive: boolean };

/** Every class at a glance; new classes belong directly to an academic program. */
export default function DashboardClassesPage() {
  const { t, num, relDay, fmtTime, fmtSlots } = useI18n();
  const role = useAppSelector((s) => s.auth.role);
  const staff = hasStaffAccess(role);
  const classes = useApi<ClassRow[]>("Classes", { id: "classes-all" });
  const terms = useApi<Term[]>("Terms", { id: "terms" });
  const programs = useApi<Program[]>(staff ? "Programs" : null, { id: "programs" });
  const teachers = useApi<Teacher[]>(staff ? "Users?role=Teacher" : null, { id: "teachers" });
  const schedules = useApi<Schedule[]>("Schedules", { id: "schedules-all" });
  const lives = useApi<Live[]>("LiveSessions/active", { id: "lives-active" });
  const { run, busy } = useAction();
  const [q, setQ] = useState("");
  const [termId, setTermId] = useState("");
  const [band, setBand] = useState("all");
  const [programFilter, setProgramFilter] = useState("");
  useEffect(() => {
    const requested = new URLSearchParams(window.location.search).get("programId");
    if (requested && /^[1-9]\d*$/.test(requested)) setProgramFilter(requested);
  }, []);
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
    .filter((c) => !programFilter || String(c.programId) === programFilter)
    .filter((c) => band === "all" || c.level.startsWith(band))
    .filter((c) => !q.trim() || c.title.toLowerCase().includes(q.trim().toLowerCase()) || (c.programName ?? "").toLowerCase().includes(q.trim().toLowerCase()) || (c.courseName ?? "").includes(q.trim()) || (c.teacherName ?? "").includes(q.trim()));
  const term = termList.find((x) => String(x.id) === termId);
  const activePrograms = (programs.data ?? []).filter((p) => p.isActive);
  // Only active teachers can be assigned; an inactive one already on the class stays visible so editing doesn't silently drop them.
  const teacherOptions = (teachers.data ?? []).filter((x) => x.isActive || String(x.id) === form?.teacherUserId);
  const editing = all.find((c) => c.id === form?.id);
  const programLocked = Boolean(editing?.programId || editing?.courseId);
  const planRequired = form ? requiresClassPlan(form, editing?.courseId) : false;
  const programOptions = (programs.data ?? []).filter((p) => p.isActive || String(p.id) === form?.programId);
  const canCreate = activePrograms.length > 0 && !programs.error;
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
    format === editing?.format ? editing.capacity : CLASS_CAPACITY[format].max;

  async function save(e: FormEvent) {
    e.preventDefault();
    if (!form) return;
    if (!form.id && (!form.teacherUserId || !activePrograms.some((p) => String(p.id) === form.programId))) return;
    if (planRequired && (!form.plannedSessionCount || !form.sessionDurationMinutes)) return;
    const body = {
      title: form.title.trim(), level: form.level, termId: Number(form.termId),
      teacherUserId: form.teacherUserId ? Number(form.teacherUserId) : null,
      capacity: Number(form.capacity), deliveryMode: form.deliveryMode, format: form.format,
      ...classPlanPayload(form),
    };
    const r = form.id
      ? await run(`Classes/${form.id}`, "PUT", { ...body, isActive: form.isActive }, t("classesAdmin.updated"))
      : await run("Classes", "POST", body, t("classesAdmin.created"));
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
  const newForm = (): Form => ({
    programId: activePrograms.some((p) => String(p.id) === programFilter) ? programFilter : activePrograms.length === 1 ? String(activePrograms[0].id) : "",
    plannedSessionCount: "24", sessionDurationMinutes: "90", syllabusSummary: "",
    title: "", level: "B1", termId, teacherUserId: "", capacity: "10", deliveryMode: "Online", format: "Group", isActive: true,
  });

  return (
    <DashShell title={t("classesAdmin.title")}>
      <PageHead
        title={t("classesAdmin.title")}
        sub={term ? t("classesAdmin.subTerm", { term: term.name, count: inTerm.length }) : t("classesAdmin.subAll", { count: all.length })}
        actions={
          staff ? (
            <>
              <button type="button" className="btn pri" disabled={!canCreate} onClick={() => setForm(newForm())}>
                <Icon name="plus" size="s" />
                {t("classesAdmin.new")}
              </button>
            </>
          ) : undefined
        }
      />
      {staff && programs.error ? <ErrorNote text={programs.error} onRetry={() => void programs.refetch()} /> : null}
      {staff && !programs.isLoading && !programs.error && !activePrograms.length ? (
        <div className="note sm">{t("classesAdmin.noActivePrograms")} <Link href="/dashboard/programs" className="btn ghost xs">{t("classesAdmin.managePrograms")}</Link></div>
      ) : null}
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
            {staff ? (
              <label className="inpw" style={{ maxWidth: 220 }}>
                <span className="sr-only">{t("classesAdmin.program")}</span>
                <select className="inp" value={programFilter} onChange={(e) => setProgramFilter(e.target.value)}>
                  <option value="">{t("classesAdmin.allPrograms")}</option>
                  {(programs.data ?? []).map((p) => <option key={p.id} value={p.id}>{p.name}</option>)}
                  {programFilter && !(programs.data ?? []).some((p) => String(p.id) === programFilter)
                    ? <option value={programFilter}>{t("classesAdmin.programUnavailable")}</option> : null}
                </select>
              </label>
            ) : null}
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
            empty={<Empty icon="grid" title={t("classesAdmin.emptyT")} action={staff ? <button type="button" className="btn pri" disabled={!canCreate} onClick={() => setForm(newForm())}>{t("classesAdmin.new")}</button> : undefined} />}
            columns={[
              {
                header: t("classesAdmin.colClass"),
                cell: (c) => (
                  <span className="flex items-center gap-2">
                    <Lvl level={c.level} />
                    <span className="flex flex-col gap-3" style={{ gap: 0 }}>
                      <b className="sm">{c.title}</b>
                      <span className="xs mut">
                        {[c.programName ?? c.courseName ?? t("classesAdmin.noProgram"), ...classModeKeys(c).map((k) => t(k))].join(" · ")}
                        {c.isActive ? "" : t("classesAdmin.inactive")}
                      </span>
                      {c.plannedSessionCount != null && c.sessionDurationMinutes != null ? <span className="xs mut">{t("classesAdmin.planSummary", { count: c.plannedSessionCount, minutes: c.sessionDurationMinutes })}</span> : null}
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
                    {staff ? <Link className="btn ghost xs" href={`/dashboard/fees?classId=${c.id}`}>{t("fees.manageFees")}</Link> : null}
                    {staff ? <Link className="btn sec xs" href={`/dashboard/classes/${c.id}/survey`}>{t("surveys.title")}</Link> : null}
                    <Link className="btn sec xs" href={`/dashboard/classes/${c.id}/enrollments`}>
                      {t("classesAdmin.enrollments")}
                    </Link>
                    {staff ? (
                      <button type="button" className="btn ghost xs" onClick={() => setForm({ id: c.id, programId: c.programId ? String(c.programId) : "", plannedSessionCount: c.plannedSessionCount == null ? "" : String(c.plannedSessionCount), sessionDurationMinutes: c.sessionDurationMinutes == null ? "" : String(c.sessionDurationMinutes), syllabusSummary: c.syllabusSummary ?? "", title: c.title, level: c.level, termId: String(c.termId), teacherUserId: c.teacherUserId ? String(c.teacherUserId) : "", capacity: String(c.capacity), deliveryMode: c.deliveryMode, format: c.format, isActive: c.isActive })}>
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
            <Field label={t("classesAdmin.program")} optional={Boolean(form.id && !form.programId)} hint={programLocked ? t("classesAdmin.programLocked") : t("classesAdmin.programHint")}>
              <select className="inp" value={form.programId} disabled={programLocked || Boolean(programs.error)} required={!form.id}
                onChange={(e) => setForm({ ...form, programId: e.target.value })}>
                <option value="">{t("classesAdmin.pickProgram")}</option>
                {programOptions.map((p) => <option key={p.id} value={p.id}>{p.name}{p.isActive ? "" : t("classesAdmin.inactiveParen")}</option>)}
                {form.programId && !programOptions.some((p) => String(p.id) === form.programId)
                  ? <option value={form.programId}>{editing?.programName ?? t("classesAdmin.programUnavailable")}</option> : null}
              </select>
            </Field>
            {editing?.courseId ? <p className="xs mut">{t("classesAdmin.legacyLink", { name: editing.courseName ?? String(editing.courseId) })}</p> : null}
            {!form.id ? <p className="xs mut">{t("classesAdmin.transitionNote")}</p> : null}
            <Field label={t("classesAdmin.titleLabel")} hint={t("classesAdmin.titleExample")}>
              <input className="inp" value={form.title} onChange={(e) => setForm({ ...form, title: e.target.value })} maxLength={200} required />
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
                <select className="inp" value={form.level} onChange={(e) => setForm({ ...form, level: e.target.value })}>
                  {CEFR_LEVELS.map((l) => (
                    <option key={l} value={l}>
                      {l}
                    </option>
                  ))}
                </select>
              </Field>
              <Field label={t("classesAdmin.teacher")} optional={Boolean(form.id)}>
                <select className="inp" value={form.teacherUserId} onChange={(e) => setForm({ ...form, teacherUserId: e.target.value })} required={!form.id}>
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
            <div className="fgrid">
              <Field label={t("classesAdmin.plannedSessions")} optional={!planRequired}>
                <input className="inp tabular-nums" type="number" min={1} max={2147483647} step={1} value={form.plannedSessionCount}
                  onChange={(e) => setForm({ ...form, plannedSessionCount: e.target.value })} required={planRequired} />
              </Field>
              <Field label={t("classesAdmin.sessionDuration")} optional={!planRequired}>
                <input className="inp tabular-nums" type="number" min={15} max={240} step={1} value={form.sessionDurationMinutes}
                  onChange={(e) => setForm({ ...form, sessionDurationMinutes: e.target.value })} required={planRequired} />
              </Field>
            </div>
            <Field label={t("classesAdmin.syllabus")} optional>
              <textarea className="inp" rows={4} maxLength={2000} value={form.syllabusSummary}
                onChange={(e) => setForm({ ...form, syllabusSummary: e.target.value })} />
            </Field>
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
