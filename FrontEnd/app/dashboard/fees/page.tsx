"use client";

import Link from "next/link";
import { FormEvent, Suspense, useEffect, useMemo, useState } from "react";
import { useSearchParams } from "next/navigation";

import Button from "@components/atoms/Button";
import Input from "@components/atoms/Input";
import DashboardLayout from "@components/templates/DashboardLayout";
import type { ClassItem, FeePlanItem, ResolvedFeePlan } from "@models/index";
import { hasStaffAccess } from "@lib/utils";
import { useCUDDataMutation, useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

type CourseItem = {
  id: number;
  name: string;
  levelCode: string;
  isActive: boolean;
};

type TermItem = {
  id: number;
  name: string;
  code: string;
};

function formatIrr(amount: number) {
  return `${new Intl.NumberFormat("fa-IR").format(amount)} ریال`;
}

function sourceLabel(source?: string) {
  switch (source) {
    case "Class":
      return "شهریه همین کلاس";
    case "CourseTerm":
      return "شهریه دوره در این ترم";
    case "Course":
      return "شهریه پیش‌فرض دوره";
    default:
      return "هنوز مبلغی تعریف نشده";
  }
}

export default function DashboardFeesPage() {
  return (
    <Suspense>
      <FeesPageInner />
    </Suspense>
  );
}

function FeesPageInner() {
  const searchParams = useSearchParams();
  const role = useAppSelector((s) => s.auth.role);
  const canManage = hasStaffAccess(role);
  const queryCourseId = searchParams.get("courseId") ?? "";
  const queryClassId = searchParams.get("classId") ?? "";

  const [scope, setScope] = useState<"course" | "class">(
    queryClassId ? "class" : "course"
  );
  const [courseId, setCourseId] = useState(queryCourseId);
  const [classId, setClassId] = useState(queryClassId);
  const [termId, setTermId] = useState("");
  const [title, setTitle] = useState("");
  const [amount, setAmount] = useState("");
  const [message, setMessage] = useState("");
  const [resolveClassId, setResolveClassId] = useState(queryClassId);

  const { data: plansData, refetch, isLoading } = useGetData<FeePlanItem[]>({
    url: "FeePlans",
    skip: !canManage,
  });
  const { data: coursesData } = useGetData<CourseItem[]>({
    url: "Courses",
    skip: !canManage,
  });
  const { data: classesData } = useGetData<ClassItem[]>({
    url: "Classes",
    skip: !canManage,
  });
  const { data: termsData } = useGetData<TermItem[]>({
    url: "Terms",
    skip: !canManage,
  });
  const { data: resolvedData, refetch: refetchResolved } =
    useGetData<ResolvedFeePlan>({
      url: `FeePlans/resolve?classId=${encodeURIComponent(resolveClassId)}`,
      id: `fee-resolve-${resolveClassId}`,
      skip: !canManage || !resolveClassId,
    });
  const [cud, { isLoading: saving }] = useCUDDataMutation();

  const plans = Array.isArray(plansData?.data) ? plansData.data : [];
  const courses = Array.isArray(coursesData?.data) ? coursesData.data : [];
  const classes = Array.isArray(classesData?.data) ? classesData.data : [];
  const terms = Array.isArray(termsData?.data) ? termsData.data : [];
  const resolved = resolvedData?.data;

  const activeCourses = useMemo(
    () => courses.filter((c) => c.isActive),
    [courses]
  );

  useEffect(() => {
    if (queryClassId) {
      setScope("class");
      setClassId(queryClassId);
      setResolveClassId(queryClassId);
    } else if (queryCourseId) {
      setScope("course");
      setCourseId(queryCourseId);
    }
  }, [queryClassId, queryCourseId]);

  async function onSave(e: FormEvent) {
    e.preventDefault();
    setMessage("");
    const value = Number(amount);
    if (!Number.isFinite(value) || value < 0) {
      setMessage("مبلغ باید صفر یا بیشتر باشد.");
      return;
    }
    const body =
      scope === "class"
        ? {
            classId: Number(classId),
            title,
            amount: value,
            currency: "IRR",
          }
        : {
            courseId: Number(courseId),
            termId: termId ? Number(termId) : null,
            title,
            amount: value,
            currency: "IRR",
          };
    const result = await cud({
      url: "FeePlans",
      method: "PUT",
      body,
      id: "All",
    });
    if ("data" in result && result.data?.isSuccess) {
      setMessage("مبلغ شهریه ذخیره شد.");
      await refetch();
      if (resolveClassId) await refetchResolved();
    } else {
      const err = "data" in result ? result.data?.error : null;
      setMessage(err || "ذخیره شهریه ناموفق بود.");
    }
  }

  if (!canManage) {
    return (
      <DashboardLayout title="شهریه">
        <p className="text-sm text-[var(--color-ink-muted)]">
          تعریف مبلغ فقط برای Staff و Director است.
        </p>
      </DashboardLayout>
    );
  }

  return (
    <DashboardLayout title="شهریه دوره و کلاس">
      <p className="mb-4 text-sm text-[var(--color-ink-muted)]">
        مبلغ به ریال (IRR). فاکتور را از صفحهٔ ثبت‌نام کلاس صادر کنید. پرداخت در فاز بعد.
      </p>

      <form
        onSubmit={onSave}
        className="mb-6 grid grid-cols-1 gap-3 rounded-xl border border-[var(--color-border)] bg-white p-4 md:grid-cols-2 lg:grid-cols-3"
      >
        <label className="flex w-full flex-col gap-1.5 text-sm">
          <span className="font-medium text-[var(--color-ink)]">محدوده</span>
          <select
            className="w-full rounded-lg border border-[var(--color-border)] bg-white px-3 py-2"
            value={scope}
            onChange={(e) => setScope(e.target.value as "course" | "class")}
          >
            <option value="course">دوره (اختیاری: ترم)</option>
            <option value="class">کلاس</option>
          </select>
        </label>
        {scope === "course" ? (
          <>
            <label className="flex w-full flex-col gap-1.5 text-sm">
              <span className="font-medium text-[var(--color-ink)]">دوره</span>
              <select
                className="w-full rounded-lg border border-[var(--color-border)] bg-white px-3 py-2"
                value={courseId}
                onChange={(e) => setCourseId(e.target.value)}
                required
              >
                <option value="">انتخاب دوره</option>
                {activeCourses.map((c) => (
                  <option key={c.id} value={c.id}>
                    {c.name} · {c.levelCode}
                  </option>
                ))}
              </select>
            </label>
            <label className="flex w-full flex-col gap-1.5 text-sm">
              <span className="font-medium text-[var(--color-ink)]">
                ترم (خالی = پیش‌فرض همه ترم‌ها)
              </span>
              <select
                className="w-full rounded-lg border border-[var(--color-border)] bg-white px-3 py-2"
                value={termId}
                onChange={(e) => setTermId(e.target.value)}
              >
                <option value="">پیش‌فرض دوره</option>
                {terms.map((t) => (
                  <option key={t.id} value={t.id}>
                    {t.name} ({t.code})
                  </option>
                ))}
              </select>
            </label>
          </>
        ) : (
          <label className="flex w-full flex-col gap-1.5 text-sm md:col-span-2">
            <span className="font-medium text-[var(--color-ink)]">کلاس</span>
            <select
              className="w-full rounded-lg border border-[var(--color-border)] bg-white px-3 py-2"
              value={classId}
              onChange={(e) => setClassId(e.target.value)}
              required
            >
              <option value="">انتخاب کلاس</option>
              {classes.map((c) => (
                <option key={c.id} value={c.id}>
                  {c.title}
                  {c.termName ? ` · ${c.termName}` : ""}
                </option>
              ))}
            </select>
          </label>
        )}
        <Input
          label="عنوان"
          value={title}
          onChange={(e) => setTitle(e.target.value)}
          placeholder="مثلاً شهریه ترم پاییز"
          required
        />
        <Input
          label="مبلغ (ریال)"
          type="number"
          min={0}
          step="1"
          value={amount}
          onChange={(e) => setAmount(e.target.value)}
          required
        />
        <div className="flex items-end">
          <Button type="submit" className="w-full" disabled={saving}>
            ذخیره مبلغ
          </Button>
        </div>
      </form>

      {message ? (
        <p className="mb-4 text-sm text-[var(--color-ink-muted)]">{message}</p>
      ) : null}

      <div className="mb-6 rounded-xl border border-[var(--color-border)] bg-white p-4">
        <h2 className="mb-3 font-semibold text-[var(--color-navy)]">
          مبلغ اعمال‌شده روی کلاس
        </h2>
        <label className="mb-3 flex max-w-md flex-col gap-1.5 text-sm">
          <span className="font-medium text-[var(--color-ink)]">کلاس</span>
          <select
            className="w-full rounded-lg border border-[var(--color-border)] bg-white px-3 py-2"
            value={resolveClassId}
            onChange={(e) => setResolveClassId(e.target.value)}
          >
            <option value="">انتخاب کلاس</option>
            {classes.map((c) => (
              <option key={c.id} value={c.id}>
                {c.title}
              </option>
            ))}
          </select>
        </label>
        {resolveClassId && resolved ? (
          <p className="text-sm">
            {resolved.exists && resolved.amount != null
              ? `${formatIrr(resolved.amount)} — ${sourceLabel(resolved.source)}`
              : sourceLabel(resolved.source)}
          </p>
        ) : (
          <p className="text-sm text-[var(--color-ink-muted)]">
            یک کلاس انتخاب کنید تا مبلغ تعریف‌شده دیده شود.
          </p>
        )}
      </div>

      {isLoading ? (
        <p className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
      ) : plans.length === 0 ? (
        <p className="text-sm text-[var(--color-ink-muted)]">
          هنوز FeePlan ذخیره نشده.
        </p>
      ) : (
        <ul className="space-y-2">
          {plans.map((plan) => (
            <li
              key={plan.id}
              className="rounded-xl border border-[var(--color-border)] bg-white p-4"
            >
              <p className="font-medium">{plan.title}</p>
              <p className="text-sm text-[var(--color-ink-muted)]">
                {formatIrr(plan.amount)} · {plan.scope === "Class" ? "کلاس" : "دوره"}
                {plan.courseName ? ` · ${plan.courseName}` : ""}
                {plan.classTitle ? ` · ${plan.classTitle}` : ""}
                {plan.termName ? ` · ${plan.termName}` : " · بدون ترم (پیش‌فرض)"}
              </p>
            </li>
          ))}
        </ul>
      )}

      <p className="mt-6 text-sm">
        <Link className="text-[var(--color-teal-dark)]" href="/dashboard/programs">
          کاتالوگ دوره
        </Link>
        {" · "}
        <Link className="text-[var(--color-teal-dark)]" href="/dashboard/classes">
          کلاس‌ها
        </Link>
      </p>
    </DashboardLayout>
  );
}
