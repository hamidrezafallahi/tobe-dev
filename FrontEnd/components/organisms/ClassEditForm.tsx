"use client";

import { FormEvent, useMemo, useState } from "react";

import Button from "@components/atoms/Button";
import Input from "@components/atoms/Input";
import CefrLevelSelect from "@components/molecules/CefrLevelSelect";
import type { ClassItem } from "@models/index";
import { useCUDDataMutation, useGetData } from "@services/apiService";

type TermOption = {
  id: number;
  name: string;
  code: string;
  status: string;
};

type TeacherOption = {
  id: number;
  fullName: string;
  email: string;
};

export default function ClassEditForm({
  item,
  onSaved,
  onCancel,
}: {
  item: ClassItem;
  onSaved: () => void;
  onCancel: () => void;
}) {
  const { data: termsData } = useGetData<TermOption[]>({ url: "Terms" });
  const { data: teachersData } = useGetData<TeacherOption[]>({
    url: "Users?role=Teacher",
  });
  const terms = useMemo(
    () => (Array.isArray(termsData?.data) ? termsData.data : []),
    [termsData]
  );
  const teachers = useMemo(
    () => (Array.isArray(teachersData?.data) ? teachersData.data : []),
    [teachersData]
  );
  const [title, setTitle] = useState(item.title);
  const [level, setLevel] = useState(item.level ?? "B1");
  const [termId, setTermId] = useState(String(item.termId ?? terms[0]?.id ?? ""));
  const [teacherUserId, setTeacherUserId] = useState(
    String(item.teacherUserId ?? "")
  );
  const [capacity, setCapacity] = useState(String(item.capacity ?? 10));
  const [isActive, setIsActive] = useState(item.isActive ?? true);
  const [message, setMessage] = useState("");
  const [cud, { isLoading }] = useCUDDataMutation();

  async function submit(e: FormEvent) {
    e.preventDefault();
    setMessage("");
    const result = await cud({
      url: `Classes/${item.id}`,
      method: "PUT",
      body: {
        title,
        level,
        termId: Number(termId),
        teacherUserId: Number(teacherUserId),
        capacity: Number(capacity),
        isActive,
      },
      id: "All",
    });
    if ("data" in result && result.data?.isSuccess) {
      onSaved();
    } else {
      const error = "data" in result ? result.data?.error : null;
      setMessage(error || "ویرایش کلاس ناموفق بود");
    }
  }

  return (
    <form
      onSubmit={submit}
      className="mt-3 grid grid-cols-1 gap-3 rounded-lg border border-teal-200 bg-teal-50 p-3 sm:grid-cols-2 lg:grid-cols-6"
    >
      <Input label="عنوان" value={title} onChange={(e) => setTitle(e.target.value)} required />
      <CefrLevelSelect value={level} onChange={setLevel} required />
      <label className="flex w-full flex-col gap-1.5 text-sm">
        <span className="font-medium text-[var(--color-ink)]">معلم</span>
        <select
          className="w-full rounded-lg border border-[var(--color-border)] bg-white px-3 py-2 text-sm"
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
      <label className="flex w-full flex-col gap-1.5 text-sm">
        <span className="font-medium text-[var(--color-ink)]">ترم</span>
        <select
          className="w-full rounded-lg border border-[var(--color-border)] bg-white px-3 py-2 text-sm"
          value={termId}
          onChange={(e) => setTermId(e.target.value)}
          required
        >
          {terms.map((term) => (
            <option key={term.id} value={term.id}>
              {term.name} ({term.code})
            </option>
          ))}
        </select>
      </label>
      <Input
        label="ظرفیت"
        type="number"
        min={1}
        max={10}
        value={capacity}
        onChange={(e) => setCapacity(e.target.value)}
        required
      />
      <div className="flex flex-wrap items-end gap-2">
        <Button type="submit" size="sm" disabled={isLoading}>ذخیره</Button>
        <Button type="button" size="sm" variant="outline" onClick={onCancel}>انصراف</Button>
      </div>
      {message ? <p className="text-sm text-[var(--color-danger)] sm:col-span-2 lg:col-span-6">{message}</p> : null}
    </form>
  );
}
