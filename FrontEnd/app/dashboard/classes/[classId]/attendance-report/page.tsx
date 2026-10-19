"use client";

import { useParams } from "next/navigation";
import { useEffect, useMemo, useState } from "react";

import ClassHead from "@components/shell/ClassHead";
import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Av, Empty, ErrorNote, Field, Icon, LoadingCards, Pill } from "@components/ui/kit";
import { useToast } from "@components/ui/overlay";
import { dayDateFa, fa, pct } from "@lib/fa";
import { downloadApiFile } from "@lib/download";
import { apiGet } from "@lib/fetchJson";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import type { CertificateEligibilityItem, ClassAttendanceReport, OccurrenceAttendanceRoster, OccurrenceItem } from "@models/index";
import { useAppSelector } from "@store/index";

type Cell = { status?: string | null; note?: string | null };
type Matrix = { sessions: Array<{ id: number; seq: number; at: string }>; students: Array<{ id: number; name: string; cells: Record<number, Cell> }> };

const CELL: Record<string, [string, string, string, string]> = {
  Present: ["ح", "var(--ok-1)", "var(--ok)", "حاضر"],
  Late: ["ت", "var(--warn-1)", "var(--warn)", "با تأخیر"],
  Absent: ["غ", "var(--bad-1)", "var(--bad)", "غایب"],
  Excused: ["م", "var(--navy-1)", "var(--navy)", "غیبت موجه"],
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
    const ok = await downloadApiFile(path, name);
    setDownloading(null);
    if (!ok) toast("دانلود ممکن نشد.", true);
  }
  async function issue(enrollmentId: number) {
    const r = await run<{ serialNumber?: string }>("Certificates/attendance", "POST", { enrollmentId });
    if (r.ok) {
      toast(r.data?.serialNumber ? `گواهی حضور صادر شد: ${r.data.serialNumber}` : "گواهی حضور صادر شد");
      void elig.refetch();
    }
  }

  const rows = matrix?.students ?? [];
  const sessions = matrix?.sessions ?? [];

  return (
    <DashShell title="گزارش حضور" back="/dashboard">
      <ClassHead classId={classId} active="attendance-report" />
      {!staff && !teacher ? (
        <Empty icon="lock" title="گزارش حضور برای استاد و پذیرش است" />
      ) : (
        <>
          <div className="row between wrap-r gap-s" style={{ alignItems: "flex-end" }}>
            <div className="row wrap-r gap-s">
              <Field label="از">
                <input className="inp ltr" type="date" value={from} onChange={(e) => setFrom(e.target.value)} style={{ height: 40, width: 160 }} />
              </Field>
              <Field label="تا">
                <input className="inp ltr" type="date" value={to} onChange={(e) => setTo(e.target.value)} style={{ height: 40, width: 160 }} />
              </Field>
            </div>
            {staff ? (
              <button type="button" className="btn sec sm" disabled={downloading === "csv"} onClick={() => void download(`Attendance/report.csv?classId=${classId}&fromUtc=${encodeURIComponent(fromUtc)}&toUtc=${encodeURIComponent(toUtc)}`, `attendance-class-${classId}.csv`, "csv")}>
                <Icon name="download" size="s" />
                خروجی CSV
              </button>
            ) : null}
          </div>
          {loading ? (
            <LoadingCards n={1} h={240} />
          ) : staff && report.error ? (
            <ErrorNote onRetry={() => void report.refetch()} />
          ) : sessions.length === 0 ? (
            <Empty icon="cal" title="در این بازه جلسه‌ای برگزار نشده است" />
          ) : (
            <DataTable
              rows={rows}
              rowKey={(r) => r.id}
              scroll={Math.max(640, 220 + sessions.length * 44)}
              columns={[
                {
                  header: "زبان‌آموز",
                  cell: (r) => (
                    <span className="row gap-s" style={{ whiteSpace: "nowrap" }}>
                      <Av name={r.name} size="s" />
                      <b className="sm">{r.name}</b>
                    </span>
                  ),
                },
                ...sessions.map((s) => ({
                  header: (
                    <span title={dayDateFa(s.at)} className="num">
                      ج{fa(s.seq)}
                    </span>
                  ),
                  cell: (r: Matrix["students"][number]) => {
                    const c = r.cells[s.id];
                    const k = c?.status ? CELL[String(c.status)] : null;
                    return k ? (
                      <span title={`${k[3]} · ${dayDateFa(s.at)}${c?.note ? ` · ${c.note}` : ""}`} style={{ display: "inline-grid", placeItems: "center", width: 30, height: 30, borderRadius: 8, background: k[1], color: k[2], fontWeight: 700, fontSize: 13 }}>
                        {k[0]}
                      </span>
                    ) : (
                      <span className="faint" title="ثبت نشده">
                        —
                      </span>
                    );
                  },
                })),
                {
                  header: "حضور",
                  end: true,
                  cell: (r) => {
                    const marked = sessions.filter((s) => r.cells[s.id]?.status);
                    const ok = marked.filter((s) => ["Present", "Excused", "Late"].includes(String(r.cells[s.id]?.status))).length;
                    return <b className="num">{marked.length ? pct(Math.round((ok / sessions.length) * 100)) : "—"}</b>;
                  },
                },
                ...(staff
                  ? [
                      {
                        header: "گواهی حضور",
                        cell: (r: Matrix["students"][number]) => {
                          const e = eligBy.get(r.id);
                          if (!e) return <span className="faint">—</span>;
                          if (e.certificateId)
                            return (
                              <button type="button" className="btn ghost xs" disabled={downloading === `c${e.certificateId}`} onClick={() => void download(`Certificates/${e.certificateId}/certificate.pdf`, `certificate-${e.serialNumber ?? e.certificateId}.pdf`, `c${e.certificateId}`)}>
                                <Icon name="award" size="s" />
                                <span className="num ltr">{e.serialNumber ?? "PDF"}</span>
                              </button>
                            );
                          return e.eligible ? (
                            <button type="button" className="btn soft xs" disabled={busy} onClick={() => void issue(e.enrollmentId)}>
                              صدور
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
          <div className="row wrap-r gap-l xs mut">
            {Object.entries(CELL).map(([k, [l, bg, fg, t]]) => (
              <span key={k} className="row gap-xs">
                <span style={{ display: "inline-grid", placeItems: "center", width: 22, height: 22, borderRadius: 6, background: bg, color: fg, fontWeight: 700 }}>{l}</span>
                {t}
              </span>
            ))}
            {!staff ? <span>خروجی CSV و گواهی‌ها را پذیرش صادر می‌کند.</span> : null}
          </div>
        </>
      )}
    </DashShell>
  );
}
