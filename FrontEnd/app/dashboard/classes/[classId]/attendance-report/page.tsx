"use client";

import { useParams } from "next/navigation";
import { useEffect, useMemo, useState } from "react";

import ClassHead from "@components/shell/ClassHead";
import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Av, Empty, ErrorNote, Field, Icon, LoadingCards, Pill } from "@components/ui/kit";
import { useToast } from "@components/ui/overlay";
import { DateField } from "@components/ui/DateTime";
import { downloadApiFile } from "@lib/download";
import { errorText } from "@lib/errors";
import { apiGet } from "@lib/fetchJson";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import type { CertificateEligibilityItem, ClassAttendanceReport, OccurrenceAttendanceRoster, OccurrenceItem } from "@models/index";
import { useAppSelector } from "@store/index";

type Cell = { status?: string | null; note?: string | null };
type Matrix = { sessions: Array<{ id: number; seq: number; at: string }>; students: Array<{ id: number; name: string; cells: Record<number, Cell> }> };

/** Status → [letter key, background, colour, label key]. */
const CELL: Record<string, [MessageKey, string, string, MessageKey]> = {
  Present: ["attReport.letter.Present", "var(--ok-1)", "var(--ok)", "attReport.label.Present"],
  Late: ["attReport.letter.Late", "var(--warn-1)", "var(--warn)", "attReport.label.Late"],
  Absent: ["attReport.letter.Absent", "var(--bad-1)", "var(--bad)", "attReport.label.Absent"],
  Excused: ["attReport.letter.Excused", "var(--navy-1)", "var(--navy)", "attReport.label.Excused"],
};

function fromReport(r: ClassAttendanceReport): Matrix {
  const sessions = new Map<number, { id: number; seq: number; at: string }>();
  const students = new Map<number, { id: number; name: string; cells: Record<number, Cell> }>();
  for (const row of r.rows) {
    if (!sessions.has(row.occurrenceId)) sessions.set(row.occurrenceId, { id: row.occurrenceId, seq: row.sequenceNo, at: row.startsAtUtc });
    const st = students.get(row.studentUserId) ?? { id: row.studentUserId, name: row.studentName, cells: {} };
    st.cells[row.occurrenceId] = { status: row.status, note: row.note };
    students.set(row.studentUserId, st);
  }
  return { sessions: [...sessions.values()].sort((a, b) => a.at.localeCompare(b.at)), students: [...students.values()].sort((a, b) => a.name.localeCompare(b.name)) };
}

/** Teachers build the matrix from each past session's roster (the server report and CSV stay staff-only, rule P025). */
async function fromRosters(classId: number, fromUtc: string, toUtc: string): Promise<Matrix> {
  const occ = (await apiGet<OccurrenceItem[]>(`Occurrences?classId=${classId}&fromUtc=${encodeURIComponent(fromUtc)}&toUtc=${encodeURIComponent(toUtc)}`)) ?? [];
  const past = occ.filter((o) => o.status !== "Cancelled" && new Date(o.startsAtUtc).getTime() < Date.now()).sort((a, b) => a.startsAtUtc.localeCompare(b.startsAtUtc));
  const rosters = await Promise.all(past.map((o) => apiGet<OccurrenceAttendanceRoster>(`Attendance?occurrenceId=${o.id}`)));
  const students = new Map<number, { id: number; name: string; cells: Record<number, Cell> }>();
  rosters.forEach((ro, i) => {
    for (const row of ro?.rows ?? []) {
      const st = students.get(row.studentUserId) ?? { id: row.studentUserId, name: row.studentName, cells: {} };
      st.cells[past[i].id] = { status: row.status, note: row.note };
      students.set(row.studentUserId, st);
    }
  });
  return { sessions: past.map((o) => ({ id: o.id, seq: o.sequenceNo, at: o.startsAtUtc })), students: [...students.values()].sort((a, b) => a.name.localeCompare(b.name)) };
}

