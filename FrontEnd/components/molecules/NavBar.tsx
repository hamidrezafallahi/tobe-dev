"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";

import Button from "@components/atoms/Button";
import LanguageSwitcher from "@components/molecules/LanguageSwitcher";
import NotificationBell from "@components/molecules/NotificationBell";
import { siteName } from "@lib/api";
import { useI18n } from "@lib/i18n/useI18n";
import { cn, hasStaffAccess } from "@lib/utils";
import { clearSession } from "@store/authSlice";
import { useAppDispatch, useAppSelector } from "@store/index";

export default function NavBar() {
  const pathname = usePathname();
  const router = useRouter();
  const dispatch = useAppDispatch();
  const { t } = useI18n();
  const { isAuthenticated, role, user } = useAppSelector((s) => s.auth);

  const publicLinks = [
    { href: "/", label: t("nav.home") },
    { href: "/schedule", label: t("nav.schedule") },
    { href: "/grammar", label: t("nav.grammar") },
    { href: "/library", label: t("nav.library") },
    { href: "/verify", label: t("nav.verify") },
  ];

  async function logout() {
    await fetch("/auth/logout", { method: "POST", credentials: "include" });
    dispatch(clearSession());
    router.push("/login");
  }

  return (
    <header className="sticky top-0 z-40 border-b border-[var(--color-border)] bg-[var(--color-surface)]/90 backdrop-blur">
      <div className="mx-auto flex max-w-6xl items-center justify-between gap-4 px-4 py-3">
        <Link
          href="/"
          className="font-[family-name:var(--font-display)] text-xl font-bold tracking-tight text-[var(--color-navy)]"
        >
          {siteName}
        </Link>

        <nav className="hidden items-center gap-1 md:flex">
          {publicLinks.map((link) => (
            <Link
              key={link.href}
              href={link.href}
              className={cn(
                "rounded-lg px-3 py-2 text-sm transition",
                pathname === link.href
                  ? "bg-[var(--color-teal-soft)] text-[var(--color-teal-dark)]"
                  : "text-[var(--color-ink-muted)] hover:bg-black/5 hover:text-[var(--color-ink)]"
              )}
            >
              {link.label}
            </Link>
          ))}
          {isAuthenticated ? (
            <Link
              href="/dashboard"
              className={cn(
                "rounded-lg px-3 py-2 text-sm transition",
                pathname.startsWith("/dashboard")
                  ? "bg-[var(--color-teal-soft)] text-[var(--color-teal-dark)]"
                  : "text-[var(--color-ink-muted)] hover:bg-black/5"
              )}
            >
              {t("nav.dashboard")}
            </Link>
          ) : null}
        </nav>

        <div className="flex items-center gap-2">
          <LanguageSwitcher />
          {isAuthenticated ? (
            <>
              <NotificationBell />
              <span className="hidden text-sm text-[var(--color-ink-muted)] sm:inline">
                {user?.fullName || role}
                {hasStaffAccess(role) ? ` · ${t("nav.management")}` : ""}
              </span>
              <Button variant="outline" size="sm" onClick={logout}>
                {t("nav.logout")}
              </Button>
            </>
          ) : (
            <Button size="sm" onClick={() => router.push("/login")}>
              {t("nav.login")}
            </Button>
          )}
        </div>
      </div>
    </header>
  );
}
