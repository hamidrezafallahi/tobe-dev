"use client";

import Link from "next/link";
import { FormEvent, useState } from "react";

import Button from "@components/atoms/Button";
import Input from "@components/atoms/Input";
import CefrLevelSelect from "@components/molecules/CefrLevelSelect";
import DashboardLayout from "@components/templates/DashboardLayout";
import { useCUDDataMutation, useGetData } from "@services/apiService";

type ProgramItem = {
  id: number;
  name: string;
  code: string;
  description?: string | null;
  isActive: boolean;
  courseCount: number;
};

type CourseItem = {
  id: number;
  programId: number;
  programName: string;
  name: string;
  levelCode: string;
  defaultCapacity: number;
  defaultDurationMinutes: number;
  isActive: boolean;
};

export default function DashboardProgramsPage() {
  const { data: programsData, refetch: refetchPrograms, isLoading } = useGetData<
    ProgramItem[]
  >({ url: "Programs" });
  const { data: coursesData, refetch: refetchCourses } = useGetData<CourseItem[]>(
    { url: "Courses" }
  );
  const [cud, { isLoading: saving }] = useCUDDataMutation();
  const programs = Array.isArray(programsData?.data) ? programsData.data : [];
  const courses = Array.isArray(coursesData?.data) ? coursesData.data : [];

  const [programName, setProgramName] = useState("");
  const [programCode, setProgramCode] = useState("");
  const [programDescription, setProgramDescription] = useState("");
  const [courseProgramId, setCourseProgramId] = useState("");
  const [courseName, setCourseName] = useState("");
  const [levelCode, setLevelCode] = useState("B1");
  const [capacity, setCapacity] = useState("10");
  const [message, setMessage] = useState("");
  const [editingProgramId, setEditingProgramId] = useState<number | null>(null);
  const [editingCourseId, setEditingCourseId] = useState<number | null>(null);
  const [editingProgramActive, setEditingProgramActive] = useState(true);
  const [editingCourseActive, setEditingCourseActive] = useState(true);

  const defaultProgramId = String(programs[0]?.id ?? "");
  const selectedProgramId = courseProgramId || defaultProgramId;

  async function onCreateProgram(e: FormEvent) {
    e.preventDefault();
    setMessage("");
    const result = await cud({
      url: "Programs",
      method: editingProgramId == null ? "POST" : "PUT",
      body: {
        name: programName,
        code: programCode,
        description: programDescription || null,
        ...(editingProgramId == null ? {} : { isActive: editingProgramActive }),
      },
      ...(editingProgramId == null ? {} : { id: editingProgramId }),
    });
    if ("data" in result && result.data?.isSuccess) {
      setProgramName("");
      setProgramCode("");
      setProgramDescription("");
      setEditingProgramId(null);
      setMessage("برنامه ذخیره شد");
      refetchPrograms();
    } else {
      const err = "data" in result ? result.data?.error : "ذخیره ناموفق بود";
      setMessage(err || "ذخیره ناموفق بود");
    }
  }

  async function onCreateCourse(e: FormEvent) {
    e.preventDefault();
    setMessage("");
    if (!selectedProgramId) {
      setMessage("ابتدا یک برنامه بسازید");
      return;
    }
    const result = await cud({
      url: "Courses",
      method: editingCourseId == null ? "POST" : "PUT",
      body: {
        programId: Number(selectedProgramId),
        name: courseName,
        levelCode,
        defaultCapacity: Number(capacity) || 10,
        defaultDurationMinutes: 90,
        ...(editingCourseId == null ? {} : { isActive: editingCourseActive }),
      },
      id: editingCourseId ?? "All",
    });
    if ("data" in result && result.data?.isSuccess) {
      setCourseName("");
      setEditingCourseId(null);
      setMessage("دوره ذخیره شد");
      refetchPrograms();
      refetchCourses();
    } else {
      const err = "data" in result ? result.data?.error : "ذخیره ناموفق بود";
      setMessage(err || "ذخیره ناموفق بود");
    }
  }

  function editProgram(program: ProgramItem) {
    setEditingProgramId(program.id);
    setProgramName(program.name);
    setProgramCode(program.code);
    setProgramDescription(program.description ?? "");
    setEditingProgramActive(program.isActive);
    window.scrollTo({ top: 0, behavior: "smooth" });
  }

  function editCourse(course: CourseItem) {
    setEditingCourseId(course.id);
    setCourseProgramId(String(course.programId));
    setCourseName(course.name);
    setLevelCode(course.levelCode);
    setCapacity(String(course.defaultCapacity));
    setEditingCourseActive(course.isActive);
    window.scrollTo({ top: 0, behavior: "smooth" });
  }

  async function deleteProgram(id: number) {
    if (!window.confirm("این برنامه حذف شود؟")) return;
    try {
      const result = await cud({ url: `Programs/${id}`, method: "DELETE", id: "All" }).unwrap();
      if (result.isSuccess) {
        setMessage("برنامه حذف شد");
        await refetchPrograms();
      } else setMessage(result.error || "حذف برنامه ناموفق بود");
    } catch {
      setMessage("حذف برنامه ناموفق بود؛ ابتدا دوره‌های آن را حذف کنید.");
    }
  }

  async function deleteCourse(id: number) {
    if (!window.confirm("این دوره حذف شود؟")) return;
    try {
      const result = await cud({ url: `Courses/${id}`, method: "DELETE", id: "All" }).unwrap();
      if (result.isSuccess) {
        setMessage("دوره حذف شد");
        await refetchCourses();
        await refetchPrograms();
      } else setMessage(result.error || "حذف دوره ناموفق بود");
    } catch {
      setMessage("حذف دوره ناموفق بود؛ این دوره احتمالاً کلاس دارد.");
    }
  }

  return (
    <DashboardLayout title="کاتالوگ برنامه و دوره">
      <form
        onSubmit={onCreateProgram}
        className="mb-4 grid grid-cols-1 gap-3 rounded-xl border border-[var(--color-border)] bg-white p-4 sm:grid-cols-2 lg:grid-cols-4"
      >
        <Input
          label="نام برنامه"
          value={programName}
          onChange={(e) => setProgramName(e.target.value)}
          placeholder="مثلاً General English"
          required
        />
        <Input
          label="کد"
          value={programCode}
          onChange={(e) => setProgramCode(e.target.value)}
          placeholder="مثلاً GE"
          required
        />
        <Input
          label="توضیح (اختیاری)"
          value={programDescription}
          onChange={(e) => setProgramDescription(e.target.value)}
        />
        <div className="flex items-end">
          <Button type="submit" className="w-full" disabled={saving}>
            {editingProgramId == null ? "ایجاد برنامه" : "ذخیره برنامه"}
          </Button>
          {editingProgramId != null ? (
            <Button
              type="button"
              variant="outline"
              className="w-full"
              onClick={() => {
                setEditingProgramId(null);
                setProgramName("");
                setProgramCode("");
                setProgramDescription("");
              }}
            >
              انصراف
            </Button>
          ) : null}
        </div>
      </form>

      <form
        onSubmit={onCreateCourse}
        className="mb-6 grid grid-cols-1 gap-3 rounded-xl border border-[var(--color-border)] bg-white p-4 sm:grid-cols-2 lg:grid-cols-5"
      >
        <label className="flex w-full flex-col gap-1.5 text-sm">
          <span className="font-medium text-[var(--color-ink)]">برنامه</span>
          <select
            className="w-full rounded-lg border border-[var(--color-border)] bg-white px-3 py-2"
            value={selectedProgramId}
            onChange={(e) => setCourseProgramId(e.target.value)}
            required
          >
            {programs.length === 0 ? (
              <option value="">برنامه‌ای نیست</option>
            ) : (
              programs.map((p) => (
                <option key={p.id} value={p.id}>
                  {p.name} ({p.code})
                </option>
              ))
            )}
          </select>
        </label>
        <Input
          label="نام دوره"
          value={courseName}
          onChange={(e) => setCourseName(e.target.value)}
          placeholder="مثلاً General English B1"
          required
        />
        <CefrLevelSelect value={levelCode} onChange={setLevelCode} required />
        <Input
          label="ظرفیت پیش‌فرض"
          type="number"
          min={1}
          max={10}
          value={capacity}
          onChange={(e) => setCapacity(e.target.value)}
          required
        />
        <div className="flex items-end">
          <Button
            type="submit"
            className="w-full"
            disabled={saving || !selectedProgramId}
          >
            {editingCourseId == null ? "ایجاد دوره" : "ذخیره دوره"}
          </Button>
          {editingCourseId != null ? (
            <Button
              type="button"
              variant="outline"
              className="w-full"
              onClick={() => {
                setEditingCourseId(null);
                setCourseName("");
              }}
            >
              انصراف
            </Button>
          ) : null}
        </div>
      </form>

      {message ? (
        <p className="mb-3 text-sm text-[var(--color-ink-muted)]">{message}</p>
      ) : null}

      {isLoading ? (
        <p className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
      ) : programs.length === 0 ? (
        <p className="text-sm text-[var(--color-ink-muted)]">
          هنوز برنامه‌ای در کاتالوگ نیست.
        </p>
      ) : (
        <div className="space-y-4">
          {programs.map((program) => {
            const programCourses = courses.filter(
              (c) => c.programId === program.id
            );
            return (
              <div
                key={program.id}
                className="rounded-xl border border-[var(--color-border)] bg-white p-4"
              >
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <p className="font-medium">
                    {program.name}{" "}
                    <span className="text-sm font-normal text-[var(--color-ink-muted)]">
                      ({program.code})
                      {program.isActive ? "" : " — غیرفعال"}
                    </span>
                  </p>
                  <div className="flex flex-wrap gap-2">
                    <Button size="sm" variant="outline" onClick={() => editProgram(program)}>
                      ویرایش برنامه
                    </Button>
                    <Button size="sm" variant="danger" onClick={() => void deleteProgram(program.id)}>
                      حذف برنامه
                    </Button>
                  </div>
                </div>
                {program.description ? (
                  <p className="mt-1 text-sm text-[var(--color-ink-muted)]">
                    {program.description}
                  </p>
                ) : null}
                {programCourses.length === 0 ? (
                  <p className="mt-3 text-sm text-[var(--color-ink-muted)]">
                    هنوز دوره‌ای در این برنامه نیست.
                  </p>
                ) : (
                  <ul className="mt-3 space-y-2">
                    {programCourses.map((course) => (
                      <li
                        key={course.id}
                        className="flex flex-wrap items-center justify-between gap-2 rounded-lg bg-[var(--color-surface)] px-3 py-2"
                      >
                        <span className="text-sm">
                          {course.name} · {course.levelCode} · ظرفیت{" "}
                          {course.defaultCapacity}
                        </span>
                        <div className="flex flex-wrap gap-2">
                          {course.isActive ? (
                            <>
                            <Link href={`/dashboard/fees?courseId=${course.id}`}>
                              <Button size="sm" variant="outline">
                                شهریه
                              </Button>
                            </Link>
                            <Link href={`/dashboard/classes?courseId=${course.id}`}>
                              <Button size="sm" variant="outline">
                                ساخت کلاس از این دوره
                              </Button>
                            </Link>
                            </>
                          ) : null}
                          <Button size="sm" variant="outline" onClick={() => editCourse(course)}>
                            ویرایش دوره
                          </Button>
                          <Button size="sm" variant="danger" onClick={() => void deleteCourse(course.id)}>
                            حذف دوره
                          </Button>
                          {!course.isActive ? (
                            <span className="self-center text-xs text-[var(--color-ink-muted)]">غیرفعال</span>
                          ) : null}
                        </div>
                      </li>
                    ))}
                  </ul>
                )}
              </div>
            );
          })}
        </div>
      )}
    </DashboardLayout>
  );
}
