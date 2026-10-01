"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useEffect, useMemo, useState } from "react";

import Button from "../atoms/Button";
import SkipLink from "../atoms/SkipLink";
import NavBar from "../molecules/NavBar";
import { useI18n } from "@lib/i18n/useI18n";
import { cn, hasDeveloperAccess, hasDirectorAccess, hasStaffAccess } from "@lib/utils";
import { useAppSelector } from "@store/index";

type DashLink = {
  href: string;
  label: string;
  group?: "ops" | "money" | "teach" | "site" | "tools";
  directorOnly?: boolean;
  developerOnly?: boolean;
};

function linkActive(pathname: string, href: string) {
  return (
    pathname === href ||
    (href !== "/dashboard" && pathname.startsWith(`${href}/`))
  );
}

export default function DashboardLayout({
  children,
  title,
}: {
  children: React.ReactNode;
  title?: string;
}) {
  const pathname = usePathname();
  const role = useAppSelector((s) => s.auth.role);
  const { t } = useI18n();
  const [drawerOpen, setDrawerOpen] = useState(false);

  useEffect(() => {
    if (!drawerOpen) return;
    const prev = document.body.style.overflow;
    document.body.style.overflow = "hidden";
    function onKey(e: KeyboardEvent) {
      if (e.key === "Escape") setDrawerOpen(false);
    }
    document.addEventListener("keydown", onKey);
    return () => {
      document.body.style.overflow = prev;
      document.removeEventListener("keydown", onKey);
    };
  }, [drawerOpen]);

  const staffLinks: DashLink[] = [
    { href: "/dashboard", label: t("dashboard.overview"), group: "ops" },
    {
      href: "/dashboard/director",
      label: t("dashboard.director"),
      group: "ops",
      directorOnly: true,
    },
    { href: "/dashboard/users", label: t("dashboard.users"), group: "ops" },
    { href: "/dashboard/classes", label: t("dashboard.classes"), group: "ops" },
    { href: "/dashboard/calendar", label: t("dashboard.calendar"), group: "ops" },
    { href: "/dashboard/terms", label: t("dashboard.terms"), group: "ops" },
    { href: "/dashboard/programs", label: t("dashboard.programs"), group: "ops" },
    { href: "/dashboard/schedules", label: t("dashboard.schedules"), group: "ops" },
    { href: "/dashboard/fees", label: t("dashboard.fees"), group: "money" },
    { href: "/dashboard/debtors", label: t("dashboard.debtors"), group: "money" },
    {
      href: "/dashboard/revenue",
      label: t("dashboard.revenue"),
      group: "money",
      directorOnly: true,
    },
    { href: "/dashboard/library", label: t("dashboard.library"), group: "teach" },
    { href: "/dashboard/grammar", label: t("dashboard.grammar"), group: "teach" },
    { href: "/dashboard/placement", label: t("dashboard.placement"), group: "teach" },
    {
      href: "/dashboard/question-bank",
      label: t("dashboard.questionBank"),
      group: "teach",
    },
    {
      href: "/dashboard/placement-requests",
      label: t("dashboard.placementRequests"),
      group: "site",
    },
    { href: "/dashboard/reviews", label: t("dashboard.reviews"), group: "site" },
    {
      href: "/dashboard/teacher-profiles",
      label: t("dashboard.teacherProfiles"),
      group: "site",
    },
    { href: "/dashboard/course-pages", label: t("dashboard.coursePages"), group: "site" },
    { href: "/dashboard/audit", label: t("dashboard.audit"), group: "tools", directorOnly: true },
    {
      href: "/dashboard/session-quality",
      label: t("dashboard.sessionQuality"),
      group: "tools",
      developerOnly: true,
    },
    {
      href: "/dashboard/features",
      label: t("dashboard.features"),
      group: "tools",
      developerOnly: true,
    },
  ];

  const teacherLinks: DashLink[] = [
    { href: "/dashboard", label: t("dashboard.myClasses") },
    { href: "/dashboard/calendar", label: t("dashboard.calendar") },
    { href: "/dashboard/question-bank", label: t("dashboard.questionBank") },
    { href: "/dashboard/grammar", label: t("dashboard.grammar") },
  ];

  const studentLinks: DashLink[] = [
    { href: "/dashboard", label: t("dashboard.myClasses") },
    { href: "/dashboard/homework", label: t("dashboard.homework") },
    { href: "/dashboard/invoices", label: t("dashboard.invoices") },
    { href: "/dashboard/calendar", label: t("dashboard.calendar") },
    { href: "/grammar", label: t("dashboard.grammar") },
    { href: "/library", label: t("dashboard.library") },
    { href: "/dashboard/placement", label: t("dashboard.placement") },
  ];

  const links = hasStaffAccess(role)
    ? staffLinks.filter(
        (link) =>
          (!link.directorOnly || hasDirectorAccess(role)) &&
          (!link.developerOnly || hasDeveloperAccess(role))
      )
    : role === "Teacher"
      ? teacherLinks
      : studentLinks;

  const currentLabel = useMemo(
    () => links.find((link) => linkActive(pathname, link.href))?.label ?? t("dashboard.sidebar"),
    [links, pathname, t]
  );

  const grouped = hasStaffAccess(role);

  function renderLinks(onNavigate?: () => void) {
    let lastGroup: DashLink["group"];
    return (
      <nav aria-label={t("a11y.sidebar")} className="flex flex-col gap-0.5">
        {links.map((link, index) => {
          const showGroup = grouped && link.group && link.group !== lastGroup;
          lastGroup = link.group;
          const groupLabel =
            link.group === "ops"
              ? t("dashboard.groupOps")
              : link.group === "money"
                ? t("dashboard.groupMoney")
                : link.group === "teach"
                  ? t("dashboard.groupTeach")
                  : link.group === "site"
                    ? t("dashboard.groupSite")
                    : link.group === "tools"
                      ? t("dashboard.tools")
                      : null;
          return (
            <div key={link.href}>
              {showGroup && groupLabel ? (
                <p
                  className={cn(
                    "mb-1 px-3 text-[11px] font-semibold uppercase tracking-wide text-[var(--color-ink-muted)]",
                    index > 0 && "mt-3"
                  )}
                >
                  {groupLabel}
                </p>
              ) : null}
              <Link
                href={link.href}
                onClick={onNavigate}
                className={cn(
                  "block rounded-lg px-3 py-2.5 text-sm transition",
                  linkActive(pathname, link.href)
                    ? "bg-[var(--color-teal-soft)] text-[var(--color-teal-dark)]"
                    : "text-[var(--color-ink-muted)] hover:bg-black/5 hover:text-[var(--color-ink)]"
                )}
              >
                {link.label}
              </Link>
            </div>
          );
        })}
      </nav>
    );
  }

  return (
    <div className="dashboard-shell min-h-screen bg-[var(--color-surface)]">
      <SkipLink />
      <NavBar />
      <div className="dashboard-frame mx-auto grid max-w-6xl gap-5 px-3 py-4 sm:px-4 sm:py-5 lg:grid-cols-[240px_minmax(0,1fr)] lg:items-start lg:gap-6 lg:py-6">
        <aside className="dashboard-sidebar hidden rounded-2xl border border-[var(--color-border)] bg-white lg:sticky lg:top-[4.5rem] lg:flex lg:max-h-[calc(100dvh-5.25rem)] lg:flex-col lg:overflow-hidden">
          <p className="shrink-0 px-4 pt-3 pb-1 text-xs font-semibold uppercase tracking-wide text-[var(--color-ink-muted)]">
            {t("dashboard.sidebar")}
          </p>
          <div className="min-h-0 flex-1 overflow-y-auto overscroll-contain px-2 pb-3">
            {renderLinks()}
          </div>
        </aside>

        <section className="dashboard-content min-w-0 max-w-full overflow-x-hidden">
          <button
            type="button"
            className="mb-4 flex min-h-12 w-full items-center justify-between gap-3 rounded-xl border border-[var(--color-border)] bg-white px-4 py-3 text-start lg:hidden"
            aria-expanded={drawerOpen}
            onClick={() => setDrawerOpen(true)}
          >
            <span className="text-sm font-medium text-[var(--color-navy)]">
              {t("dashboard.menu")}
            </span>
            <span className="truncate text-sm text-[var(--color-teal-dark)]">
              {currentLabel}
            </span>
          </button>

          {drawerOpen ? (
            <div className="fixed inset-0 z-50 lg:hidden">
              <button
                type="button"
                className="absolute inset-0 bg-[var(--color-ink)]/40"
                aria-label={t("dashboard.menuClose")}
                onClick={() => setDrawerOpen(false)}
              />
              <div
                role="dialog"
                aria-modal="true"
                aria-labelledby="dashboard-drawer-title"
                className="absolute inset-x-0 bottom-0 flex max-h-[min(85dvh,40rem)] flex-col rounded-t-3xl border border-[var(--color-border)] bg-white pt-2"
                style={{
                  overscrollBehavior: "contain",
                  paddingBottom: "max(1rem, env(safe-area-inset-bottom))",
                }}
              >
                <div
                  className="mx-auto mb-1 h-1.5 w-12 rounded-full bg-[var(--color-border)]"
                  aria-hidden
                />
                <div className="flex items-center justify-between gap-3 px-4 py-2">
                  <h2
                    id="dashboard-drawer-title"
                    className="font-[family-name:var(--font-display)] text-lg font-semibold text-[var(--color-navy)]"
                  >
                    {t("dashboard.sidebar")}
                  </h2>
                  <Button
                    type="button"
                    variant="ghost"
                    size="sm"
                    onClick={() => setDrawerOpen(false)}
                  >
                    {t("dashboard.menuClose")}
                  </Button>
                </div>
                <div className="min-h-0 flex-1 overflow-y-auto px-3 pb-2">
                  {renderLinks(() => setDrawerOpen(false))}
                </div>
              </div>
            </div>
          ) : null}

          <main id="main-content">
            {title ? (
              <h1 className="dashboard-title mb-4 font-[family-name:var(--font-display)] text-xl font-bold text-[var(--color-navy)] sm:text-2xl">
                {title}
              </h1>
            ) : null}
            {children}
          </main>
        </section>
      </div>
    </div>
  );
}