const isoDay = (d: Date) => d.toISOString().slice(0, 10);

export default function ClassAttendanceReportPage() {
  const { t, pct, fmtDayDate } = useI18n();
  const params = useParams<{ classId: string }>();
  const classId = Number(params?.classId ?? 0);
  const role = useAppSelector((s) => s.auth.role);
  const toast = useToast();
  const staff = hasStaffAccess(role);
  const teacher = role === "Teacher";
  const [from, setFrom] = useState(() => isoDay(new Date(Date.now() - 120 * 86_400_000)));
  const [to, setTo] = useState(() => isoDay(new Date(Date.now() + 86_400_000)));
  const fromUtc = new Date(`${from}T00:00:00`).toISOString();
  const toUtc = new Date(`${to}T23:59:59`).toISOString();
  const report = useApi<ClassAttendanceReport>(classId && staff ? `Attendance/report?classId=${classId}&fromUtc=${encodeURIComponent(fromUtc)}&toUtc=${encodeURIComponent(toUtc)}` : null, { id: `att-report-${classId}-${from}-${to}` });
  const elig = useApi<CertificateEligibilityItem[]>(classId && staff ? `Certificates/eligibility?classId=${classId}` : null, { id: `att-elig-${classId}` });
  const { run, busy } = useAction();
  const [teacherMatrix, setTeacherMatrix] = useState<Matrix | null>(null);
  const [loadingTeacher, setLoadingTeacher] = useState(false);
  const [downloading, setDownloading] = useState<string | null>(null);

  useEffect(() => {
    if (!teacher || !classId) return;
    setLoadingTeacher(true);
    void fromRosters(classId, fromUtc, toUtc).then((m) => {
      setTeacherMatrix(m);
      setLoadingTeacher(false);
    });
  }, [teacher, classId, fromUtc, toUtc]);

  const matrix = useMemo(() => (staff ? (report.data ? fromReport(report.data) : null) : teacherMatrix), [staff, report.data, teacherMatrix]);
  const eligBy = new Map((elig.data ?? []).map((e) => [e.studentUserId, e]));
  const loading = staff ? report.isLoading : loadingTeacher;

  async function download(path: string, name: string, key: string) {
    setDownloading(key);
    const failure = await downloadApiFile(path, name);
    setDownloading(null);
    if (failure) toast(errorText(failure), true);
  }
  async function issue(enrollmentId: number) {
    const r = await run<{ serialNumber?: string }>("Certificates/attendance", "POST", { enrollmentId });
    if (r.ok) {
      toast(r.data?.serialNumber ? t("attReport.issuedSerial", { serial: r.data.serialNumber }) : t("attReport.issued"));
      void elig.refetch();
    }
  }

  const rows = matrix?.students ?? [];
  const sessions = matrix?.sessions ?? [];

  return (
    <DashShell title={t("attReport.title")} back="/dashboard">
      <ClassHead classId={classId} active="attendance-report" />
      {!staff && !teacher ? (
        <Empty icon="lock" title={t("attReport.noAccess")} />
      ) : (
        <>
          <div className="flex items-center justify-between flex-wrap gap-2" style={{ alignItems: "flex-end" }}>
            <div className="flex items-center flex-wrap gap-2">
              <Field label={t("attReport.from")}>
                <DateField value={from} onChange={setFrom} style={{ height: 40, width: 160 }} />
              </Field>
              <Field label={t("attReport.to")}>
                <DateField value={to} onChange={setTo} style={{ height: 40, width: 160 }} />
              </Field>
            </div>
            {staff ? (
              <button type="button" className="btn sec sm" disabled={downloading === "csv"} onClick={() => void download(`Attendance/report.csv?classId=${classId}&fromUtc=${encodeURIComponent(fromUtc)}&toUtc=${encodeURIComponent(toUtc)}`, `attendance-class-${classId}.csv`, "csv")}>
                <Icon name="download" size="s" />
                {t("attReport.csv")}
              </button>
            ) : null}
          </div>
          {loading ? (
            <LoadingCards n={1} h={240} />
          ) : staff && report.error ? (
            <ErrorNote text={report.error} onRetry={() => void report.refetch()} />
          ) : sessions.length === 0 ? (
            <Empty icon="cal" title={t("attReport.noSessions")} />
          ) : (
            <DataTable
              rows={rows}
              rowKey={(r) => r.id}
              scroll={Math.max(640, 220 + sessions.length * 44)}
              columns={[
                {
                  header: t("attReport.colStudent"),
                  cell: (r) => (
                    <span className="flex items-center gap-2" style={{ whiteSpace: "nowrap" }}>
                      <Av name={r.name} size="s" />
                      <b className="sm">{r.name}</b>
                    </span>
                  ),
                },
                ...sessions.map((s) => ({
                  header: (
                    <span title={fmtDayDate(s.at)} className="tabular-nums">
                      {t("attReport.sessionN", { n: s.seq })}
                    </span>
                  ),
                  cell: (r: Matrix["students"][number]) => {
                    const c = r.cells[s.id];
                    const k = c?.status ? CELL[String(c.status)] : null;
                    return k ? (
                      <span title={`${t(k[3])} · ${fmtDayDate(s.at)}${c?.note ? ` · ${c.note}` : ""}`} style={{ display: "inline-grid", placeItems: "center", width: 30, height: 30, borderRadius: 8, background: k[1], color: k[2], fontWeight: 700, fontSize: 13 }}>
                        {t(k[0])}
                      </span>
                    ) : (
                      <span className="faint" title={t("attReport.notMarked")}>
                        —
                      </span>
                    );
                  },
                })),
                {
                  header: t("attReport.colAttendance"),
                  end: true,
                  cell: (r) => {
                    const marked = sessions.filter((s) => r.cells[s.id]?.status);
                    const ok = marked.filter((s) => ["Present", "Excused", "Late"].includes(String(r.cells[s.id]?.status))).length;
                    return <b className="tabular-nums">{marked.length ? pct(Math.round((ok / sessions.length) * 100)) : "—"}</b>;
                  },
                },
                ...(staff
                  ? [
                      {
                        header: t("attReport.colCertificate"),
                        cell: (r: Matrix["students"][number]) => {
                          const e = eligBy.get(r.id);
                          if (!e) return <span className="faint">—</span>;
                          if (e.certificateId)
                            return (
                              <button type="button" className="btn ghost xs" disabled={downloading === `c${e.certificateId}`} onClick={() => void download(`Certificates/${e.certificateId}/certificate.pdf`, `certificate-${e.serialNumber ?? e.certificateId}.pdf`, `c${e.certificateId}`)}>
                                <Icon name="award" size="s" />
                                <span className="tabular-nums ltr">{e.serialNumber ?? "PDF"}</span>
                              </button>
                            );
                          return e.eligible ? (
                            <button type="button" className="btn soft xs" disabled={busy} onClick={() => void issue(e.enrollmentId)}>
                              {t("attReport.issue")}
                            </button>
                          ) : (
                            <Pill tone="out">{pct(Math.round(e.attendancePercent))}</Pill>
                          );
                        },
                      },
                    ]
                  : []),
              ]}
            />
          )}
          <div className="flex items-center flex-wrap gap-6 xs mut">
            {Object.entries(CELL).map(([k, [l, bg, fg, label]]) => (
              <span key={k} className="flex items-center gap-1">
                <span style={{ display: "inline-grid", placeItems: "center", width: 22, height: 22, borderRadius: 6, background: bg, color: fg, fontWeight: 700 }}>{t(l)}</span>
                {t(label)}
              </span>
            ))}
            {!staff ? <span>{t("attReport.staffIssues")}</span> : null}
          </div>
        </>
      )}
    </DashShell>
  );
}
