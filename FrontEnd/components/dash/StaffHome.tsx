"use client";

import Link from "next/link";

import { Greet } from "@components/dash/common";
import DataTable from "@components/ui/DataTable";
import { Av, Bar, ErrorNote, Icon, Kpi, LoadingCards, Pill } from "@components/ui/kit";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
import { useApi } from "@lib/useApi";
import type { StaffDashboard, StaffSessionRow } from "@models/redesign";
import { useAppSelector } from "@store/index";

function sessionState(s: StaffSessionRow): [MessageKey, "live" | "out" | "navy" | "bad"] {
  if (s.isLive) return ["staffHome.state.live", "live"];
  if (s.status === "Cancelled") return ["staffHome.state.cancelled", "bad"];
  // "Completed" = the room was closed (teacher ended it early, or its time ran out).
  if (s.status === "Completed" || new Date(s.endsAtUtc).getTime() < Date.now()) return ["staffHome.state.held", "out"];
  return ["staffHome.state.scheduled", "navy"];
}

export default function StaffHome() {
  const { t, num, grp, pct, millions, currencyLabel, ago, fmtTime } = useI18n();
  const user = useAppSelector((s) => s.auth.user);
  const { data, isLoading, error, refetch } = useApi<StaffDashboard>("StaffDashboard", { id: "shell-staff" });

  if (isLoading) return <LoadingCards n={4} />;
  if (error || !data) return <ErrorNote text={error} onRetry={() => void refetch()} />;

  const cur = currencyLabel(data.currency);
  const line =
    data.newPlacementRequests || data.overdueInvoices
      ? data.newPlacementRequests && data.overdueInvoices
        ? t("staffHome.waitingBoth", { req: data.newPlacementRequests, inv: data.overdueInvoices })
        : data.newPlacementRequests
          ? t("staffHome.waitingReq", { req: data.newPlacementRequests })
          : t("staffHome.waitingInv", { inv: data.overdueInvoices })
      : t("staffHome.clear");

  return (
    <>
      <Greet name={user?.fullName} line={line} />

      <div className="grid grid-cols-2 gap-3 sm:gap-5 desktop:grid-cols-4">
        <Kpi label={t("staffHome.activeEnrollments")} value={num(data.activeEnrollments)} delta={data.activatedThisWeek ? t("staffHome.thisWeek", { count: data.activatedThisWeek }) : t("staffHome.noChange")} deltaTone={data.activatedThisWeek ? "up" : undefined} icon="users" href="/dashboard/classes" />
        <Kpi label={t("staffHome.openClasses")} value={num(data.openClasses)} delta={t("staffHome.avgFill", { value: pct(Math.round(data.avgFillPercent)) })} icon="grid" tone="navy" href="/dashboard/classes" />
        <Kpi
          label={t("staffHome.placementRequests")}
          value={
            <>
              {num(data.newPlacementRequests)} <small>{t("staffHome.new")}</small>
            </>
          }
          delta={data.oldestNewPlacementAt ? t("staffHome.oldest", { ago: ago(data.oldestNewPlacementAt) }) : t("staffHome.queueEmpty")}
          icon="phone"
          tone="warn"
          href="/dashboard/placement-requests"
        />
        <Kpi label={t("staffHome.overdue")} value={num(data.overdueInvoices)} delta={t("staffHome.millions", { value: millions(data.overdueAmount), currency: cur })} deltaTone={data.overdueInvoices ? "dn" : undefined} icon="alert" tone="bad" href="/dashboard/debtors" />
      </div>

      <div className="flex items-center flex-wrap gap-2">
        <Link className="btn pri" href="/dashboard/classes">
          <Icon name="plus" size="s" />
          {t("staffHome.enroll")}
        </Link>
        <Link className="btn sec" href="/dashboard/users">
          <Icon name="user" size="s" />
          {t("staffHome.newUser")}
        </Link>
        <Link className="btn sec" href="/dashboard/debtors">
          <Icon name="card" size="s" />
          {t("staffHome.recordPayment")}
        </Link>
        <Link className="btn sec" href="/dashboard/classes">
          <Icon name="grid" size="s" />
          {t("staffHome.newClass")}
        </Link>
      </div>

      <div className="grid grid-cols-1 items-start gap-5 sm:gap-6 desktop:gap-8 desktop:grid-cols-[minmax(0,1fr)_var(--aside,360px)] max-desktop:[&>[data-sticky-aside]]:static" style={{ ["--aside" as string]: "420px" }}>
        <section className="flex flex-col gap-4">
          <div className="flex items-center gap-3 justify-between">
            <h2 className="h2">{t("staffHome.todaySessions")}</h2>
            <Link className="lnk sm" href="/dashboard/calendar">
              {t("staffHome.calendar")}
            </Link>
          </div>
          <DataTable
            rows={data.todaySessions}
            rowKey={(r) => r.occurrenceId}
            empty={<div className="card s sm mut">{t("staffHome.noSessions")}</div>}
            columns={[
              { header: t("staffHome.colTime"), cell: (r) => <b className="tabular-nums">{fmtTime(r.startsAtUtc)}</b> },
              {
                header: t("staffHome.colClass"),
                cell: (r) => (
                  <Link className="lnk" href={`/dashboard/classes/${r.classId}/enrollments`}>
                    {r.classTitle}
                  </Link>
                ),
              },
              { header: t("staffHome.colTeacher"), cell: (r) => r.teacherName ?? "—" },
              {
                header: t("staffHome.colStatus"),
                cell: (r) => {
                  const [label, tone] = sessionState(r);
                  return (
                    <Pill tone={tone} dot={tone === "live"}>
                      {t(label)}
                    </Pill>
                  );
                },
              },
              { header: t("staffHome.colOnline"), end: true, cell: (r) => <span className="tabular-nums">{r.isLive ? `${num(r.online)}/${num(r.enrolled)}` : r.deliveryMode === "InPerson" ? t("modes.InPerson") : "—"}</span> },
            ]}
          />
        </section>

        <section className="card flex flex-col gap-4">
          <div className="flex items-center gap-3 justify-between">
            <b className="h3">{t("staffHome.newRequests")}</b>
            <Link className="lnk sm" href="/dashboard/placement-requests">
              {t("staffHome.all")}
            </Link>
          </div>
          {data.newRequests.length ? (
            data.newRequests.map((r) => {
              const name = `${r.firstName} ${r.lastName}`;
              return (
                <div key={r.id} className="flex items-center gap-4">
                  <Av name={name} />
                  <div className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 0, minWidth: 0 }}>
                    <b className="sm">{name}</b>
                    <span className="xs mut">
                      {r.language}
                      {r.currentLevel ? ` · ${r.currentLevel}` : ""} · {ago(r.createdAt)}
                    </span>
                  </div>
                  <span className="xs tabular-nums ltr dt-only">{r.phone}</span>
                  <a className="btn soft sm ic" href={`tel:${r.phone}`} aria-label={t("staffHome.call", { name })}>
                    <Icon name="phone" size="s" />
                  </a>
                </div>
              );
            })
          ) : (
            <p className="sm mut">{t("staffHome.noRequests")}</p>
          )}
        </section>
      </div>

      <div className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-2">
        <section className="card flex flex-col gap-4">
          <b className="h3">{t("staffHome.almostFull")}</b>
          {data.almostFull.length ? (
            data.almostFull.map((c) => {
              const fill = Math.round((c.active / Math.max(1, c.capacity)) * 100);
              return (
                <Link key={c.classId} className="flex items-center gap-4" href={`/dashboard/classes/${c.classId}/enrollments`}>
                  <b className="sm" style={{ minWidth: 120 }}>
                    {c.title}
                  </b>
                  <div className="min-w-0 flex-1">
                    <Bar value={fill} tone={fill >= 100 ? "bad" : "warn"} />
                  </div>
                  <span className="xs tabular-nums" style={{ whiteSpace: "nowrap" }}>
                    {num(c.active)}/{num(c.capacity)}
                  </span>
                  {c.waitlist ? <Pill tone="navy">{t("staffHome.waiting", { count: c.waitlist })}</Pill> : null}
                </Link>
              );
            })
          ) : (
            <p className="sm mut">{t("staffHome.noneFull")}</p>
          )}
        </section>
        <section className="card flex flex-col gap-4">
          <div className="flex items-center gap-3 justify-between">
            <b className="h3">{t("staffHome.topDebts")}</b>
            <Link className="lnk sm" href="/dashboard/debtors">
              {t("staffHome.all")}
            </Link>
          </div>
          {data.topDebtors.length ? (
            data.topDebtors.map((d) => (
              <div key={d.invoiceId} className="flex items-center gap-4">
                <Av name={d.studentName} size="s" />
                <span className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 0, minWidth: 0 }}>
                  <b className="sm">{d.studentName}</b>
                  {d.classTitle ? <span className="xs mut">{d.classTitle}</span> : null}
                </span>
                <span className="tabular-nums sm">
                  {grp(d.remaining)} <small>{cur}</small>
                </span>
                <Pill tone={d.daysOverdue > 14 ? "bad" : "warn"}>{t("staffHome.days", { count: d.daysOverdue })}</Pill>
              </div>
            ))
          ) : (
            <p className="sm mut">{t("staffHome.noOverdue")}</p>
          )}
        </section>
      </div>
    </>
  );
}
