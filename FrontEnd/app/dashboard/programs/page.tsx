"use client";

import Link from "next/link";
import { useState, type FormEvent } from "react";

import DashShell from "@components/shell/DashShell";
import ResponsiveList from "@components/ui/ResponsiveList";
import DataTable from "@components/ui/DataTable";
import { Empty, ErrorNote, Field, Icon, LoadingCards, Lvl, PageHead, Pill, Switch } from "@components/ui/kit";
import { Drawer } from "@components/ui/overlay";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import { CEFR_LEVELS, type CoursePublicProfileAdmin } from "@models/index";

type Program = { id: number; name: string; code: string; description?: string | null; isActive: boolean; courseCount: number };
type Course = { id: number; programId: number; programName: string; programCode: string; name: string; levelCode: string; defaultCapacity: number; defaultSessionCount?: number | null; defaultDurationMinutes: number; syllabusSummary?: string | null; isActive: boolean };
type ProgramClass = { id: number; programId?: number | null; title: string; level: string; plannedSessionCount?: number | null; sessionDurationMinutes?: number | null };
type ProgramForm = { id?: number; name: string; code: string; description: string; isActive: boolean };
type CourseForm = { id?: number; programId: string; name: string; levelCode: string; capacity: string; sessions: string; minutes: string; syllabus: string; isActive: boolean };

