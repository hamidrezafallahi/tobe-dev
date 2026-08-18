"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useEffect, useState } from "react";

import Button from "@components/atoms/Button";
import NavBar from "@components/molecules/NavBar";
import { useI18n } from "@lib/i18n/useI18n";
import { cn, hasDeveloperAccess, hasDirectorAccess, hasStaffAccess } from "@lib/utils";
import { useAppSelector } from "@store/index";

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
  const [mobileNavOpen, setMobileNavOpen] = useState(false);

  const staffLinks: Array<{
    href: string;
    label: string;
    directorOnly?: boolean;
    developerOnly?: boolean;
  }> = [
    { href: "/dashboard", label: t("dashboard.overview") },
    { href: "/dashboard/users", label: t("dashboard.users") },
    { href: "/dashboard/classes", label: t("dashboard.classes") },
    { href: "/dashboard/calendar", label: t("dashboard.calendar") },
    { href: "/dashboard/terms", label: t("dashboard.terms") },
    { href: "/dashboard/programs", label: t("dashboard.programs") },
    { href: "/dashboard/fees", label: t("dashboard.fees") },
    { href: "/dashboard/debtors", label: t("dashboard.debtors") },
    { href: "/dashboard/revenue", label: t("dashboard.revenue"), directorOnly: true },
    {
      href: "/dashboard/session-quality",
      label: t("dashboard.sessionQuality"),
      developerOnly: true,
    },
    { href: "/dashboard/features", label: t("dashboard.features"), developerOnly: true },
    { href: "/dashboard/audit", label: t("dashboard.audit"), directorOnly: true },
    { href: "/dashboard/schedules", label: t("dashboard.schedules") },
    { href: "/dashboard/library", label: t("dashboard.library") },
    { href: "/dashboard/grammar", label: t("dashboard.grammar") },
    { href: "/dashboard/placement", label: t("dashboard.placement") },
    { href: "/dashboard/question-bank", label: t("dashboard.questionBank") },
  ];

  const teacherLinks = [
    { href: "/dashboard", label: t("dashboard.myClasses") },
    { href: "/dashboard/calendar", label: t("dashboard.calendar") },
    { href: "/dashboard/question-bank", label: t("dashboard.questionBank") },
    { href: "/dashboard/grammar", label: t("dashboard.grammar") },
  ];

  const studentLinks = [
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

  useEffect(() => {
    setMobileNavOpen(false);
  }, [pathname]);

  function linkClass(href: string) {
    const active =
      pathname === href ||
      (href !== "/dashboard" && pathname.startsWith(`${href}/`));
    return cn(
      "block rounded-lg px-3 py-2.5 text-sm transition",
      active
        ? "bg-[var(--color-teal-soft)] font-medium text-[var(--color-teal-dark)]"
        : "text-[var(--color-ink-muted)] hover:bg-black/5"
    );
  }

  return (
    <div className="min-h-screen max-w-[100vw] overflow-x-clip bg-[var(--color-surface)]">
      <NavBar />
      <div className="mx-auto grid w-full max-w-6xl gap-3 px-3 py-3 sm:gap-5 sm:px-4 sm:py-5 lg:grid-cols-[220px_minmax(0,1fr)] lg:gap-6 lg:py-6">
        {/* Mobile dashboard menu */}
        <div className="lg:hidden">
          <Button
            type="button"
            variant="outline"
            size="sm"
            className="w-full justify-between"
            aria-expanded={mobileNavOpen}
            aria-controls="dashboard-mobile-nav"
            onClick={() => setMobileNavOpen((v) => !v)}
          >
            <span>{t("dashboard.sidebar")}</span>
            <span aria-hidden>{mobileNavOpen ? "▴" : "▾"}</span>
          </Button>
          {mobileNavOpen ? (
            <nav
              id="dashboard-mobile-nav"
              className="mt-2 max-h-[min(70vh,28rem)] overflow-y-auto rounded-2xl border border-[var(--color-border)] bg-white p-2 shadow-sm"
            >
              {links.map((link) => (
                <Link key={link.href} href={link.href} className={linkClass(link.href)}>
                  {link.label}
                </Link>
              ))}
            </nav>
          ) : null}
        </div>

        {/* Desktop sidebar */}
        <aside className="hidden h-fit rounded-2xl border border-[var(--color-border)] bg-white p-3 lg:sticky lg:top-[4.5rem] lg:block">
          <p className="mb-2 px-2 text-xs font-semibold uppercase tracking-wide text-[var(--color-ink-muted)]">
            {t("dashboard.sidebar")}
          </p>
          <nav className="flex flex-col gap-0.5">
            {links.map((link) => (
              <Link key={link.href} href={link.href} className={linkClass(link.href)}>
                {link.label}
              </Link>
            ))}
          </nav>
        </aside>

        <section className="min-w-0 max-w-full overflow-x-clip">
          {title ? (
            <h1 className="mb-3 break-words font-[family-name:var(--font-display)] text-xl font-bold text-[var(--color-navy)] sm:mb-4 sm:text-2xl">
              {title}
            </h1>
          ) : null}
          {children}
        </section>
      </div>
    </div>
  );
}
