"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useEffect, useRef, useState } from "react";

import LangSwitch from "@components/shell/LangSwitch";
import AnnouncementStrip from "@components/site/AnnouncementStrip";
import SocialLinks from "@components/site/SocialLinks";
import { Icon, Logo, cx } from "@components/ui/kit";
import { Sheet } from "@components/ui/overlay";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
import { useAppSelector } from "@store/index";

export type PublicNavKey = "home" | "courses" | "programs" | "teachers" | "schedule" | "placement" | "grammar" | "vocabulary" | "articles" | "about" | "contact" | "library" | "verify" | "";

const NAV: Array<{ key: PublicNavKey; href: string; label: MessageKey }> = [
  { key: "home", href: "/", label: "pub.nav.home" },
  { key: "programs", href: "/programs", label: "programPublic.title" },
  { key: "grammar", href: "/grammar", label: "pub.nav.grammar" },
  { key: "vocabulary", href: "/vocabulary", label: "pub.nav.vocabulary" },
  { key: "articles", href: "/articles", label: "pub.nav.articles" },
  { key: "teachers", href: "/teachers", label: "pub.nav.teachers" },
  { key: "about", href: "/about", label: "pub.nav.about" },
  { key: "contact", href: "/contact", label: "pub.nav.contact" },
];

const MENU: Array<{ href: string; label: MessageKey; icon: Parameters<typeof Icon>[0]["name"] }> = [
  { href: "/", label: "pub.nav.home", icon: "home" },
  { href: "/programs", label: "programPublic.title", icon: "layers" },
  { href: "/courses", label: "programPublic.legacy", icon: "book" },
  { href: "/grammar", label: "pub.nav.grammar", icon: "note" },
  { href: "/vocabulary", label: "pub.nav.vocabulary", icon: "book" },
  { href: "/vocabulary/practice", label: "pub.nav.vocabPractice", icon: "target" },
  { href: "/articles", label: "pub.nav.articles", icon: "note" },
  { href: "/teachers", label: "pub.nav.teachers", icon: "users" },
  { href: "/schedule", label: "pub.nav.schedule", icon: "cal" },
  { href: "/placement-request", label: "pub.nav.placement", icon: "target" },
  { href: "/library", label: "pub.nav.library", icon: "folder" },
  { href: "/about", label: "pub.nav.about", icon: "info" },
  { href: "/faq", label: "pub.nav.faq", icon: "faq" },
  { href: "/contact", label: "pub.nav.contactUs", icon: "mail" },
  { href: "/verify", label: "pub.nav.verify", icon: "shield" },
  { href: "/feedback", label: "pub.nav.feedback", icon: "bulb" },
];

/**
 * Public site header. `tone="hero"` (home page) starts transparent over the hero and turns solid once the page
 * scrolls; every other page gets the white bar.
 */
export default function PublicHeader({ active, tone }: { active: PublicNavKey; tone?: "hero" }) {
  const { t } = useI18n();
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
        <div className="mx-auto flex h-(--ptop-h) w-full max-w-[1240px] items-center gap-3 px-4 sm:gap-4 sm:px-7 desktop:gap-7 desktop:px-10">
          <Logo wordmark={false} size={52} />
          <nav aria-label={t("pub.mainNav")}>
            {NAV.map((n) => (
              <Link key={n.key} href={n.href} className={cx(active === n.key && "on")} aria-current={active === n.key ? "page" : undefined}>
                {t(n.label)}
              </Link>
            ))}
          </nav>
          <div className="acts">
            <LangSwitch className="dt-x" />
            {signedIn ? (
              <Link className="btn pri rnd sm dt-x" href="/dashboard">
                <Icon name="grid" size="s" />
                {t("pub.myPanel")}
              </Link>
            ) : (
              <span className="authpill dt-x">
                <Link href="/login">{t("pub.login")}</Link>
                <Link href="/placement-request">{t("pub.signup")}</Link>
              </span>
            )}
            <button type="button" className="btn ghost sm ic menu-b" onClick={() => setMenu(true)} aria-label={t("pub.menu")} aria-expanded={menu}>
              <Icon name="menu" />
            </button>
          </div>
        </div>
      </header>
      <Sheet open={menu} onClose={() => setMenu(false)} label={t("pub.menu")} className="mnav">
        <div className="mnav-h">
          <Logo wordmark={false} size={44} />
          <button ref={closeRef} type="button" className="btn sm ic" onClick={() => setMenu(false)} aria-label={t("pub.close")}>
            <Icon name="x" />
          </button>
        </div>
        <nav aria-label={t("pub.mobileNav")}>
          {MENU.map((m) => (
            <Link key={m.href} href={m.href} className={cx(pathname === m.href && "on")} aria-current={pathname === m.href ? "page" : undefined}>
              <Icon name={m.icon} size="s" />
              {t(m.label)}
            </Link>
          ))}
        </nav>
        <div className="mnav-f">
          <Link className="btn rnd bright lg block" href="/placement-request">
            {t("pub.signupPlacement")}
          </Link>
          <Link className="btn rnd onnavy lg block" href={signedIn ? "/dashboard" : "/login"}>
            {signedIn ? t("pub.toPanel") : t("pub.toAccount")}
          </Link>
          <div className="flex items-center gap-3 justify-between">
            <SocialLinks />
            <LangSwitch />
          </div>
        </div>
      </Sheet>
    </>
  );
}
