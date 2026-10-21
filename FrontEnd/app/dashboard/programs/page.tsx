"use client";

import Link from "next/link";
import { useState, type FormEvent } from "react";

import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Empty, ErrorNote, Field, Icon, LoadingCards, Lvl, PageHead, Pill, Switch } from "@components/ui/kit";
import { Drawer } from "@components/ui/overlay";
import { fa } from "@lib/fa";
import { useAction, useApi } from "@lib/useApi";
import { CEFR_LEVELS, type CoursePublicProfileAdmin } from "@models/index";

type Program = { id: number; name: string; code: string; description?: string | null; isActive: boolean; courseCount: number };
type Course = { id: number; programId: number; programName: string; programCode: string; name: string; levelCode: string; defaultCapacity: number; defaultSessionCount?: number | null; defaultDurationMinutes: number; syllabusSummary?: string | null; isActive: boolean };
type ProgramForm = { id?: number; name: string; code: string; description: string; isActive: boolean };
type CourseForm = { id?: number; programId: string; name: string; levelCode: string; capacity: string; sessions: string; minutes: string; syllabus: string; isActive: boolean };

/** Programs and their courses (level, default capacity, sessions, length) with public page status. */
export default function ProgramsPage() {
  const programs = useApi<Program[]>("Programs", { id: "programs" });
  const courses = useApi<Course[]>("Courses", { id: "courses" });
  const pages = useApi<CoursePublicProfileAdmin[]>("PublicCourses/admin", { id: "course-pages-admin" });
  const { run, busy } = useAction();
  const [pf, setPf] = useState<ProgramForm | null>(null);
  const [cf, setCf] = useState<CourseForm | null>(null);
  const pageOf = new Map((pages.data ?? []).map((p) => [p.courseId, p]));

  const refresh = () => {
    void programs.refetch();
    void courses.refetch();
  };
  async function saveProgram(e: FormEvent) {
    e.preventDefault();
    if (!pf) return;
    const body = { name: pf.name.trim(), code: pf.code.trim(), description: pf.description.trim() || null, ...(pf.id ? { isActive: pf.isActive } : {}) };
    const r = pf.id ? await run(`Programs/${pf.id}`, "PUT", body, "برنامه به‌روز شد") : await run("Programs", "POST", body, "برنامه ساخته شد");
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
    const r = cf.id ? await run(`Courses/${cf.id}`, "PUT", { ...base, isActive: cf.isActive }, "دوره به‌روز شد") : await run("Courses", "POST", { ...base, programId: Number(cf.programId) }, "دوره ساخته شد");
    if (r.ok) {
      setCf(null);
      refresh();
    }
  }
  async function removeProgram() {
    if (!pf?.id || !window.confirm(`برنامهٔ «${pf.name}» حذف شود؟ فقط برنامهٔ بدون دوره حذف می‌شود.`)) return;
    const r = await run(`Programs/${pf.id}`, "DELETE", undefined, "برنامه حذف شد");
    if (r.ok) {
      setPf(null);
      refresh();
    }
  }
  async function removeCourse() {
    if (!cf?.id || !window.confirm(`دورهٔ «${cf.name}» حذف شود؟ دوره‌ای که کلاس دارد حذف نمی‌شود؛ آن را غیرفعال کنید.`)) return;
    const r = await run(`Courses/${cf.id}`, "DELETE", undefined, "دوره حذف شد");
    if (r.ok) {
      setCf(null);
      refresh();
    }
  }

  const list = programs.data ?? [];
  const blankCourse = (programId?: number): CourseForm => ({ programId: String(programId ?? list[0]?.id ?? ""), name: "", levelCode: "B1", capacity: "10", sessions: "24", minutes: "90", syllabus: "", isActive: true });

  return (
    <DashShell title="کاتالوگ">
      <PageHead
        title="کاتالوگ دوره‌ها"
        sub="برنامه‌ها و دوره‌های زیرمجموعه؛ کلاس‌ها از روی دوره ساخته می‌شوند."
        actions={
          <>
            <button type="button" className="btn sec" onClick={() => setPf({ name: "", code: "", description: "", isActive: true })}>
              <Icon name="plus" size="s" />
              برنامهٔ تازه
            </button>
            <button type="button" className="btn pri" disabled={!list.length} onClick={() => setCf(blankCourse())}>
              <Icon name="plus" size="s" />
              دورهٔ تازه
            </button>
          </>
        }
      />
      {programs.isLoading || courses.isLoading ? (
        <LoadingCards n={3} />
      ) : programs.error ? (
        <ErrorNote onRetry={refresh} />
      ) : list.length === 0 ? (
        <Empty icon="layers" title="هنوز برنامه‌ای نساخته‌اید" text="مثلاً «انگلیسی عمومی» یا «آمادگی آیلتس»؛ سپس دوره‌های هر سطح را داخلش بسازید." />
      ) : (
        list.map((p) => {
          const rows = (courses.data ?? []).filter((c) => c.programId === p.id).sort((a, b) => a.levelCode.localeCompare(b.levelCode));
          return (
            <section key={p.id} className="col gap-s">
              <div className="row gap-s wrap-r">
                <b className="h3">{p.name}</b>
                <span className="xs mut ltr">{p.code}</span>
                {p.isActive ? null : <Pill tone="out">غیرفعال</Pill>}
                <button type="button" className="btn ghost xs" onClick={() => setPf({ id: p.id, name: p.name, code: p.code, description: p.description ?? "", isActive: p.isActive })}>
                  ویرایش
                </button>
                <span className="ms-auto xs mut">{fa(rows.length)} دوره</span>
                <button type="button" className="btn ghost xs" onClick={() => setCf(blankCourse(p.id))}>
                  <Icon name="plus" size="s" />
                  دوره
                </button>
              </div>
              <DataTable
                rows={rows}
                rowKey={(c) => c.id}
                empty={<div className="card s sm mut">هنوز دوره‌ای در این برنامه نیست.</div>}
                columns={[
                  {
                    header: "دوره",
                    cell: (c) => (
                      <span className="col" style={{ gap: 0 }}>
                        <b className="sm">{c.name}</b>
                        {c.isActive ? null : <span className="xs mut">غیرفعال</span>}
                      </span>
                    ),
                  },
                  { header: "سطح", cell: (c) => <Lvl level={c.levelCode} /> },
                  { header: "ظرفیت پیش‌فرض", end: true, cell: (c) => <span className="num">{fa(c.defaultCapacity)}</span> },
                  { header: "جلسات", end: true, cell: (c) => <span className="num">{c.defaultSessionCount ? fa(c.defaultSessionCount) : "—"}</span> },
                  { header: "مدت", end: true, cell: (c) => <span className="num">{fa(c.defaultDurationMinutes)} دقیقه</span> },
                  {
                    header: "صفحهٔ عمومی",
                    cell: (c) => {
                      const pg = pageOf.get(c.id);
                      return pg?.isPublished ? <Pill tone="ok">منتشرشده</Pill> : pg?.hasProfile ? <Pill>پیش‌نویس</Pill> : <Pill tone="out">ندارد</Pill>;
                    },
                  },
                  {
                    header: "",
                    end: true,
                    cell: (c) => (
                      <span className="row gap-xs" style={{ justifyContent: "flex-end" }}>
                        <Link className="btn ghost xs" href={`/dashboard/course-pages?course=${c.id}`}>
                          صفحه
                        </Link>
                        <button
                          type="button"
                          className="btn ghost xs"
                          onClick={() => setCf({ id: c.id, programId: String(c.programId), name: c.name, levelCode: c.levelCode, capacity: String(c.defaultCapacity), sessions: c.defaultSessionCount ? String(c.defaultSessionCount) : "", minutes: String(c.defaultDurationMinutes), syllabus: c.syllabusSummary ?? "", isActive: c.isActive })}
                        >
                          ویرایش
                        </button>
                      </span>
                    ),
                  },
                ]}
              />
            </section>
          );
        })
      )}

      <Drawer
        open={pf !== null}
        onClose={() => setPf(null)}
        title={pf?.id ? "ویرایش برنامه" : "برنامهٔ تازه"}
        footer={
          <>
            {pf?.id ? (
              <button type="button" className="btn bad-o" disabled={busy} onClick={() => void removeProgram()}>
                حذف
              </button>
            ) : null}
            <button type="submit" form="program-form" className="btn pri grow" disabled={busy}>
              ذخیره
            </button>
          </>
        }
      >
        {pf ? (
          <form id="program-form" className="col gap-m" onSubmit={(e) => void saveProgram(e)}>
            <div className="fgrid">
              <Field label="نام">
                <input className="inp" value={pf.name} onChange={(e) => setPf({ ...pf, name: e.target.value })} maxLength={150} required />
              </Field>
              <Field label="کد">
                <input className="inp ltr" value={pf.code} onChange={(e) => setPf({ ...pf, code: e.target.value.toUpperCase() })} placeholder="EN-GEN" maxLength={30} required />
              </Field>
            </div>
            <Field label="توضیح" optional>
              <textarea className="inp" rows={3} value={pf.description} onChange={(e) => setPf({ ...pf, description: e.target.value })} maxLength={1000} />
            </Field>
            {pf.id ? (
              <div className="row between sm m6">
                <span>فعال</span>
                <Switch on={pf.isActive} onChange={(v) => setPf({ ...pf, isActive: v })} label="فعال بودن برنامه" />
              </div>
            ) : null}
          </form>
        ) : null}
      </Drawer>

      <Drawer
        open={cf !== null}
        onClose={() => setCf(null)}
        title={cf?.id ? "ویرایش دوره" : "دورهٔ تازه"}
        footer={
          <>
            {cf?.id ? (
              <button type="button" className="btn bad-o" disabled={busy} onClick={() => void removeCourse()}>
                حذف
              </button>
            ) : null}
            <button type="submit" form="course-form" className="btn pri grow" disabled={busy}>
              ذخیره
            </button>
          </>
        }
      >
        {cf ? (
          <form id="course-form" className="col gap-m" onSubmit={(e) => void saveCourse(e)}>
            {!cf.id ? (
              <Field label="برنامه">
                <select className="inp" value={cf.programId} onChange={(e) => setCf({ ...cf, programId: e.target.value })} required>
                  {list.map((p) => (
                    <option key={p.id} value={p.id}>
                      {p.name}
                    </option>
                  ))}
                </select>
              </Field>
            ) : null}
            <Field label="نام دوره">
              <input className="inp" value={cf.name} onChange={(e) => setCf({ ...cf, name: e.target.value })} placeholder="انگلیسی عمومی ۳" maxLength={150} required />
            </Field>
            <div className="fgrid">
              <Field label="سطح">
                <select className="inp" value={cf.levelCode} onChange={(e) => setCf({ ...cf, levelCode: e.target.value })}>
                  {CEFR_LEVELS.map((l) => (
                    <option key={l} value={l}>
                      {l}
                    </option>
                  ))}
                </select>
              </Field>
              <Field label="ظرفیت پیش‌فرض" hint="۱ تا ۱۰">
                <input className="inp num" type="number" min={1} max={10} value={cf.capacity} onChange={(e) => setCf({ ...cf, capacity: e.target.value })} required />
              </Field>
              <Field label="تعداد جلسات" optional>
                <input className="inp num" type="number" min={1} max={200} value={cf.sessions} onChange={(e) => setCf({ ...cf, sessions: e.target.value })} />
              </Field>
              <Field label="مدت هر جلسه (دقیقه)" hint="۱۵ تا ۲۴۰">
                <input className="inp num" type="number" min={15} max={240} step={5} value={cf.minutes} onChange={(e) => setCf({ ...cf, minutes: e.target.value })} required />
              </Field>
            </div>
            <Field label="خلاصهٔ سرفصل" optional>
              <textarea className="inp" rows={4} value={cf.syllabus} onChange={(e) => setCf({ ...cf, syllabus: e.target.value })} maxLength={4000} />
            </Field>
            {cf.id ? (
              <div className="row between sm m6">
                <span>فعال (در ساخت کلاس قابل انتخاب)</span>
                <Switch on={cf.isActive} onChange={(v) => setCf({ ...cf, isActive: v })} label="فعال بودن دوره" />
              </div>
            ) : null}
          </form>
        ) : null}
      </Drawer>
    </DashShell>
  );
}
