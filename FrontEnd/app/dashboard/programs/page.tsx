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
import { type CoursePublicProfileAdmin } from "@models/index";

type Program = { id: number; name: string; code: string; description?: string | null; isActive: boolean; courseCount: number };
type Course = { id: number; programId: number; programName: string; programCode: string; name: string; levelCode: string; defaultCapacity: number; defaultSessionCount?: number | null; defaultDurationMinutes: number; syllabusSummary?: string | null; isActive: boolean };
type ProgramClass = { id: number; programId?: number | null; title: string; level: string; plannedSessionCount?: number | null; sessionDurationMinutes?: number | null };
type ProgramForm = { id?: number; name: string; code: string; description: string; isActive: boolean };

/** Academic programs and their direct classes; legacy course data remains separately accessible during cutover. */
export default function ProgramsPage() {
  const { t, num } = useI18n();
  const programs = useApi<Program[]>("Programs", { id: "programs" });
  const courses = useApi<Course[]>("Courses", { id: "courses" });
  const classes = useApi<ProgramClass[]>("Classes", { id: "classes-all" });
  const pages = useApi<CoursePublicProfileAdmin[]>("PublicCourses/admin", { id: "course-pages-admin" });
  const { run, busy } = useAction();
  const [pf, setPf] = useState<ProgramForm | null>(null);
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
  async function removeProgram() {
    if (!pf?.id || !window.confirm(t("programs.confirmProg", { name: pf.name }))) return;
    const r = await run(`Programs/${pf.id}`, "DELETE", undefined, t("programs.progDeleted"));
    if (r.ok) {
      setPf(null);
      refresh();
    }
  }
  const list = programs.data ?? [];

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

    </DashShell>
  );
}
