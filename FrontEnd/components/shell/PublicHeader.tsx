"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useEffect, useRef, useState } from "react";

import LangSwitch from "@components/shell/LangSwitch";
import AnnouncementStrip from "@components/site/AnnouncementStrip";
import SocialLinks from "@components/site/SocialLinks";
import { Icon, Logo, cx } from "@components/ui/kit";
import { Sheet } from "@components/ui/overlay";
import { useAppSelector } from "@store/index";

export type PublicNavKey = "home" | "courses" | "teachers" | "schedule" | "placement" | "grammar" | "about" | "contact" | "library" | "verify" | "";

const NAV: Array<{ key: PublicNavKey; href: string; label: string }> = [
  { key: "home", href: "/", label: "خانه" },
  { key: "courses", href: "/courses", label: "دوره‌ها" },
  { key: "grammar", href: "/grammar", label: "گرامر" },
  { key: "teachers", href: "/teachers", label: "اساتید" },
  { key: "about", href: "/about", label: "درباره ما" },
  { key: "contact", href: "/contact", label: "تماس" },
];

const MENU: Array<{ href: string; label: string; icon: Parameters<typeof Icon>[0]["name"] }> = [
  { href: "/", label: "خانه", icon: "home" },
  { href: "/courses", label: "دوره‌ها", icon: "book" },
  { href: "/grammar", label: "گرامر", icon: "note" },
  { href: "/teachers", label: "اساتید", icon: "users" },
  { href: "/schedule", label: "برنامهٔ کلاس‌ها", icon: "cal" },
  { href: "/placement-request", label: "تعیین سطح رایگان", icon: "target" },
  { href: "/library", label: "کتابخانه", icon: "folder" },
  { href: "/about", label: "درباره ما", icon: "info" },
  { href: "/faq", label: "پرسش‌های پرتکرار", icon: "faq" },
  { href: "/contact", label: "تماس با ما", icon: "mail" },
  { href: "/verify", label: "استعلام گواهی", icon: "shield" },
];

/**
 * Public site header. `tone="hero"` (home page) starts transparent over the hero and turns solid once the page
 * scrolls; every other page gets the white bar.
 */
export default function PublicHeader({ active, tone }: { active: PublicNavKey; tone?: "hero" }) {
  const pathname = usePathname();
  const [menu, setMenu] = useState(false);
  const [scrolled, setScrolled] = useState(false);
  const isAuthed = useAppSelector((s) => s.auth.isAuthenticated);
  const [mounted, setMounted] = useState(false);
  const closeRef = useRef<HTMLButtonElement>(null);

  useEffect(() => setMounted(true), []);
  useEffect(() => setMenu(false), [pathname]);
  useEffect(() => {
    if (menu) closeRef.current?.focus();
  }, [menu]);
  useEffect(() => {
    if (tone !== "hero") return;
    const onScroll = () => setScrolled(window.scrollY > 8);
    onScroll();
    window.addEventListener("scroll", onScroll, { passive: true });
    return () => window.removeEventListener("scroll", onScroll);
  }, [tone]);

  const signedIn = mounted && isAuthed;

  return (
    <>
      <AnnouncementStrip />
      <header className={cx("ptop", tone === "hero" && "on-hero", scrolled && "solid")}>
        <div className="wrap">
          <Logo wordmark={false} size={52} />
          <nav aria-label="ناوبری اصلی">
            {NAV.map((n) => (
              <Link key={n.key} href={n.href} className={cx(active === n.key && "on")} aria-current={active === n.key ? "page" : undefined}>
                {n.label}
              </Link>
            ))}
          </nav>
          <div className="acts">
            <LangSwitch className="dt-x" />
            {signedIn ? (
              <Link className="btn pri rnd sm dt-x" href="/dashboard">
                <Icon name="grid" size="s" />
                پنل من
              </Link>
            ) : (
              <span className="authpill dt-x">
                <Link href="/login">ورود</Link>
                <Link href="/placement-request">ثبت‌نام</Link>
              </span>
            )}
            <Link className="btn ghost sm ic m-only" href={signedIn ? "/dashboard" : "/login"} aria-label={signedIn ? "پنل من" : "ورود"}>
              <Icon name="user" />
            </Link>
            <button type="button" className="btn ghost sm ic menu-b" onClick={() => setMenu(true)} aria-label="منو" aria-expanded={menu}>
              <Icon name="menu" />
            </button>
          </div>
        </div>
      </header>
      <Sheet open={menu} onClose={() => setMenu(false)} label="منو" className="mnav">
        <div className="mnav-h">
          <Logo wordmark={false} size={44} />
          <button ref={closeRef} type="button" className="btn sm ic" onClick={() => setMenu(false)} aria-label="بستن">
            <Icon name="x" />
          </button>
        </div>
        <nav aria-label="منوی موبایل">
          {MENU.map((m) => (
            <Link key={m.href} href={m.href} className={cx(pathname === m.href && "on")} aria-current={pathname === m.href ? "page" : undefined}>
              <Icon name={m.icon} size="s" />
              {m.label}
            </Link>
          ))}
        </nav>
        <div className="mnav-f">
          <Link className="btn rnd bright lg block" href="/placement-request">
            ثبت‌نام و تعیین سطح
          </Link>
          <Link className="btn rnd onnavy lg block" href={signedIn ? "/dashboard" : "/login"}>
            {signedIn ? "ورود به پنل" : "ورود به حساب"}
          </Link>
          <div className="row between">
            <SocialLinks />
            <LangSwitch />
          </div>
        </div>
      </Sheet>
    </>
  );
}
