"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useEffect, useState } from "react";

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
  const [menuOpen, setMenuOpen] = useState(false);

  const publicLinks = [
    { href: "/", label: t("nav.home") },
    { href: "/courses", label: t("nav.courses") },
    { href: "/teachers", label: t("nav.teachers") },
    { href: "/placement-request", label: t("nav.placementRequest") },
    { href: "/schedule", label: t("nav.schedule") },
    { href: "/grammar", label: t("nav.grammar") },
    { href: "/library", label: t("nav.library") },
    { href: "/about", label: t("nav.about") },
    { href: "/verify", label: t("nav.verify") },
  ];

  function isActive(href: string) {
    return href === "/" ? pathname === "/" : pathname === href || pathname.startsWith(`${href}/`);
  }

  useEffect(() => {
    setMenuOpen(false);
  }, [pathname]);

  async function logout() {
    await fetch("/auth/logout", { method: "POST", credentials: "include" });
    dispatch(clearSession());
    router.push("/login");
  }

  function linkClass(active: boolean) {
    return cn(
      "whitespace-nowrap rounded-lg px-2.5 py-2 text-sm transition",
      active
        ? "bg-[var(--color-teal-soft)] text-[var(--color-teal-dark)]"
        : "text-[var(--color-ink-muted)] hover:bg-black/5 hover:text-[var(--color-ink)]"
    );
  }

  return (
    <header className="sticky top-0 z-40 border-b border-[var(--color-border)] bg-[var(--color-surface)]/90 backdrop-blur">
      <div className="mx-auto flex max-w-6xl items-center justify-between gap-4 px-4 py-3">
          <Link
          href="/"
          className="min-w-0 truncate font-[family-name:var(--font-display)] text-lg font-bold tracking-tight text-[var(--color-navy)] sm:text-xl"
        >
          {siteName}
        </Link>

        <nav
          className="hidden items-center gap-0.5 xl:flex"
          aria-label={t("a11y.mainNav")}
        >
          {publicLinks.map((link) => (
            <Link
              key={link.href}
              href={link.href}
              className={linkClass(isActive(link.href))}
            >
              {link.label}
            </Link>
          ))}
          {isAuthenticated ? (
            <Link
              href="/dashboard"
              className={linkClass(pathname.startsWith("/dashboard"))}
            >
              {t("nav.dashboard")}
            </Link>
          ) : null}
        </nav>

        <div className="flex items-center gap-2">
          <div className="hidden items-center gap-2 md:flex">
            <LanguageSwitcher />
            {isAuthenticated ? (
              <>
                <NotificationBell />
                <span className="hidden max-w-[10rem] truncate text-sm text-[var(--color-ink-muted)] md:inline">
                  {user?.fullName || role}
                  {hasStaffAccess(role) ? ` · ${t("nav.management")}` : ""}
                </span>
                <Button variant="outline" size="sm" onClick={logout}>
                  {t("nav.logout")}
                </Button>
              </>
            ) : pathname !== "/login" ? (
              <Button size="sm" onClick={() => router.push("/login")}>
                {t("nav.login")}
              </Button>
            ) : null}
          </div>
          {isAuthenticated ? (
            <span className="md:hidden">
              <NotificationBell />
            </span>
          ) : null}
          <Button
            type="button"
            variant="outline"
            size="sm"
            className="xl:hidden"
            aria-expanded={menuOpen}
            aria-controls="mobile-nav"
            onClick={() => setMenuOpen((v) => !v)}
          >
            {t("nav.menu")}
          </Button>
        </div>
      </div>

      {menuOpen ? (
        <div
          id="mobile-nav"
          className="border-t border-[var(--color-border)] bg-white px-4 py-3 xl:hidden"
        >
          <nav className="flex flex-col gap-1" aria-label={t("a11y.mainNav")}>
            {publicLinks.map((link) => (
              <Link
                key={link.href}
                href={link.href}
                className={linkClass(isActive(link.href))}
              >
                {link.label}
              </Link>
            ))}
            {isAuthenticated ? (
              <Link
                href="/dashboard"
                className={linkClass(pathname.startsWith("/dashboard"))}
              >
                {t("nav.dashboard")}
              </Link>
            ) : null}
          </nav>
          <div className="mt-3 flex flex-wrap gap-2 border-t border-[var(--color-border)] pt-3">
            <LanguageSwitcher />
            {isAuthenticated ? (
              <Button variant="outline" size="sm" onClick={logout}>
                {t("nav.logout")}
              </Button>
            ) : (
              <Button size="sm" onClick={() => router.push("/login")}>
                {t("nav.login")}
              </Button>
            )}
          </div>
        </div>
      ) : null}
    </header>
  );
}
