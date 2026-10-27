"use client";

import Link from "next/link";

import { Greet } from "@components/dash/common";
import DataTable from "@components/ui/DataTable";
import { Av, Bar, ErrorNote, Icon, Kpi, LoadingCards, Pill } from "@components/ui/kit";
import { agoFa, currencyLabel, fa, grp, millions, pct, timeFa } from "@lib/fa";
import { useApi } from "@lib/useApi";
import type { StaffDashboard, StaffSessionRow } from "@models/redesign";
import { useAppSelector } from "@store/index";

function sessionState(s: StaffSessionRow): [string, "live" | "out" | "navy" | "bad"] {
  if (s.isLive) return ["زنده", "live"];
  if (s.status === "Cancelled") return ["لغو شد", "bad"];
  // "Completed" = the room was closed (teacher ended it early, or its time ran out).
  if (s.status === "Completed" || new Date(s.endsAtUtc).getTime() < Date.now()) return ["برگزار شد", "out"];
  return ["برنامه‌ریزی‌شده", "navy"];
}

export default function StaffHome() {
  const user = useAppSelector((s) => s.auth.user);
  const { data, isLoading, error, refetch } = useApi<StaffDashboard>("StaffDashboard", { id: "shell-staff" });

  if (isLoading) return <LoadingCards n={4} />;
  if (error || !data) return <ErrorNote onRetry={() => void refetch()} />;

  const cur = currencyLabel(data.currency);
  const line =
    data.newPlacementRequests || data.overdueInvoices
      ? `امروز ${data.newPlacementRequests ? `${fa(data.newPlacementRequests)} درخواست تعیین سطح تازه` : ""}${data.newPlacementRequests && data.overdueInvoices ? " و " : ""}${data.overdueInvoices ? `${fa(data.overdueInvoices)} فاکتور معوق` : ""} منتظر شماست.`
      : "صف درخواست‌ها و معوقه‌ها خالی است.";

  return (
    <>
      <Greet name={user?.fullName} line={line} />

      <div className="g" style={{ ["--c" as string]: 4, ["--ct" as string]: 2, ["--cm" as string]: 2 }}>
        <Kpi label="ثبت‌نام فعال" value={fa(data.activeEnrollments)} delta={data.activatedThisWeek ? `+${fa(data.activatedThisWeek)} در این هفته` : "بدون تغییر این هفته"} deltaTone={data.activatedThisWeek ? "up" : undefined} icon="users" href="/dashboard/classes" />
        <Kpi label="کلاس‌های باز" value={fa(data.openClasses)} delta={`میانگین پرشدن ${pct(Math.round(data.avgFillPercent))}`} icon="grid" tone="navy" href="/dashboard/classes" />
        <Kpi
          label="درخواست تعیین سطح"
          value={
            <>
              {fa(data.newPlacementRequests)} <small>جدید</small>
            </>
          }
          delta={data.oldestNewPlacementAt ? `قدیمی‌ترین: ${agoFa(data.oldestNewPlacementAt)}` : "صف خالی است"}
          icon="phone"
          tone="warn"
          href="/dashboard/placement-requests"
        />
        <Kpi label="فاکتور معوق" value={fa(data.overdueInvoices)} delta={`${millions(data.overdueAmount)} میلیون ${cur}`} deltaTone={data.overdueInvoices ? "dn" : undefined} icon="alert" tone="bad" href="/dashboard/debtors" />
      </div>

      <div className="row wrap-r gap-s">
        <Link className="btn pri" href="/dashboard/classes">
          <Icon name="plus" size="s" />
          ثبت‌نام زبان‌آموز
        </Link>
        <Link className="btn sec" href="/dashboard/users">
          <Icon name="user" size="s" />
          کاربر تازه
        </Link>
        <Link className="btn sec" href="/dashboard/debtors">
          <Icon name="card" size="s" />
          ثبت پرداخت
        </Link>
        <Link className="btn sec" href="/dashboard/classes">
          <Icon name="grid" size="s" />
          کلاس تازه
        </Link>
      </div>

      <div className="split t-stack" style={{ ["--aside" as string]: "420px" }}>
        <section className="col gap-m">
          <div className="row between">
            <h2 className="h2">جلسات امروز</h2>
            <Link className="lnk sm" href="/dashboard/calendar">
              تقویم
            </Link>
          </div>
          <DataTable
            rows={data.todaySessions}
            rowKey={(r) => r.occurrenceId}
            empty={<div className="card s sm mut">امروز جلسه‌ای در برنامه نیست.</div>}
            columns={[
              { header: "ساعت", cell: (r) => <b className="num">{timeFa(r.startsAtUtc)}</b> },
              {
                header: "کلاس",
                cell: (r) => (
                  <Link className="lnk" href={`/dashboard/classes/${r.classId}/enrollments`}>
                    {r.classTitle}
                  </Link>
                ),
              },
              { header: "استاد", cell: (r) => r.teacherName ?? "—" },
              {
                header: "وضعیت",
                cell: (r) => {
                  const [t, tone] = sessionState(r);
                  return (
                    <Pill tone={tone} dot={tone === "live"}>
                      {t}
                    </Pill>
                  );
                },
              },
              { header: "آنلاین", end: true, cell: (r) => <span className="num">{r.isLive ? `${fa(r.online)}/${fa(r.enrolled)}` : "—"}</span> },
            ]}
          />
        </section>

        <section className="card col gap-m">
          <div className="row between">
            <b className="h3">درخواست‌های تازهٔ تعیین سطح</b>
            <Link className="lnk sm" href="/dashboard/placement-requests">
              همه
            </Link>
          </div>
          {data.newRequests.length ? (
            data.newRequests.map((r) => {
              const name = `${r.firstName} ${r.lastName}`;
              return (
                <div key={r.id} className="row gap-m">
                  <Av name={name} />
                  <div className="col grow" style={{ gap: 0, minWidth: 0 }}>
                    <b className="sm">{name}</b>
                    <span className="xs mut">
                      {r.language}
                      {r.currentLevel ? ` · ${r.currentLevel}` : ""} · {agoFa(r.createdAt)}
                    </span>
                  </div>
                  <span className="xs num ltr dt-only">{r.phone}</span>
                  <a className="btn soft sm ic" href={`tel:${r.phone}`} aria-label={`تماس با ${name}`}>
                    <Icon name="phone" size="s" />
                  </a>
                </div>
              );
            })
          ) : (
            <p className="sm mut">درخواست تازه‌ای نیست.</p>
          )}
        </section>
      </div>

      <div className="g" style={{ ["--c" as string]: 2, ["--ct" as string]: 2, ["--cm" as string]: 1 }}>
        <section className="card col gap-m">
          <b className="h3">کلاس‌های نزدیک به تکمیل</b>
          {data.almostFull.length ? (
            data.almostFull.map((c) => {
              const fill = Math.round((c.active / Math.max(1, c.capacity)) * 100);
              return (
                <Link key={c.classId} className="row gap-m" href={`/dashboard/classes/${c.classId}/enrollments`}>
                  <b className="sm" style={{ minWidth: 120 }}>
                    {c.title}
                  </b>
                  <div className="grow">
                    <Bar value={fill} tone={fill >= 100 ? "bad" : "warn"} />
                  </div>
                  <span className="xs num" style={{ whiteSpace: "nowrap" }}>
                    {fa(c.active)}/{fa(c.capacity)}
                  </span>
                  {c.waitlist ? <Pill tone="navy">{fa(c.waitlist)} در انتظار</Pill> : null}
                </Link>
              );
            })
          ) : (
            <p className="sm mut">کلاسی به ظرفیت نزدیک نیست.</p>
          )}
        </section>
        <section className="card col gap-m">
          <div className="row between">
            <b className="h3">بیشترین معوقه</b>
            <Link className="lnk sm" href="/dashboard/debtors">
              همه
            </Link>
          </div>
          {data.topDebtors.length ? (
            data.topDebtors.map((d) => (
              <div key={d.invoiceId} className="row gap-m">
                <Av name={d.studentName} size="s" />
                <span className="col grow" style={{ gap: 0, minWidth: 0 }}>
                  <b className="sm">{d.studentName}</b>
                  {d.classTitle ? <span className="xs mut">{d.classTitle}</span> : null}
                </span>
                <span className="num sm">
                  {grp(d.remaining)} <small>{cur}</small>
                </span>
                <Pill tone={d.daysOverdue > 14 ? "bad" : "warn"}>{fa(d.daysOverdue)} روز</Pill>
              </div>
            ))
          ) : (
            <p className="sm mut">فاکتور معوقی نیست.</p>
          )}
        </section>
      </div>
    </>
  );
}
