"use client";

import Link from "next/link";
import { useMemo, useState } from "react";

import Badge from "@components/atoms/Badge";
import Button from "@components/atoms/Button";
import DashboardLayout from "@components/templates/DashboardLayout";
import {
  dayKeyLocal,
  formatOccurrenceDayFa,
  formatOccurrenceTimeFa,
  isOccurrenceJoinDay,
} from "@lib/occurrenceJoin";
import { canOpenLiveSession, hasStaffAccess } from "@lib/utils";
import type { OccurrenceItem } from "@models/index";
import { useCUDDataMutation, useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

type MyClassApi = {
  id: number;
  title: string;
};

type LiveSession = {
  id: number;
  classId: number;
  status: string;
};

type ApiSchedule = {
  id: number;
  classId?: number;
  ClassId?: number;
};

function scheduleClassId(row: ApiSchedule): number {
  return Number(row.classId ?? row.ClassId);
}

function windowParams(): { fromUtc: string; toUtc: string } {
  const from = new Date();
  from.setUTCHours(0, 0, 0, 0);
  const to = new Date(from);
  to.setUTCDate(to.getUTCDate() + 28);
  return { fromUtc: from.toISOString(), toUtc: to.toISOString() };
}

function normalizeOccurrence(raw: Record<string, unknown>): OccurrenceItem {
  return {
    id: Number(raw.id ?? raw.Id),
    classId: Number(raw.classId ?? raw.ClassId),
    classTitle: (raw.classTitle ?? raw.ClassTitle) as string | null | undefined,
    startsAtUtc: String(raw.startsAtUtc ?? raw.StartsAtUtc),
    endsAtUtc: String(raw.endsAtUtc ?? raw.EndsAtUtc),
    sequenceNo: Number(raw.sequenceNo ?? raw.SequenceNo ?? 0),
    sourceScheduleId: (raw.sourceScheduleId ?? raw.SourceScheduleId) as
      | number
      | null
      | undefined,
    status: String(raw.status ?? raw.Status ?? "Scheduled"),
    liveSessionId: (raw.liveSessionId ?? raw.LiveSessionId) as
      | number
      | null
      | undefined,
    titleOverride: (raw.titleOverride ?? raw.TitleOverride) as
      | string
      | null
      | undefined,
    isMakeup: Boolean(raw.isMakeup ?? raw.IsMakeup),
  };
}

export default function DashboardCalendarPage() {
  const role = useAppSelector((s) => s.auth.role);
  const canGenerate =
    role === "Teacher" || hasStaffAccess(role);
  const canMarkAttendance =
    role === "Teacher" || hasStaffAccess(role);
  const canOpenSession = canOpenLiveSession(role);
  const { fromUtc, toUtc } = useMemo(() => windowParams(), []);
  const occUrl = `Occurrences/mine?fromUtc=${encodeURIComponent(fromUtc)}&toUtc=${encodeURIComponent(toUtc)}`;

  const { data, isLoading, isError, refetch } = useGetData<OccurrenceItem[]>({
    url: occUrl,
    id: "mine-calendar",
  });
  const { data: classesData } = useGetData<MyClassApi[]>({
    url: "Classes/mine",
    skip: !canGenerate,
  });
  const { data: schedData } = useGetData<ApiSchedule[]>({
    url: "Schedules",
    skip: !canGenerate,
  });
  const { data: liveData, refetch: refetchLive } = useGetData<LiveSession[]>({
    url: "LiveSessions/active",
  });
  const [cud] = useCUDDataMutation();

  const [busyKey, setBusyKey] = useState<string | null>(null);
  const [message, setMessage] = useState("");

  const occurrences = useMemo(() => {
    const raw = Array.isArray(data?.data) ? data.data : [];
    return raw
      .map((item) =>
        normalizeOccurrence(item as unknown as Record<string, unknown>)
      )
      .filter((o) => o.status !== "Cancelled")
      .sort(
        (a, b) =>
          new Date(a.startsAtUtc).getTime() - new Date(b.startsAtUtc).getTime()
      );
  }, [data]);

  const lives = Array.isArray(liveData?.data) ? liveData.data : [];
  const classes = Array.isArray(classesData?.data) ? classesData.data : [];
  const classIdsWithSchedule = useMemo(() => {
    const rows = Array.isArray(schedData?.data) ? schedData.data : [];
    return new Set(
      rows.map(scheduleClassId).filter((id) => Number.isFinite(id) && id > 0)
    );
  }, [schedData]);
  const classesToGenerate = useMemo(
    () => classes.filter((cls) => classIdsWithSchedule.has(Number(cls.id))),
    [classes, classIdsWithSchedule]
  );

  const grouped = useMemo(() => {
    const map = new Map<string, OccurrenceItem[]>();
    for (const occ of occurrences) {
      const key = dayKeyLocal(occ.startsAtUtc);
      const list = map.get(key) ?? [];
      list.push(occ);
      map.set(key, list);
    }
    return Array.from(map.entries());
  }, [occurrences]);

  function resolveLiveSessionId(occ: OccurrenceItem): number | null {
    if (occ.liveSessionId != null && Number.isFinite(Number(occ.liveSessionId))) {
      return Number(occ.liveSessionId);
    }
    const open = lives.find((s) => Number(s.classId) === Number(occ.classId));
    return open?.id ?? null;
  }

  async function generateFourWeeks() {
    if (!canGenerate) return;
    setMessage("");
    setBusyKey("generate");
    try {
      const res = await cud({
        url: "Occurrences/generate-mine",
        method: "POST",
        body: { weeksAhead: 4 },
      }).unwrap();
      await refetch();

      const payload = (res.data ?? {}) as Record<string, unknown>;
      const created = Number(payload.createdCount ?? payload.CreatedCount ?? 0);
      const skipped = Number(
        payload.classesSkippedNoSchedule ?? payload.ClassesSkippedNoSchedule ?? 0
      );
      const skippedTitlesRaw =
        payload.skippedClassTitles ?? payload.SkippedClassTitles;
      const skippedTitles = Array.isArray(skippedTitlesRaw)
        ? skippedTitlesRaw.map(String).filter(Boolean)
        : [];

      const parts: string[] = [];
      if (created > 0) {
        parts.push(`${created} جلسهٔ جدید ساخته شد.`);
      } else if (skipped > 0 && created === 0) {
        parts.push("جلسه‌ای ساخته نشد چون کلاس‌ها برنامهٔ هفتگی ندارند.");
      } else {
        parts.push("تقویم به‌روز است (جلسهٔ جدیدی اضافه نشد).");
      }
      if (skipped > 0) {
        const names =
          skippedTitles.length > 0 ? skippedTitles.join("، ") : `${skipped} کلاس`;
        parts.push(
          `بدون برنامه (رد شد): ${names}. از «برنامه زمانی» روز و ساعت ثبت کنید.`
        );
      }
      setMessage(parts.join(" "));
    } catch {
      setMessage(
        "تولید جلسات ناموفق بود. اول در «برنامه زمانی» برای کلاس روز و ساعت ثبت کنید."
      );
    } finally {
      setBusyKey(null);
    }
  }

  async function joinOrOpen(occ: OccurrenceItem) {
    setMessage("");
    const existing = resolveLiveSessionId(occ);
    if (existing != null) {
      window.location.href = `/classroom/${existing}`;
      return;
    }

    if (!canOpenSession) {
      setMessage("جلسه هنوز توسط مدرس باز نشده است.");
      return;
    }

    setBusyKey(`join-${occ.id}`);
    try {
      const res = await cud({
        url: "LiveSessions/open",
        method: "POST",
        body: { classId: Number(occ.classId), occurrenceId: Number(occ.id) },
      }).unwrap();

      if (res.isSuccess && res.data) {
        const session = res.data as LiveSession & { Id?: number };
        const id = session.id ?? session.Id;
        if (id != null) {
          window.location.href = `/classroom/${Number(id)}`;
          return;
        }
      }

      const refreshed = await refetchLive();
      const list = Array.isArray(refreshed.data?.data)
        ? (refreshed.data.data as LiveSession[])
        : [];
      const open = list.find((s) => Number(s.classId) === Number(occ.classId));
      if (open?.id != null) {
        window.location.href = `/classroom/${open.id}`;
        return;
      }
      setMessage(res.error || "باز کردن جلسه ناموفق بود.");
    } catch {
      setMessage("خطا در باز کردن جلسه.");
    } finally {
      setBusyKey(null);
    }
  }

  return (
    <DashboardLayout title="تقویم جلسات">
      <p className="mb-4 text-sm text-[var(--color-ink-muted)]">
        جلسات چهار هفتهٔ آینده بر اساس Occurrence. دکمهٔ پیوستن فقط برای جلسهٔ
        امروز (یا در حال برگزاری / تا ۳۰ دقیقه دیگر) فعال است.
      </p>

      {canGenerate ? (
        <div className="mb-4 flex flex-wrap items-center gap-3">
          <Button
            size="sm"
            variant="outline"
            disabled={busyKey === "generate" || classes.length === 0}
            onClick={() => void generateFourWeeks()}
          >
            {busyKey === "generate" ? "در حال تولید…" : "تولید / به‌روزرسانی ۴ هفته"}
          </Button>
          {classes.length === 0 ? (
            <span className="text-sm text-[var(--color-ink-muted)]">
              کلاسی برای تولید جلسه نیست.
            </span>
          ) : classesToGenerate.length === 0 ? (
            <span className="text-sm text-[var(--color-ink-muted)]">
              اول در{" "}
              <Link href="/dashboard/schedules" className="underline">
                برنامه زمانی
              </Link>{" "}
              یک روز و ساعت برای کلاس ثبت کنید.
            </span>
          ) : null}
        </div>
      ) : null}

      {message ? (
        <p className="mb-4 text-sm text-[var(--color-navy)]">{message}</p>
      ) : null}

      {isLoading ? (
        <p className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
      ) : isError ? (
        <p className="text-sm text-[var(--color-danger)]">
          دریافت تقویم ناموفق بود.
        </p>
      ) : grouped.length === 0 ? (
        <p className="text-sm text-[var(--color-ink-muted)]">
          جلسه‌ای در چهار هفتهٔ آینده ثبت نشده است
          {canGenerate
            ? classesToGenerate.length === 0
              ? " — ابتدا در برنامه زمانی یک برنامهٔ هفتگی بسازید، بعد تولید را بزنید."
              : " — دکمهٔ تولید را بزنید."
            : "."}
        </p>
      ) : (
        <div className="space-y-6">
          {grouped.map(([dayKey, items]) => (
            <section key={dayKey}>
              <h2 className="mb-2 font-semibold text-[var(--color-ink)]">
                {formatOccurrenceDayFa(items[0].startsAtUtc)}
              </h2>
              <div className="space-y-2 rounded-2xl border border-[var(--color-border)] bg-white p-3">
                {items.map((occ) => {
                  const joinDay = isOccurrenceJoinDay(
                    occ.startsAtUtc,
                    occ.endsAtUtc
                  );
                  const liveId = resolveLiveSessionId(occ);
                  const title =
                    occ.titleOverride?.trim() ||
                    occ.classTitle ||
                    `کلاس ${occ.classId}`;

                  return (
                    <div
                      key={occ.id}
                      className="flex flex-wrap items-center justify-between gap-3 border-b border-[var(--color-border)] py-3 last:border-b-0"
                    >
                      <div>
                        <p className="font-medium text-[var(--color-ink)]">
                          {title}
                          {occ.isMakeup ? (
                            <Badge tone="amber" className="ms-2">
                              جبرانی
                            </Badge>
                          ) : null}
                        </p>
                        <p className="text-sm text-[var(--color-ink-muted)]">
                          {formatOccurrenceTimeFa(occ.startsAtUtc)} –{" "}
                          {formatOccurrenceTimeFa(occ.endsAtUtc)}
                          {" · "}
                          جلسه #{occ.sequenceNo}
                          {" · "}
                          {occ.status}
                        </p>
                      </div>
                      <div className="flex items-center gap-2">
                        {canMarkAttendance ? (
                          <Link href={`/dashboard/attendance/${occ.id}`}>
                            <Button size="sm" variant="outline">
                              حضور
                            </Button>
                          </Link>
                        ) : null}
                        {liveId != null ? (
                          <Badge tone="teal">زنده</Badge>
                        ) : null}
                        {joinDay ? (
                          liveId != null ? (
                            <Link href={`/classroom/${liveId}`}>
                              <Button size="sm">پیوستن</Button>
                            </Link>
                          ) : canOpenSession ? (
                            <Button
                              size="sm"
                              disabled={busyKey === `join-${occ.id}`}
                              onClick={() => void joinOrOpen(occ)}
                            >
                              {busyKey === `join-${occ.id}`
                                ? "…"
                                : "باز کردن و پیوستن"}
                            </Button>
                          ) : (
                            <Button size="sm" variant="outline" disabled>
                              جلسه‌ای باز نیست
                            </Button>
                          )
                        ) : (
                          <Button size="sm" variant="outline" disabled>
                            خارج از روز جلسه
                          </Button>
                        )}
                      </div>
                    </div>
                  );
                })}
              </div>
            </section>
          ))}
        </div>
      )}
    </DashboardLayout>
  );
}
