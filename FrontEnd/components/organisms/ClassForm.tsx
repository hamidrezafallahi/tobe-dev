"use client";

import { FormEvent, useMemo, useState } from "react";
import { useSearchParams } from "next/navigation";

import Button from "@components/atoms/Button";
import Input from "@components/atoms/Input";
import CefrLevelSelect from "@components/molecules/CefrLevelSelect";
import { useCUDDataMutation, useGetData } from "@services/apiService";

type TermOption = {
  id: number;
  name: string;
  code: string;
  status: string;
};

type CourseOption = {
  id: number;
  name: string;
  levelCode: string;
  defaultCapacity: number;
  programName: string;
  isActive: boolean;
};

type TeacherOption = {
  id: number;
  fullName: string;
  email: string;
};

export default function ClassForm({
  onSaved,
}: {
  onSaved?: () => void;
}) {
  const searchParams = useSearchParams();
  const presetCourseId = searchParams.get("courseId") ?? "";

  const { data: termsData } = useGetData<TermOption[]>({ url: "Terms" });
  const { data: coursesData } = useGetData<CourseOption[]>({ url: "Courses" });
  const { data: teachersData } = useGetData<TeacherOption[]>({
    url: "Users?role=Teacher",
  });
  const terms = useMemo(
    () => (Array.isArray(termsData?.data) ? termsData.data : []),
    [termsData]
  );
  const courses = useMemo(
    () =>
      (Array.isArray(coursesData?.data) ? coursesData.data : []).filter(
        (c) => c.isActive
      ),
    [coursesData]
  );
  const teachers = useMemo(
    () => (Array.isArray(teachersData?.data) ? teachersData.data : []),
    [teachersData]
  );
  const openTerms = terms.filter((t) => t.status !== "Closed");
  const defaultTermId = String(openTerms[0]?.id ?? terms[0]?.id ?? "");

  const [title, setTitle] = useState("");
  const [level, setLevel] = useState("B1");
  const [termId, setTermId] = useState("");
  const [teacherUserId, setTeacherUserId] = useState("");
  const [courseId, setCourseId] = useState(presetCourseId);
  const [message, setMessage] = useState("");
  const [cud, { isLoading }] = useCUDDataMutation();

  const selectedTermId = termId || defaultTermId;
  const selectedCourse = courses.find((c) => String(c.id) === courseId);

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    setMessage("");
    if (!selectedTermId) {
      setMessage("ابتدا یک ترم بسازید");
      return;
    }

    const result = selectedCourse
      ? await cud({
          url: `Courses/${selectedCourse.id}/classes`,
          method: "POST",
          body: {
            termId: Number(selectedTermId),
            teacherUserId: Number(teacherUserId),
            title: title || undefined,
            capacity: selectedCourse.defaultCapacity,
          },
          id: "All",
        })
      : await cud({
          url: "Classes",
          method: "POST",
          body: {
            title,
            level,
            termId: Number(selectedTermId),
            teacherUserId: Number(teacherUserId),
            capacity: 10,
          },
          id: "All",
        });

    if ("data" in result && result.data?.isSuccess) {
      setTitle("");
      setLevel("");
      setCourseId("");
      setMessage("کلاس ذخیره شد");
      onSaved?.();
    } else {
      const err = "data" in result ? result.data?.error : null;
      setMessage(err || "ذخیره ناموفق بود (بررسی API)");
    }
  }

  return (
    <form
      onSubmit={onSubmit}
      className="w-full max-w-full min-w-0 space-y-3 overflow-hidden rounded-xl border border-[var(--color-border)] bg-white p-3 sm:p-4"
    >
      <h3 className="font-medium text-[var(--color-ink)]">کلاس جدید</h3>
      {courses.length > 0 ? (
        <label className="flex w-full min-w-0 flex-col gap-1.5 text-sm">
          <span className="font-medium text-[var(--color-ink)]">
            از کاتالوگ (اختیاری)
          </span>
          <select
            className="box-border w-full max-w-full min-w-0 rounded-lg border border-[var(--color-border)] bg-white px-3 py-2 text-sm"
            value={courseId}
            onChange={(e) => setCourseId(e.target.value)}
          >
            <option value="">بدون دوره — ورود دستی</option>
            {courses.map((c) => (
              <option key={c.id} value={c.id}>
                {c.programName} · {c.name} ({c.levelCode}) · ظرفیت{" "}
                {c.defaultCapacity}
              </option>
            ))}
          </select>
        </label>
      ) : null}
      <div className="min-w-0">
        <Input
          label="عنوان"
          value={selectedCourse && !title ? selectedCourse.name : title}
          onChange={(e) => setTitle(e.target.value)}
          placeholder={selectedCourse ? selectedCourse.name : undefined}
          required={!selectedCourse}
          className="min-w-0 max-w-full"
        />
      </div>
      {selectedCourse ? null : (
        <div className="min-w-0">
          <CefrLevelSelect value={level} onChange={setLevel} required />
        </div>
      )}
      <label className="flex w-full min-w-0 flex-col gap-1.5 text-sm">
        <span className="font-medium text-[var(--color-ink)]">معلم</span>
        <select
          className="box-border w-full max-w-full min-w-0 rounded-lg border border-[var(--color-border)] bg-white px-3 py-2 text-sm"
          value={teacherUserId}
          onChange={(e) => setTeacherUserId(e.target.value)}
          required
        >
          <option value="">انتخاب معلم</option>
          {teachers.map((teacher) => (
            <option key={teacher.id} value={teacher.id}>
              {teacher.fullName} ({teacher.email})
            </option>
          ))}
        </select>
      </label>
      <label className="flex w-full min-w-0 flex-col gap-1.5 text-sm">
        <span className="font-medium text-[var(--color-ink)]">ترم</span>
        <select
          className="box-border w-full max-w-full min-w-0 rounded-lg border border-[var(--color-border)] bg-white px-3 py-2 text-sm"
          value={selectedTermId}
          onChange={(e) => setTermId(e.target.value)}
          required
        >
          {terms.length === 0 ? (
            <option value="">ترمی موجود نیست</option>
          ) : (
            terms.map((t) => (
              <option key={t.id} value={t.id}>
                {t.name} ({t.code}){t.status === "Closed" ? " — بسته" : ""}
              </option>
            ))
          )}
        </select>
      </label>
      {selectedCourse ? (
        <p className="break-words text-xs text-[var(--color-ink-muted)]">
          سطح {selectedCourse.levelCode} و ظرفیت {selectedCourse.defaultCapacity}{" "}
          از دوره کپی می‌شود.
        </p>
      ) : null}
      {message ? (
        <p className="break-words text-sm text-[var(--color-ink-muted)]">{message}</p>
      ) : null}
      <Button
        type="submit"
        disabled={isLoading || !selectedTermId}
        className="w-full sm:w-auto"
      >
        ذخیره
      </Button>
    </form>
  );
}
