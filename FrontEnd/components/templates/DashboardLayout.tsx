"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";

import NavBar from "@components/molecules/NavBar";
import { cn, hasStaffAccess } from "@lib/utils";
import { useAppSelector } from "@store/index";

const staffLinks = [
  { href: "/dashboard", label: "نمای کلی" },
  { href: "/dashboard/users", label: "کاربران" },
  { href: "/dashboard/classes", label: "کلاس‌ها" },
  { href: "/dashboard/calendar", label: "تقویم" },
  { href: "/dashboard/terms", label: "ترم‌ها" },
  { href: "/dashboard/programs", label: "کاتالوگ" },
  { href: "/dashboard/fees", label: "شهریه" },
  { href: "/dashboard/debtors", label: "بدهکاران" },
  { href: "/dashboard/schedules", label: "برنامه" },
  { href: "/dashboard/library", label: "کتابخانه" },
  { href: "/dashboard/grammar", label: "گرامر" },
  { href: "/dashboard/placement", label: "سطح‌سنجی" },
  { href: "/dashboard/question-bank", label: "بانک سؤال" },
];

const teacherLinks = [
  { href: "/dashboard", label: "کلاس‌های من" },
  { href: "/dashboard/calendar", label: "تقویم" },
  { href: "/dashboard/question-bank", label: "بانک سؤال" },
  { href: "/dashboard/grammar", label: "گرامر" },
];

const studentLinks = [
  { href: "/dashboard", label: "کلاس‌های من" },
  { href: "/dashboard/homework", label: "تکالیف" },
  { href: "/dashboard/calendar", label: "تقویم" },
  { href: "/grammar", label: "گرامر" },
  { href: "/library", label: "کتابخانه" },
  { href: "/dashboard/placement", label: "سطح‌سنجی" },
];

export default function DashboardLayout({
  children,
  title,
}: {
  children: React.ReactNode;
  title?: string;
}) {
  const pathname = usePathname();
  const role = useAppSelector((s) => s.auth.role);

  const links = hasStaffAccess(role)
    ? staffLinks
    : role === "Teacher"
      ? teacherLinks
      : studentLinks;

  return (
    <div className="min-h-screen bg-[var(--color-surface)]">
      <NavBar />
      <div className="mx-auto grid max-w-6xl gap-6 px-4 py-6 lg:grid-cols-[220px_1fr]">
        <aside className="h-fit rounded-2xl border border-[var(--color-border)] bg-white p-3">
          <p className="mb-2 px-2 text-xs font-semibold uppercase tracking-wide text-[var(--color-ink-muted)]">
            داشبورد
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
