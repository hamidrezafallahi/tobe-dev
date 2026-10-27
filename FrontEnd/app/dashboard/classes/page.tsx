"use client";

import Link from "next/link";
import { useEffect, useMemo, useRef, useState, type FormEvent } from "react";

import { scheduleToSlots } from "@components/shell/ClassHead";
import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Bar, Chips, Empty, ErrorNote, Field, Icon, LoadingCards, Lvl, PageHead, Pill, SearchBox, Seg, Switch } from "@components/ui/kit";
import { Drawer } from "@components/ui/overlay";
import { fa, relDayFa, slotsFa, timeFa } from "@lib/fa";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import { CEFR_LEVELS } from "@models/index";
import { useAppSelector } from "@store/index";

type ClassRow = {
  id: number;
  title: string;
  level: string;
  capacity: number;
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
type Form = { id?: number; source: "course" | "blank"; courseId: string; title: string; level: string; termId: string; teacherUserId: string; capacity: string; isActive: boolean };

/** Every class at a glance: fill, waitlist, next session — and create from a catalog course. */
export default function DashboardClassesPage() {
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
    setTermId(String((termList.find((t) => t.status === "Open") ?? termList[0]).id));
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
  const term = termList.find((t) => String(t.id) === termId);
  const course = (courses.data ?? []).find((c) => String(c.id) === form?.courseId);
  // Only active teachers can be assigned; an inactive one already on the class stays visible so editing doesn't silently drop them.
  const teacherOptions = (teachers.data ?? []).filter((t) => t.isActive || String(t.id) === form?.teacherUserId);

  async function save(e: FormEvent) {
    e.preventDefault();
    if (!form) return;
    if (!form.teacherUserId) return;
    const teacher = Number(form.teacherUserId);
    const r = form.id
      ? await run(`Classes/${form.id}`, "PUT", { title: form.title.trim(), level: form.level, termId: Number(form.termId), teacherUserId: teacher, capacity: Number(form.capacity), isActive: form.isActive }, "کلاس به‌روز شد")
      : form.source === "course" && course
        ? await run(`Courses/${course.id}/classes`, "POST", { termId: Number(form.termId), teacherUserId: teacher, title: form.title.trim() || null, capacity: Number(form.capacity) || course.defaultCapacity }, "کلاس از روی دوره ساخته شد")
        : await run("Classes", "POST", { title: form.title.trim(), level: form.level, termId: Number(form.termId), teacherUserId: teacher, capacity: Number(form.capacity) || 10 }, "کلاس ساخته شد");
    if (r.ok) {
      setForm(null);
      void classes.refetch();
    }
  }
  async function remove() {
    if (!form?.id || !window.confirm(`کلاس «${form.title}» حذف شود؟ فقط کلاس بدون ثبت‌نام فعال حذف می‌شود.`)) return;
    const r = await run(`Classes/${form.id}`, "DELETE", undefined, "کلاس حذف شد");
    if (r.ok) {
      setForm(null);
      void classes.refetch();
    }
  }
  const newForm = (source: Form["source"]): Form => ({ source, courseId: "", title: "", level: "B1", termId, teacherUserId: "", capacity: "10", isActive: true });

  return (
    <DashShell title="کلاس‌ها">
      <PageHead
        title="کلاس‌ها"
        sub={term ? `${term.name} · ${fa(inTerm.length)} کلاس` : `${fa(all.length)} کلاس`}
        actions={
          staff ? (
            <>
              <button type="button" className="btn sec" onClick={() => setForm(newForm("course"))}>
                <Icon name="layers" size="s" />
                از روی دوره
              </button>
              <button type="button" className="btn pri" onClick={() => setForm(newForm("blank"))}>
                <Icon name="plus" size="s" />
                کلاس تازه
              </button>
            </>
          ) : undefined
        }
      />
      {classes.isLoading ? (
        <LoadingCards n={3} />
      ) : classes.error ? (
        <ErrorNote onRetry={() => void classes.refetch()} />
      ) : (
        <>
          <div className="toolbar">
            <SearchBox value={q} onChange={setQ} placeholder="کد کلاس، دوره یا استاد" className="search" />
            <label className="inpw" style={{ maxWidth: 220 }}>
              <span className="sr">ترم</span>
              <select className="inp" value={termId} onChange={(e) => setTermId(e.target.value)}>
                <option value="">همهٔ ترم‌ها</option>
                {termList.map((t) => (
                  <option key={t.id} value={t.id}>
                    {t.name}
                  </option>
                ))}
              </select>
            </label>
            <Chips<string>
              items={[
                { value: "all", label: "همه" },
                { value: "A", label: "A" },
                { value: "B", label: "B" },
                { value: "C", label: "C" },
              ]}
              value={band}
              onChange={setBand}
              scroll
              label="سطح"
            />
          </div>
          <DataTable
            rows={rows}
            rowKey={(c) => c.id}
            empty={<Empty icon="grid" title="کلاسی پیدا نشد" action={staff ? <button type="button" className="btn pri" onClick={() => setForm(newForm("course"))}>کلاس تازه</button> : undefined} />}
            columns={[
              {
                header: "کلاس",
                cell: (c) => (
                  <span className="row gap-s">
                    <Lvl level={c.level} />
                    <span className="col" style={{ gap: 0 }}>
                      <b className="sm">{c.title}</b>
                      <span className="xs mut">
                        {c.courseName ?? "بدون دوره"}
                        {c.isActive ? "" : " · غیرفعال"}
                      </span>
                    </span>
                  </span>
                ),
              },
              { header: "استاد", cell: (c) => c.teacherName ?? <span className="xs mut">تعیین نشده</span> },
              { header: "زمان", hideOnCard: true, cell: (c) => <span className="xs">{slotsFa(scheduleToSlots(slotsOf.get(c.id))) || "—"}</span> },
              {
                header: "ظرفیت",
                cell: (c) => {
                  const fill = Math.round((c.enrollmentCount / Math.max(1, c.capacity)) * 100);
                  return (
                    <span className="row gap-s" style={{ minWidth: 110 }}>
                      <Bar value={fill} tone={fill < 50 ? "bad" : fill >= 85 ? "warn" : ""} small />
                      <span className="xs num">
                        {fa(c.enrollmentCount)}/{fa(c.capacity)}
                      </span>
                    </span>
                  );
                },
              },
              {
                header: "لیست انتظار",
                cell: (c) => (
                  <span className="row gap-xs wrap-r">
                    {c.waitlistCount ? <Pill tone="navy">{fa(c.waitlistCount)} نفر</Pill> : <span className="xs mut">—</span>}
                    {c.pendingPaymentCount ? <Pill tone="warn">{fa(c.pendingPaymentCount)} پرداخت‌نشده</Pill> : null}
                  </span>
                ),
              },
              {
                header: "جلسهٔ بعد",
                cell: (c) =>
                  liveOf.get(c.id) ? (
                    <Link className="pill live" href={`/classroom/${liveOf.get(c.id)}`}>
                      <span className="dot" />
                      زنده
                    </Link>
                  ) : c.nextSessionAtUtc ? (
                    <span className="xs">
                      {relDayFa(c.nextSessionAtUtc)} {timeFa(c.nextSessionAtUtc)}
                    </span>
                  ) : (
                    <span className="xs mut">—</span>
                  ),
              },
              {
                header: "",
                end: true,
                cell: (c) => (
                  <span className="row gap-xs" style={{ justifyContent: "flex-end" }}>
                    <Link className="btn sec xs" href={`/dashboard/classes/${c.id}/enrollments`}>
                      ثبت‌نام‌ها
                    </Link>
                    {staff ? (
                      <button type="button" className="btn ghost xs" onClick={() => setForm({ id: c.id, source: "blank", courseId: c.courseId ? String(c.courseId) : "", title: c.title, level: c.level, termId: String(c.termId), teacherUserId: c.teacherUserId ? String(c.teacherUserId) : "", capacity: String(c.capacity), isActive: c.isActive })}>
                        ویرایش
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
        title={form?.id ? "ویرایش کلاس" : "کلاس تازه"}
        footer={
          <>
            {form?.id ? (
              <button type="button" className="btn bad-o" disabled={busy} onClick={() => void remove()}>
                حذف
              </button>
            ) : null}
            <button type="submit" form="class-form" className="btn pri grow" disabled={busy}>
              {form?.id ? "ذخیره" : "ساخت کلاس"}
            </button>
          </>
        }
      >
        {form ? (
          <form id="class-form" className="col gap-m" onSubmit={(e) => void save(e)}>
            {!form.id ? (
              <Seg<Form["source"]>
                items={[
                  { value: "course", label: "از روی دوره" },
                  { value: "blank", label: "کلاس آزاد" },
                ]}
                value={form.source}
                onChange={(v) => setForm({ ...form, source: v })}
                label="نوع ساخت"
                stretch
              />
            ) : null}
            {form.source === "course" && !form.id ? (
              <Field label="دوره" hint="سطح و ظرفیت از دوره می‌آید">
                <select
                  className="inp"
                  value={form.courseId}
                  onChange={(e) => {
                    const c = (courses.data ?? []).find((x) => String(x.id) === e.target.value);
                    setForm({ ...form, courseId: e.target.value, level: c?.levelCode ?? form.level, capacity: String(c?.defaultCapacity ?? form.capacity) });
                  }}
                  required
                >
                  <option value="">انتخاب دوره</option>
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
            <Field label="عنوان / کد کلاس" optional={form.source === "course" && !form.id} hint={form.source === "course" && !form.id ? "خالی بماند تا خودکار ساخته شود" : "مثلاً B1-پاییز-۰۲"}>
              <input className="inp" value={form.title} onChange={(e) => setForm({ ...form, title: e.target.value })} maxLength={150} required={!(form.source === "course" && !form.id)} />
            </Field>
            <div className="fgrid">
              <Field label="ترم">
                <select className="inp" value={form.termId} onChange={(e) => setForm({ ...form, termId: e.target.value })} required>
                  <option value="">انتخاب ترم</option>
                  {termList.map((t) => (
                    <option key={t.id} value={t.id}>
                      {t.name}
                    </option>
                  ))}
                </select>
              </Field>
              <Field label="سطح">
                <select className="inp" value={form.level} onChange={(e) => setForm({ ...form, level: e.target.value })} disabled={form.source === "course" && !form.id}>
                  {CEFR_LEVELS.map((l) => (
                    <option key={l} value={l}>
                      {l}
                    </option>
                  ))}
                </select>
              </Field>
              <Field label="استاد">
                <select className="inp" value={form.teacherUserId} onChange={(e) => setForm({ ...form, teacherUserId: e.target.value })} required>
                  <option value="">انتخاب استاد</option>
                  {teacherOptions.map((t) => (
                    <option key={t.id} value={t.id}>
                      {t.fullName}
                      {t.isActive ? "" : " (غیرفعال)"}
                    </option>
                  ))}
                </select>
              </Field>
              <Field label="ظرفیت" hint="اتاق کلاس آنلاین حداکثر ۱۰ نفر را (با استاد) جا می‌دهد">
                <input className="inp num" type="number" min={1} max={30} value={form.capacity} onChange={(e) => setForm({ ...form, capacity: e.target.value })} required />
              </Field>
            </div>
            {form.id ? (
              <div className="row between sm m6">
                <span>کلاس فعال است</span>
                <Switch on={form.isActive} onChange={(v) => setForm({ ...form, isActive: v })} label="فعال بودن کلاس" />
              </div>
            ) : null}
            <p className="xs mut">بعد از ساخت، روز و ساعت کلاس را در «برنامهٔ هفتگی» ثبت کنید تا جلسه‌ها در تقویم ساخته شوند.</p>
          </form>
        ) : null}
      </Drawer>
    </DashShell>
  );
}
