"use client";

import { useRouter } from "next/navigation";
import { useEffect } from "react";

import StaffHome from "@components/dash/StaffHome";
import StudentHome from "@components/dash/StudentHome";
import TeacherHome from "@components/dash/TeacherHome";
import DashShell, { shellRole } from "@components/shell/DashShell";
import { LoadingCards } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";
import { useAppSelector } from "@store/index";
import { useAuthReady } from "@store/provider";

export default function DashboardPage() {
  const { t } = useI18n();
  const ready = useAuthReady();
  const router = useRouter();
  const rawRole = useAppSelector((s) => s.auth.role);
  const role = shellRole(rawRole);

  useEffect(() => {
    if (ready && role === "dev") router.replace("/dashboard/session-quality");
  }, [ready, role, router]);

  return (
    <DashShell title={t(`dashHome.title.${role}`)}>
      {!ready || role === "dev" ? <LoadingCards n={4} /> : role === "student" ? <StudentHome /> : role === "teacher" ? <TeacherHome /> : <StaffHome />}
    </DashShell>
  );
}
