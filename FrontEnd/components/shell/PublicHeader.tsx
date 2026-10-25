"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useEffect, useState } from "react";

import LangSwitch from "@components/shell/LangSwitch";
import AnnouncementStrip from "@components/site/AnnouncementStrip";
import { Icon, Logo, cx } from "@components/ui/kit";
import { Sheet } from "@components/ui/overlay";
import { useAppSelector } from "@store/index";

export type PublicNavKey = "courses" | "teachers" | "schedule" | "placement" | "grammar" | "about" | "library" | "verify" | "";

const NAV: Array<{ key: PublicNavKey; href: string; label: string; secondary?: boolean }> = [
  { key: "courses", href: "/courses", label: "دوره‌ها" },
  { key: "teachers", href: "/teachers", label: "اساتید" },
  { key: "schedule", href: "/schedule", label: "برنامهٔ کلاس‌ها" },
  { key: "placement", href: "/placement-request", label: "تعیین سطح" },
  { key: "grammar", href: "/grammar", label: "گرامر", secondary: true },
  { key: "about", href: "/about", label: "دربارهٔ ما", secondary: true },
];

const MENU: Array<{ href: string; label: string; icon: Parameters<typeof Icon>[0]["name"] }> = [
  { href: "/", label: "خانه", icon: "home" },
  { href: "/courses", label: "دوره‌ها", icon: "book" },
  { href: "/teachers", label: "اساتید", icon: "users" },
  { href: "/schedule", label: "برنامهٔ کلاس‌ها", icon: "cal" },
  { href: "/grammar", label: "گرامر", icon: "note" },
  { href: "/library", label: "کتابخانه", icon: "folder" },
  { href: "/about", label: "دربارهٔ ما", icon: "info" },
  { href: "/faq", label: "پرسش‌های پرتکرار", icon: "faq" },
  { href: "/contact", label: "تماس با ما", icon: "mail" },
  { href: "/verify", label: "استعلام گواهی", icon: "shield" },
];

export default function PublicHeader({ active }: { active: PublicNavKey }) {
  const pathname = usePathname();
  const [menu, setMenu] = useState(false);
  const isAuthed = useAppSelector((s) => s.auth.isAuthenticated);
  const [mounted, setMounted] = useState(false);

  useEffect(() => setMounted(true), []);
  useEffect(() => setMenu(false), [pathname]);

  const signedIn = mounted && isAuthed;

  return (
    <>
      <AnnouncementStrip />
      <header className="ptop">
        <div className="wrap">
          <Logo />
          <nav aria-label="ناوبری اصلی">
            {NAV.map((n) => (
              <Link
                key={n.key}
                href={n.href}
                className={cx(n.secondary && "nx", active === n.key && "on")}
                aria-current={active === n.key ? "page" : undefined}
              >
                {n.label}
              </Link>
            ))}
          </nav>
          <div className="acts">
            <LangSwitch className="dt-x" />
            {signedIn ? (
              <Link className="btn sec sm dt-x" href="/dashboard">
                <Icon name="grid" size="s" />
                پنل من
              </Link>
            ) : (
              <Link className="btn ghost sm dt-x" href="/login">
                ورود
              </Link>
            )}
            <Link className="btn pri sm dt-x" href="/placement-request">
              تعیین سطح رایگان
            </Link>
            <Link className="btn ghost sm ic m-only" href={signedIn ? "/dashboard" : "/login"} aria-label={signedIn ? "پنل من" : "ورود"}>
              <Icon name="user" />
            </Link>
            <button type="button" className="btn sec sm ic tm-only" onClick={() => setMenu(true)} aria-label="منو" aria-expanded={menu}>
              <Icon name="menu" />
            </button>
          </div>
        </div>
      </header>
      <Sheet open={menu} onClose={() => setMenu(false)} label="منو">
        <div className="row between" style={{ marginBottom: 8 }}>
          <Logo />
          <button type="button" className="btn ghost sm ic" onClick={() => setMenu(false)} aria-label="بستن">
            <Icon name="x" />
          </button>
        </div>
        <nav className="col gap-xs" aria-label="منوی موبایل">
          {MENU.map((m) => (
            <Link
              key={m.href}
              href={m.href}
              className="row"
              style={{ height: 50, paddingInline: 8, borderRadius: 12, fontWeight: 600, background: pathname === m.href ? "var(--teal-0)" : undefined }}
            >
              <Icon name={m.icon} />
              {m.label}
            </Link>
          ))}
        </nav>
        <div className="col gap-s" style={{ marginTop: 14 }}>
          <Link className="btn pri lg block" href="/placement-request">
            تعیین سطح رایگان
          </Link>
          <Link className="btn sec lg block" href={signedIn ? "/dashboard" : "/login"}>
            {signedIn ? "ورود به پنل" : "ورود به حساب"}
          </Link>
          <LangSwitch className="block" />
        </div>
      </Sheet>
    </>
  );
}
