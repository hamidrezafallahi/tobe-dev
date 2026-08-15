"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";

import NavBar from "@components/molecules/NavBar";
import { useI18n } from "@lib/i18n/useI18n";
import { cn, hasDirectorAccess, hasStaffAccess } from "@lib/utils";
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

  const staffLinks: Array<{ href: string; label: string; directorOnly?: boolean }> = [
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
      directorOnly: true,
    },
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
    ? staffLinks.filter((link) => !link.directorOnly || hasDirectorAccess(role))
    : role === "Teacher"
      ? teacherLinks
      : studentLinks;

  return (
    <div className="min-h-screen bg-[var(--color-surface)]">
      <NavBar />
      <div className="mx-auto grid max-w-6xl gap-6 px-4 py-6 lg:grid-cols-[220px_1fr]">
        <aside className="h-fit rounded-2xl border border-[var(--color-border)] bg-white p-3">
          <p className="mb-2 px-2 text-xs font-semibold uppercase tracking-wide text-[var(--color-ink-muted)]">
            {t("dashboard.sidebar")}
          </p>
          <nav className="flex flex-col gap-1">
            {links.map((link) => (
              <Link
                key={link.href}
                href={link.href}
                className={cn(
                  "rounded-lg px-3 py-2 text-sm transition",
                  pathname === link.href ||
                    (link.href !== "/dashboard" &&
                      pathname.startsWith(`${link.href}/`))
                    ? "bg-[var(--color-teal-soft)] text-[var(--color-teal-dark)]"
                    : "text-[var(--color-ink-muted)] hover:bg-black/5"
                )}
              >
                {link.label}
              </Link>
            ))}
          </nav>
        </aside>
        <section>
          {title ? (
            <h1 className="mb-4 font-[family-name:var(--font-display)] text-2xl font-bold text-[var(--color-navy)]">
              {title}
            </h1>
          ) : null}
          {children}
        </section>
      </div>
    </div>
  );
}
