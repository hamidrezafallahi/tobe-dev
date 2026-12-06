"use client";

import ResponsiveList from "@components/ui/ResponsiveList";
import { useParams } from "next/navigation";
import { useEffect, useState, type FormEvent } from "react";

import DashShell from "@components/shell/DashShell";
import { Av, Bar, Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Seg } from "@components/ui/kit";
import { Modal } from "@components/ui/overlay";
import { apiGet } from "@lib/fetchJson";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import { ATTENDANCE_STATUSES, ATTENDANCE_STATUS_KEYS, type AttendanceStatus, type AttendanceSuggestions, type OccurrenceAttendanceRoster } from "@models/index";
import { useAppSelector } from "@store/index";

/** Confirm attendance for one session; the live-class suggestion fills it in one tap (manual marks are never overwritten). */
export default function OccurrenceAttendancePage() {
  const { t, num, fmtFullDate, fmtTimeRange, fmtWeekday } = useI18n();
  const label = (s?: string | null) => (s ? (ATTENDANCE_STATUS_KEYS[s as AttendanceStatus] ? t(ATTENDANCE_STATUS_KEYS[s as AttendanceStatus]) : s) : "—");
  const params = useParams<{ occurrenceId: string }>();
  const occurrenceId = Number(params?.occurrenceId ?? 0);
  const role = useAppSelector((s) => s.auth.role);
  const canMark = role === "Teacher" || hasStaffAccess(role);
  const roster = useApi<OccurrenceAttendanceRoster>(occurrenceId && canMark ? `Attendance?occurrenceId=${occurrenceId}` : null, { id: `attendance-${occurrenceId}` });
  const { run, busy } = useAction();
  const [sugg, setSugg] = useState<AttendanceSuggestions | null>(null);
  const [note, setNote] = useState<{ studentUserId: number; name: string; status: string; text: string } | null>(null);
  const [pending, setPending] = useState<number | null>(null);

  useEffect(() => {
    if (!occurrenceId || !canMark) return;
    void apiGet<AttendanceSuggestions>(`Attendance/suggestions?occurrenceId=${occurrenceId}`).then(setSugg);
  }, [occurrenceId, canMark]);

  const data = roster.data;
  const rows = data?.rows ?? [];
  const byStudent = new Map((sugg?.rows ?? []).map((r) => [r.studentUserId, r]));
  const total = sugg?.sessionDurationSeconds ?? 0;
  const summary = (sugg?.rows ?? []).reduce<Record<string, number>>((acc, r) => ({ ...acc, [r.suggestedStatus]: (acc[r.suggestedStatus] ?? 0) + 1 }), {});
  const applicable = (sugg?.rows ?? []).filter((r) => r.willApply).length;
  const marked = rows.filter((r) => r.status).length;

  async function mark(studentUserId: number, status: string, text?: string | null) {
    setPending(studentUserId);
    const r = await run("Attendance", "PUT", { occurrenceId, studentUserId, status, note: text ?? undefined }, undefined);
    setPending(null);
    if (r.ok) void roster.refetch();
  }
  async function acceptAll() {
    const r = await run<{ appliedCount?: number; skippedManualCount?: number }>("Attendance/confirm-suggestions", "POST", { occurrenceId });
    if (r.ok) {
      void roster.refetch();
      void apiGet<AttendanceSuggestions>(`Attendance/suggestions?occurrenceId=${occurrenceId}`).then(setSugg);
    }
  }
  async function saveNote(e: FormEvent) {
    e.preventDefault();
    if (!note) return;
    await mark(note.studentUserId, note.status, note.text.trim() || null);
    setNote(null);
  }

  return (
    <DashShell title={t("attendance.title")} back="/dashboard/calendar">
      <PageHead
        title={t("attendance.title")}
        sub={data ? `${data.classTitle ?? ""} · ${fmtWeekday(data.startsAtUtc)} ${fmtFullDate(data.startsAtUtc)} · ${fmtTimeRange(data.startsAtUtc, data.endsAtUtc)}` : undefined}
        crumbs={[[t("attendance.calendar"), "/dashboard/calendar"], [data?.classTitle ?? t("attendance.session")]]}
      />
      {!canMark ? (
        <Empty icon="lock" title={t("attendance.noAccess")} />
      ) : roster.isLoading ? (
        <LoadingCards n={2} />
      ) : roster.error ? (
        <ErrorNote text={roster.error} onRetry={() => void roster.refetch()} />
      ) : rows.length === 0 ? (
        <Empty icon="users" title={t("attendance.empty")} />
      ) : (
        <>
          {sugg && sugg.rows.length ? (
            <div className="note flex items-center gap-3 flex-wrap">
              <Icon name="sparkle" />
              <span className="sm min-w-0 flex-1" style={{ minWidth: 220 }}>
                {t("attendance.suggestion")}{" "}
                <b>
                  {Object.entries(summary)
                    .map(([s, n]) => `${num(n)} ${label(s)}`)
                    .join(t("fmt.listSep"))}
                </b>
                {t("attendance.rule")} {applicable < sugg.rows.length ? t("attendance.manualKept") : ""}
              </span>
              <button type="button" className="btn pri sm" disabled={busy || applicable === 0} onClick={() => void acceptAll()}>
                {applicable ? t("attendance.acceptN", { count: applicable }) : t("attendance.allDone")}
              </button>
            </div>
          ) : (
            <div className="note navy">
              <Icon name="info" />
              <span className="sm">{t("attendance.noLive")}</span>
            </div>
          )}

          <div className="card flex flex-col gap-3" style={{ padding: "6px 18px" }}>
            <ResponsiveList>{rows.map((r) => {
              const s = byStudent.get(r.studentUserId);
              const minutes = s ? Math.round(s.presentSeconds / 60) : null;
              return (
                <div key={r.studentUserId} className="flex items-center flex-wrap gap-4" style={{ padding: "14px 0", borderBottom: "1px solid var(--line-2)" }}>
                  <span className="flex items-center gap-2" style={{ minWidth: 150, flex: 1 }}>
                    <Av name={r.studentName} size="s" />
                    <span className="flex flex-col gap-3" style={{ gap: 0 }}>
                      <b className="sm">{r.studentName}</b>
                      {r.status && r.source != null ? <span className="xs faint">{String(r.source) === "Manual" || String(r.source) === "0" ? t("attendance.manual") : t("attendance.fromLive")}</span> : null}
                    </span>
                  </span>
                  <span className="flex flex-col gap-1" style={{ minWidth: 160, flex: 1 }}>
                    {s && total ? (
                      <span className="flex items-center gap-2">
                        <Bar value={(s.presentSeconds / total) * 100} tone={s.presentSeconds < s.thresholdSeconds ? "warn" : ""} small />
                        <span className="xs tabular-nums mut" style={{ whiteSpace: "nowrap" }}>
                          {t("attendance.minutesOf", { present: minutes ?? 0, total: Math.round(total / 60) })}
                        </span>
                      </span>
                    ) : null}
                    {s ? <span className="xs faint">{t("attendance.suggested", { status: label(s.suggestedStatus) })}</span> : null}
                  </span>
                  <Seg<string>
                    items={ATTENDANCE_STATUSES.map((st) => ({ value: st, label: t(ATTENDANCE_STATUS_KEYS[st]) }))}
                    value={String(r.status ?? "")}
                    onChange={(v) => void mark(r.studentUserId, v, r.note)}
                    label={t("attendance.rowLabel", { name: r.studentName })}
                  />
                  <button type="button" className="btn ghost sm ic" disabled={!r.status || pending === r.studentUserId} aria-label={t("attendance.noteFor", { name: r.studentName })} title={r.note ?? t("attendance.note")} onClick={() => setNote({ studentUserId: r.studentUserId, name: r.studentName, status: String(r.status), text: r.note ?? "" })} style={r.note ? { color: "var(--teal-7)" } : undefined}>
                    <Icon name="note" size="s" />
                  </button>
                </div>
              );
            })}</ResponsiveList>
          </div>
          <div className="flex items-center justify-between flex-wrap gap-2">
            <span className="sm mut">
              {t("attendance.markedOf", { marked, total: rows.length })}
            </span>
            <span className="xs mut">{t("attendance.autosave")}</span>
          </div>
        </>
      )}

      <Modal
        open={note !== null}
        onClose={() => setNote(null)}
        title={t("attendance.noteTitle", { name: note?.name ?? "" })}
        footer={
          <>
            <button type="button" className="btn ghost" onClick={() => setNote(null)}>
              {t("common.cancel")}
            </button>
            <button type="submit" form="note-form" className="btn pri" disabled={busy}>
              {t("common.save")}
            </button>
          </>
        }
      >
        {note ? (
          <form id="note-form" onSubmit={(e) => void saveNote(e)}>
            <Field label={t("attendance.note")} hint={t("attendance.noteHint")}>
              <textarea className="inp" rows={3} value={note.text} onChange={(e) => setNote({ ...note, text: e.target.value })} maxLength={500} autoFocus />
            </Field>
          </form>
        ) : null}
      </Modal>
    </DashShell>
  );
}
