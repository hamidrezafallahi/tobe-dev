"use client";

import { useRouter } from "next/navigation";
import { useEffect } from "react";

import StaffHome from "@components/dash/StaffHome";
import StudentHome from "@components/dash/StudentHome";
import TeacherHome from "@components/dash/TeacherHome";
import DashShell, { shellRole } from "@components/shell/DashShell";
import { LoadingCards } from "@components/ui/kit";
import { useAppSelector } from "@store/index";
import { useAuthReady } from "@store/provider";

const TITLE = { student: "خانه", teacher: "کلاس‌های من", staff: "نمای کلی", director: "نمای کلی", dev: "ابزار فنی" } as const;

export default function DashboardPage() {
  const ready = useAuthReady();
  const router = useRouter();
  const rawRole = useAppSelector((s) => s.auth.role);
  const role = shellRole(rawRole);

  useEffect(() => {
    if (ready && role === "dev") router.replace("/dashboard/session-quality");
  }, [ready, role, router]);

  return (
    <DashShell title={TITLE[role]}>
      {!ready || role === "dev" ? <LoadingCards n={4} /> : role === "student" ? <StudentHome /> : role === "teacher" ? <TeacherHome /> : <StaffHome />}
    </DashShell>
  );
}
