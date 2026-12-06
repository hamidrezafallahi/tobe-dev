"use client";

import { useState } from "react";

import DashShell from "@components/shell/DashShell";
import { Empty, PageHead, Tabs } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";
import { hasStaffAccess } from "@lib/utils";
import { useAppSelector } from "@store/index";
import SurveyConfiguration from "./SurveyConfiguration";
import SurveyResults from "./SurveyResults";
import SurveyStudentForm from "./SurveyStudentForm";

type StaffTab = "configuration" | "results";

export default function SurveyPage({ classId, sessionId }: { classId: string; sessionId?: string }) {
  const { t } = useI18n();
  const role = useAppSelector(s => s.auth.role);
  const staff = hasStaffAccess(role);
  const [tab, setTab] = useState<StaffTab>("configuration");
  return (
    <DashShell title={t("surveys.title")}>
      <PageHead title={t("surveys.title")} />
      {staff ? <Tabs<StaffTab> items={[
        { value: "configuration", label: t("surveys.configuration") }, { value: "results", label: t("surveys.results") },
      ]} value={tab} onChange={setTab} label={t("surveys.title")} /> : null}
      {role === "Student" ? <SurveyStudentForm classId={classId} sessionId={sessionId} /> :
        staff && tab === "configuration" ? <SurveyConfiguration classId={classId} /> :
        staff || role === "Teacher" ? <SurveyResults classId={classId} /> :
        <Empty icon="lock" title={t("surveys.title")} />}
    </DashShell>
  );
}
