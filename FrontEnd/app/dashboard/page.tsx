"use client";

import Link from "next/link";

import Badge from "@components/atoms/Badge";
import Button from "@components/atoms/Button";
import DashboardLayout from "@components/templates/DashboardLayout";
import type { ClassItem } from "@models/index";
import { useGetData } from "@services/apiService";
import { hasStaffAccess } from "@lib/utils";
import { useAppSelector } from "@store/index";

const sampleClasses: ClassItem[] = [
  {
    id: "c1",
    title: "Conversation Club",
    level: "B1",
    teacherName: "مدرس نمونه",
    studentCount: 8,
    isLive: true,
    sessionId: "demo-session",
  },
  {
    id: "c2",
    title: "Grammar Intensive",
    level: "B2",
    teacherName: "مدرس نمونه",
    studentCount: 12,
    isLive: false,
  },
];

export default function DashboardPage() {
  const role = useAppSelector((s) => s.auth.role);
  const { data } = useGetData<ClassItem[]>({ url: "Classes/mine" });
  const classes =
    Array.isArray(data?.data) && data.data.length > 0
      ? data.data
      : sampleClasses;

  return (
    <DashboardLayout title="داشبورد">
      <p className="mb-4 text-sm text-[var(--color-ink-muted)]">
        نقش فعلی: <Badge tone="navy">{role || "Guest"}</Badge>
      </p>

      {hasStaffAccess(role) ? (
        <div className="mb-6 grid gap-3 sm:grid-cols-3">
          {[
            { href: "/dashboard/users", label: "مدیریت کاربران" },
            { href: "/dashboard/classes", label: "مدیریت کلاس‌ها" },
            { href: "/dashboard/library", label: "آپلود کتابخانه" },
          ].map((item) => (
            <Link
              key={item.href}
              href={item.href}
              className="rounded-xl border border-[var(--color-border)] bg-white p-4 text-sm font-medium text-[var(--color-navy)] hover:border-[var(--color-teal)]"
            >
              {item.label}
            </Link>
          ))}
        </div>
      ) : null}

      <div className="space-y-3">
        <h2 className="font-semibold text-[var(--color-ink)]">کلاس‌های من</h2>
        {classes.map((cls) => (
          <div
            key={cls.id}
            className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[var(--color-border)] bg-white p-4"
          >
            <div>
              <p className="font-medium">{cls.title}</p>
              <p className="text-sm text-[var(--color-ink-muted)]">
                {cls.level} · {cls.teacherName}
                {typeof cls.studentCount === "number"
                  ? ` · ${cls.studentCount} نفر`
                  : ""}
              </p>
            </div>
            <div className="flex items-center gap-2">
              {cls.isLive ? <Badge tone="teal">زنده</Badge> : null}
              {cls.sessionId ? (
                <Link href={`/classroom/${cls.sessionId}`}>
                  <Button size="sm">
                    {role === "Teacher" || hasStaffAccess(role)
                      ? "ورود به کلاس / مدیریت جلسه"
                      : "پیوستن به جلسه"}
                  </Button>
                </Link>
              ) : (
                <Button size="sm" variant="outline" disabled>
                  جلسه‌ای باز نیست
                </Button>
              )}
            </div>
          </div>
        ))}
      </div>
    </DashboardLayout>
  );
}