/** Academic programs and their direct classes; legacy course data remains separately accessible during cutover. */
export default function ProgramsPage() {
  const { t, num } = useI18n();
  const programs = useApi<Program[]>("Programs", { id: "programs" });
  const courses = useApi<Course[]>("Courses", { id: "courses" });
  const classes = useApi<ProgramClass[]>("Classes", { id: "classes-all" });
  const pages = useApi<CoursePublicProfileAdmin[]>("PublicCourses/admin", { id: "course-pages-admin" });
  const { run, busy } = useAction();
  const [pf, setPf] = useState<ProgramForm | null>(null);
  const [cf, setCf] = useState<CourseForm | null>(null);
  const pageOf = new Map((pages.data ?? []).map((p) => [p.courseId, p]));

  const refresh = () => {
    void programs.refetch();
    void courses.refetch();
    void classes.refetch();
    void pages.refetch();
  };
  async function saveProgram(e: FormEvent) {
    e.preventDefault();
    if (!pf) return;
    const body = { name: pf.name.trim(), code: pf.code.trim(), description: pf.description.trim() || null, ...(pf.id ? { isActive: pf.isActive } : {}) };
    const r = pf.id ? await run(`Programs/${pf.id}`, "PUT", body, t("programs.progUpdated")) : await run("Programs", "POST", body, t("programs.progCreated"));
    if (r.ok) {
      setPf(null);
      refresh();
    }
  }
  async function saveCourse(e: FormEvent) {
    e.preventDefault();
    if (!cf) return;
    const base = {
      name: cf.name.trim(),
      levelCode: cf.levelCode,
      defaultCapacity: Number(cf.capacity) || 10,
      defaultSessionCount: cf.sessions ? Number(cf.sessions) : null,
      defaultDurationMinutes: Number(cf.minutes) || 90,
      syllabusSummary: cf.syllabus.trim() || null,
    };
    const r = cf.id ? await run(`Courses/${cf.id}`, "PUT", { ...base, isActive: cf.isActive }, t("programs.courseUpdated")) : await run("Courses", "POST", { ...base, programId: Number(cf.programId) }, t("programs.courseCreated"));
    if (r.ok) {
      setCf(null);
      refresh();
    }
  }
  async function removeProgram() {
    if (!pf?.id || !window.confirm(t("programs.confirmProg", { name: pf.name }))) return;
    const r = await run(`Programs/${pf.id}`, "DELETE", undefined, t("programs.progDeleted"));
    if (r.ok) {
      setPf(null);
      refresh();
    }
  }
  async function removeCourse() {
    if (!cf?.id || !window.confirm(t("programs.confirmCourse", { name: cf.name }))) return;
    const r = await run(`Courses/${cf.id}`, "DELETE", undefined, t("programs.courseDeleted"));
    if (r.ok) {
      setCf(null);
      refresh();
    }
  }

  const list = programs.data ?? [];
  const blankCourse = (programId?: number): CourseForm => ({ programId: String(programId ?? list[0]?.id ?? ""), name: "", levelCode: "B1", capacity: "10", sessions: "24", minutes: "90", syllabus: "", isActive: true });

  return (
    <DashShell title={t("programs.shellTitle")}>
      <PageHead
        title={t("programs.title")}
        sub={t("programs.sub")}
        actions={
          <>
            <button type="button" className="btn pri" onClick={() => setPf({ name: "", code: "", description: "", isActive: true })}>
              <Icon name="plus" size="s" />
              {t("programs.newProgram")}
            </button>
            <Link href="/dashboard/classes" className="btn sec">{t("programs.manageClasses")}</Link>
          </>
        }
      />
      {programs.isLoading || classes.isLoading ? (
        <LoadingCards n={3} />
      ) : programs.error ? (
        <ErrorNote text={programs.error} onRetry={refresh} />
      ) : classes.error ? (
        <ErrorNote text={classes.error} onRetry={refresh} />
      ) : list.length === 0 ? (
        <Empty icon="layers" title={t("programs.emptyT")} text={t("programs.emptyS")} />
      ) : (
        <ResponsiveList>{list.map((p) => {
          const rows = (courses.data ?? []).filter((c) => c.programId === p.id);
          const directClasses = (classes.data ?? []).filter((c) => c.programId === p.id);
          return (
            <section key={p.id} className="flex flex-col gap-2">
              <div className="flex items-center gap-2 flex-wrap">
                <b className="h3">{p.name}</b>
                <span className="xs mut ltr">{p.code}</span>
                {p.isActive ? null : <Pill tone="out">{t("programs.inactive")}</Pill>}
                <button type="button" className="btn ghost xs" onClick={() => setPf({ id: p.id, name: p.name, code: p.code, description: p.description ?? "", isActive: p.isActive })}>
                  {t("programs.edit")}
                </button>
                <span className="ms-auto xs mut">{t("programs.classCount", { count: directClasses.length })}</span>
                <Link className="btn sec xs" href={`/dashboard/classes?programId=${p.id}`}>{t("programs.manageClasses")}</Link>
                <Link className="btn ghost xs" href={`/dashboard/fees?programId=${p.id}`}>{t("fees.manageFees")}</Link>
                <Link className="btn sec xs" href={`/dashboard/program-pages?program=${p.id}`}>{t("programPublic.edit")}</Link>
              </div>
              {p.description ? <p className="sm mut">{p.description}</p> : null}
              <DataTable
                rows={directClasses}
                rowKey={(c) => c.id}
                empty={<div className="card s sm mut">{t("programs.noClasses")}</div>}
                columns={[
                  { header: t("classesAdmin.colClass"), cell: (c) => <b className="sm">{c.title}</b> },
                  { header: t("programs.colLevel"), cell: (c) => <Lvl level={c.level} /> },
                  { header: t("programs.colSessions"), end: true, cell: (c) => c.plannedSessionCount == null ? "—" : num(c.plannedSessionCount) },
                  { header: t("programs.colLength"), end: true, cell: (c) => c.sessionDurationMinutes == null ? "—" : t("programs.minutes", { count: c.sessionDurationMinutes }) },
                ]}
              />
              <details className="card s">
                <summary className="sm">{t("programs.legacyCourses")} · {t("programs.courseCount", { count: rows.length })}</summary>
                <div className="flex flex-col gap-2 mt-3">
                  <p className="xs mut">{t("programs.legacyNote")}</p>
                  {courses.error ? <ErrorNote text={courses.error} onRetry={refresh} /> : courses.isLoading ? <LoadingCards n={1} /> : null}
                  {pages.error ? <ErrorNote text={pages.error} onRetry={refresh} /> : null}
                  <button type="button" className="btn ghost xs" disabled={!p.isActive || Boolean(courses.error)} onClick={() => setCf(blankCourse(p.id))}>
                    <Icon name="plus" size="s" />{t("programs.newCourse")}
                  </button>
              <DataTable
                rows={rows}
                rowKey={(c) => c.id}
                empty={<div className="card s sm mut">{t("programs.noCourses")}</div>}
                columns={[
                  {
                    header: t("programs.colCourse"),
                    cell: (c) => (
                      <span className="flex flex-col gap-3" style={{ gap: 0 }}>
                        <b className="sm">{c.name}</b>
                        {c.isActive ? null : <span className="xs mut">{t("programs.inactive")}</span>}
                      </span>
                    ),
                  },
                  { header: t("programs.colLevel"), cell: (c) => <Lvl level={c.levelCode} /> },
                  { header: t("programs.colCapacity"), end: true, cell: (c) => <span className="tabular-nums">{num(c.defaultCapacity)}</span> },
                  { header: t("programs.colSessions"), end: true, cell: (c) => <span className="tabular-nums">{c.defaultSessionCount ? num(c.defaultSessionCount) : "—"}</span> },
                  { header: t("programs.colLength"), end: true, cell: (c) => <span className="tabular-nums">{t("programs.minutes", { count: c.defaultDurationMinutes })}</span> },
                  {
                    header: t("programs.colPage"),
                    cell: (c) => {
                      const pg = pageOf.get(c.id);
                      return pg?.isPublished ? <Pill tone="ok">{t("programs.published")}</Pill> : pg?.hasProfile ? <Pill>{t("programs.draft")}</Pill> : <Pill tone="out">{t("programs.none")}</Pill>;
                    },
                  },
                  {
                    header: "",
                    end: true,
                    cell: (c) => (
                      <span className="flex items-center gap-1" style={{ justifyContent: "flex-end" }}>
                        <Link className="btn ghost xs" href={`/dashboard/course-pages?course=${c.id}`}>
                          {t("programs.page")}
                        </Link>
                        <button
                          type="button"
                          className="btn ghost xs"
                          onClick={() => setCf({ id: c.id, programId: String(c.programId), name: c.name, levelCode: c.levelCode, capacity: String(c.defaultCapacity), sessions: c.defaultSessionCount ? String(c.defaultSessionCount) : "", minutes: String(c.defaultDurationMinutes), syllabus: c.syllabusSummary ?? "", isActive: c.isActive })}
                        >
                          {t("programs.edit")}
                        </button>
                      </span>
                    ),
                  },
                ]}
              />
                </div>
              </details>
            </section>
          );
        })}</ResponsiveList>
      )}

      <Drawer
        open={pf !== null}
        onClose={() => setPf(null)}
        title={pf?.id ? t("programs.editProgram") : t("programs.newProgram")}
        footer={
          <>
            {pf?.id ? (
              <button type="button" className="btn bad-o" disabled={busy} onClick={() => void removeProgram()}>
                {t("common.delete")}
              </button>
            ) : null}
            <button type="submit" form="program-form" className="btn pri min-w-0 flex-1" disabled={busy}>
              {t("common.save")}
            </button>
          </>
        }
      >
        {pf ? (
          <form id="program-form" className="flex flex-col gap-4" onSubmit={(e) => void saveProgram(e)}>
            <div className="fgrid">
              <Field label={t("programs.name")}>
                <input className="inp" value={pf.name} onChange={(e) => setPf({ ...pf, name: e.target.value })} maxLength={120} required />
              </Field>
              <Field label={t("programs.code")}>
                <input className="inp ltr" value={pf.code} onChange={(e) => setPf({ ...pf, code: e.target.value.toUpperCase() })} placeholder="EN-GEN" maxLength={30} required />
              </Field>
            </div>
            <Field label={t("programs.description")} optional>
              <textarea className="inp" rows={3} value={pf.description} onChange={(e) => setPf({ ...pf, description: e.target.value })} maxLength={1000} />
            </Field>
            {pf.id ? (
              <div className="flex items-center gap-3 justify-between sm m6">
                <span>{t("programs.active")}</span>
                <Switch on={pf.isActive} onChange={(v) => setPf({ ...pf, isActive: v })} label={t("programs.programActive")} />
              </div>
            ) : null}
          </form>
        ) : null}
      </Drawer>

      <Drawer
        open={cf !== null}
        onClose={() => setCf(null)}
        title={cf?.id ? t("programs.editCourse") : t("programs.newCourse")}
        footer={
          <>
            {cf?.id ? (
              <button type="button" className="btn bad-o" disabled={busy} onClick={() => void removeCourse()}>
                {t("common.delete")}
              </button>
            ) : null}
            <button type="submit" form="course-form" className="btn pri min-w-0 flex-1" disabled={busy}>
              {t("common.save")}
            </button>
          </>
        }
      >
        {cf ? (
          <form id="course-form" className="flex flex-col gap-4" onSubmit={(e) => void saveCourse(e)}>
            {!cf.id ? (
              <Field label={t("programs.program")}>
                <select className="inp" value={cf.programId} onChange={(e) => setCf({ ...cf, programId: e.target.value })} required>
                  {list.map((p) => (
                    <option key={p.id} value={p.id}>
                      {p.name}
                    </option>
                  ))}
                </select>
              </Field>
            ) : null}
            <Field label={t("programs.courseName")}>
              <input className="inp" value={cf.name} onChange={(e) => setCf({ ...cf, name: e.target.value })} placeholder={t("programs.courseNamePlaceholder")} maxLength={150} required />
            </Field>
            <div className="fgrid">
              <Field label={t("programs.colLevel")}>
                <select className="inp" value={cf.levelCode} onChange={(e) => setCf({ ...cf, levelCode: e.target.value })}>
                  {CEFR_LEVELS.map((l) => (
                    <option key={l} value={l}>
                      {l}
                    </option>
                  ))}
                </select>
              </Field>
              <Field label={t("programs.colCapacity")} hint={t("programs.capacityHint")}>
                <input className="inp tabular-nums" type="number" min={1} max={10} value={cf.capacity} onChange={(e) => setCf({ ...cf, capacity: e.target.value })} required />
              </Field>
              <Field label={t("programs.sessions")} optional>
                <input className="inp tabular-nums" type="number" min={1} max={200} value={cf.sessions} onChange={(e) => setCf({ ...cf, sessions: e.target.value })} />
              </Field>
              <Field label={t("programs.length")} hint={t("programs.lengthHint")}>
                <input className="inp tabular-nums" type="number" min={15} max={240} step={5} value={cf.minutes} onChange={(e) => setCf({ ...cf, minutes: e.target.value })} required />
              </Field>
            </div>
            <Field label={t("programs.syllabus")} optional>
              <textarea className="inp" rows={4} value={cf.syllabus} onChange={(e) => setCf({ ...cf, syllabus: e.target.value })} maxLength={4000} />
            </Field>
            {cf.id ? (
              <div className="flex items-center gap-3 justify-between sm m6">
                <span>{t("programs.activeCourse")}</span>
                <Switch on={cf.isActive} onChange={(v) => setCf({ ...cf, isActive: v })} label={t("programs.courseActive")} />
              </div>
            ) : null}
          </form>
        ) : null}
      </Drawer>
    </DashShell>
  );
}
