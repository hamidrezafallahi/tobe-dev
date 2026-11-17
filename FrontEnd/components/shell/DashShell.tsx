"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useEffect, useMemo, useRef, useState, type ReactNode } from "react";

import AppPrompt from "@components/pwa/AppPrompt";
import LangSwitch from "@components/shell/LangSwitch";
import NotificationsMenu from "@components/shell/NotificationsMenu";
import SearchMenu from "@components/shell/SearchMenu";
import { Av, Icon, LoadingCards, Logo, Skeleton, cx, type IconName } from "@components/ui/kit";
import { Sheet } from "@components/ui/overlay";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
import { releaseDevice, setUnreadBadge } from "@lib/push";
import { useApi } from "@lib/useApi";
import type { HomeworkInbox, ReviewAdmin } from "@models/index";
import type { StaffDashboard } from "@models/redesign";
import type { ContactRequestList } from "@models/siteContent";
import { clearSession } from "@store/authSlice";
import { useAppDispatch, useAppSelector } from "@store/index";
import { useAuthReady } from "@store/provider";

type NavItem = { href: string; label: MessageKey; icon: IconName; badge?: number; directorOnly?: boolean };
type NavGroup = { title?: MessageKey; items: NavItem[] };
export type ShellRole = "student" | "teacher" | "staff" | "director" | "dev";

export function shellRole(role?: string | null): ShellRole {
  if (role === "Developer") return "dev";
  if (role === "Director") return "director";
  if (role === "Staff") return "staff";
  if (role === "Teacher") return "teacher";
  return "student";
}

function navFor(role: ShellRole, badges: Record<string, number>): NavGroup[] {
  if (role === "student")
    return [
      {
        items: [
          { href: "/dashboard", label: "shell.nav.home", icon: "home" },
          { href: "/dashboard/calendar", label: "shell.nav.calendar", icon: "cal" },
          { href: "/dashboard/homework", label: "shell.nav.homework", icon: "inbox", badge: badges.homework },
          { href: "/dashboard/learn", label: "shell.nav.learn", icon: "route" },
          { href: "/dashboard/words", label: "shell.nav.myWords", icon: "words", badge: badges.words },
          { href: "/dashboard/my-grammar", label: "shell.nav.myGrammar", icon: "note" },
          { href: "/dashboard/placement", label: "shell.nav.placementTest", icon: "target" },
          { href: "/library", label: "shell.nav.library", icon: "folder" },
          { href: "/grammar", label: "shell.nav.grammarLessons", icon: "book" },
          { href: "/dashboard/invoices", label: "shell.nav.invoices", icon: "receipt" },
        ],
      },
    ];
  if (role === "teacher")
    return [
      {
        items: [
          { href: "/dashboard", label: "shell.nav.myClasses", icon: "home" },
          { href: "/dashboard/calendar", label: "shell.nav.calendar", icon: "cal" },
          { href: "/dashboard/recordings", label: "shell.nav.recordings", icon: "rec" },
        ],
      },
      {
        title: "shell.group.resources",
        items: [
          { href: "/dashboard/question-bank", label: "shell.nav.questionBank", icon: "layers" },
          { href: "/dashboard/grammar", label: "shell.nav.grammar", icon: "note" },
          { href: "/dashboard/vocabulary", label: "shell.nav.vocabulary", icon: "words" },
          { href: "/dashboard/library", label: "shell.nav.library", icon: "folder" },
        ],
      },
    ];
  if (role === "dev")
    return [
      {
        title: "shell.group.devTools",
        items: [
          { href: "/dashboard/session-quality", label: "shell.nav.sessionQuality", icon: "signal" },
          { href: "/dashboard/features", label: "shell.nav.features", icon: "toggle" },
          { href: "/dashboard/backup", label: "shell.nav.backup", icon: "db" },
        ],
      },
    ];
  const groups: NavGroup[] = [
    {
      title: "shell.group.ops",
      items: [
        { href: "/dashboard", label: "shell.nav.overview", icon: "home" },
        { href: "/dashboard/director", label: "shell.nav.director", icon: "chart", directorOnly: true },
        { href: "/dashboard/users", label: "shell.nav.users", icon: "users" },
        { href: "/dashboard/classes", label: "shell.nav.classes", icon: "grid" },
        { href: "/dashboard/calendar", label: "shell.nav.calendar", icon: "cal" },
        { href: "/dashboard/terms", label: "shell.nav.terms", icon: "flag" },
        { href: "/dashboard/programs", label: "shell.nav.programs", icon: "layers" },
        { href: "/dashboard/schedules", label: "shell.nav.schedules", icon: "clock" },
        { href: "/dashboard/broadcasts", label: "shell.nav.broadcasts", icon: "megaphone" },
      ],
    },
    {
      title: "shell.group.money",
      items: [
        { href: "/dashboard/fees", label: "shell.nav.fees", icon: "card" },
        { href: "/dashboard/debtors", label: "shell.nav.debtors", icon: "alert", badge: badges.debtors },
        { href: "/dashboard/revenue", label: "shell.nav.revenue", icon: "trend", directorOnly: true },
      ],
    },
    {
      title: "shell.group.teaching",
      items: [
        { href: "/dashboard/library", label: "shell.nav.library", icon: "folder" },
        { href: "/dashboard/recordings", label: "shell.nav.recordings", icon: "rec", directorOnly: true },
        { href: "/dashboard/grammar", label: "shell.nav.grammar", icon: "note" },
        { href: "/dashboard/vocabulary", label: "shell.nav.vocabulary", icon: "words" },
        { href: "/dashboard/placement/admit", label: "shell.nav.admit", icon: "target" },
        { href: "/dashboard/placement/manage", label: "shell.nav.placementTests", icon: "quiz" },
        { href: "/dashboard/question-bank", label: "shell.nav.questionBank", icon: "quiz" },
      ],
    },
    {
      title: "shell.group.publicSite",
      items: [
        { href: "/dashboard/placement-requests", label: "shell.nav.placementRequests", icon: "phone", badge: badges.requests },
        { href: "/dashboard/contact-requests", label: "shell.nav.contactRequests", icon: "mail", badge: badges.contacts },
        { href: "/dashboard/feedback", label: "shell.nav.feedback", icon: "bulb", directorOnly: true },
        { href: "/dashboard/reviews", label: "shell.nav.reviews", icon: "star", badge: badges.reviews },
        { href: "/dashboard/faqs", label: "shell.nav.faqs", icon: "faq" },
        { href: "/dashboard/announcement-bars", label: "shell.nav.announcementBars", icon: "megaphone" },
        { href: "/dashboard/teacher-profiles", label: "shell.nav.teacherProfiles", icon: "user" },
        { href: "/dashboard/course-pages", label: "shell.nav.coursePages", icon: "file" },
        { href: "/dashboard/articles", label: "shell.nav.articles", icon: "note" },
        { href: "/dashboard/theme-settings", label: "shell.nav.theme", icon: "palette", directorOnly: true },
      ],
    },
    {
      title: "shell.group.tools",
      items: [
        { href: "/dashboard/audit", label: "shell.nav.audit", icon: "hist", directorOnly: true },
        { href: "/dashboard/backup", label: "shell.nav.backup", icon: "db", directorOnly: true },
      ],
    },
  ];
  return groups
    .map((g) => ({ ...g, items: g.items.filter((i) => !i.directorOnly || role === "director") }))
    .filter((g) => g.items.length > 0);
}

const TABS: Record<ShellRole, Array<[string, MessageKey, IconName]>> = {
  student: [["/dashboard", "shell.tab.home", "home"], ["/dashboard/calendar", "shell.tab.calendar", "cal"], ["/dashboard/homework", "shell.tab.homework", "inbox"], ["/dashboard/learn", "shell.tab.learn", "route"]],
  teacher: [["/dashboard", "shell.tab.classes", "home"], ["/dashboard/calendar", "shell.tab.calendar", "cal"], ["/dashboard/question-bank", "shell.tab.questions", "layers"], ["/dashboard/library", "shell.tab.library", "folder"]],
  staff: [["/dashboard", "shell.tab.home", "home"], ["/dashboard/classes", "shell.tab.classes", "grid"], ["/dashboard/users", "shell.tab.users", "users"], ["/dashboard/debtors", "shell.tab.money", "card"]],
  director: [["/dashboard", "shell.tab.home", "home"], ["/dashboard/director", "shell.tab.director", "chart"], ["/dashboard/classes", "shell.tab.classes", "grid"], ["/dashboard/debtors", "shell.tab.money", "card"]],
  dev: [["/dashboard/session-quality", "shell.tab.quality", "signal"], ["/dashboard/features", "shell.tab.flags", "toggle"], ["/", "shell.tab.site", "globe"], ["/account/password", "shell.tab.password", "key"]],
};

function isActive(pathname: string, href: string, all: string[]) {
  if (href === "/dashboard") return pathname === "/dashboard";
  if (pathname === href) return true;
  if (!pathname.startsWith(`${href}/`)) return false;
  // Prefer the most specific match (e.g. /dashboard/placement/admit over /dashboard/placement).
  return !all.some((h) => h !== href && h.startsWith(`${href}/`) && (pathname === h || pathname.startsWith(`${h}/`)));
}

/** Grey rows in place of the nav while the role is unknown, sized like the real items so nothing jumps. */
function NavSkeleton() {
  return (
    <div aria-hidden="true" style={{ pointerEvents: "none" }}>
      {[70, 55, 62, 48, 66, 52].map((w, i) => (
        <div key={i} className="s-i">
          <Skeleton h={20} w={20} style={{ flex: "none", borderRadius: 6 }} />
          <div className="skel lx" style={{ height: 12, width: `${w}%` }} />
        </div>
      ))}
    </div>
  );
}

function useBadges(role: ShellRole | null) {
  const isStudent = role === "student";
  const isStaff = role === "staff" || role === "director";
  const inbox = useApi<HomeworkInbox>(isStudent ? "Assignments/inbox" : null, { id: "shell-inbox" });
  const words = useApi<{ dueCount: number }>(isStudent ? "WordBank/stats" : null, { id: "shell-words" });
  const staff = useApi<StaffDashboard>(isStaff ? "StaffDashboard" : null, { id: "shell-staff" });
  const reviews = useApi<ReviewAdmin[]>(isStaff ? "Reviews/admin?status=Pending&take=50" : null, { id: "shell-reviews" });
  const contacts = useApi<ContactRequestList>(isStaff ? "ContactRequests?isReviewed=false&pageSize=1" : null, { id: "shell-contacts" });
  return {
    homework: inbox.data?.open.filter((h) => h.submissionStatus == null || h.submissionStatus === "Draft" || h.submissionStatus === 0).length ?? 0,
    words: words.data?.dueCount ?? 0,
    requests: staff.data?.newPlacementRequests ?? 0,
    debtors: staff.data?.overdueInvoices ?? 0,
    reviews: reviews.data?.length ?? 0,
    contacts: contacts.data?.unreviewedCount ?? 0,
  };
}

/**
 * Holds dashboard pages back until the saved session is restored, because they pick endpoints and access notes
 * from the role in their first render. Until then (on the server and while hydrating too) the neutral shell stands
 * in, and for signed-out visitors it redirects to the login page.
 */
export function DashGate({ children }: { children: ReactNode }) {
  const ready = useAuthReady();
  const signedIn = useAppSelector((s) => s.auth.isAuthenticated);
  return ready && signedIn ? <>{children}</> : <DashShell title="">{null}</DashShell>;
}

export default function DashShell({
  title,
  back,
  children,
}: {
  /** Title in the phone app bar. */
  title: string;
  /** Back link in the phone app bar (detail pages). */
  back?: string;
  children: ReactNode;
}) {
  const { t, num, roleLabel } = useI18n();
  const pathname = usePathname();
  const router = useRouter();
  const dispatch = useAppDispatch();
  const ready = useAuthReady();
  const { user, role: rawRole, isAuthenticated } = useAppSelector((s) => s.auth);
  // Null until the saved session is restored (always on the server and while hydrating): the shell stays neutral
  // instead of guessing, since a guess shows staff the student panel and fires the wrong role's badge queries.
  const role = ready && isAuthenticated ? shellRole(rawRole) : null;
  const [more, setMore] = useState(false);
  const searchRef = useRef<HTMLInputElement>(null);
  const badges = useBadges(role);

  useEffect(() => {
    if (ready && !isAuthenticated) router.replace(`/login?next=${encodeURIComponent(pathname)}`);
  }, [ready, isAuthenticated, pathname, router]);
  useEffect(() => setMore(false), [pathname]);
  useEffect(() => {
    function onKey(e: KeyboardEvent) {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "k") {
        e.preventDefault();
        searchRef.current?.focus();
      }
    }
    document.addEventListener("keydown", onKey);
    return () => document.removeEventListener("keydown", onKey);
  }, []);

  const groups = useMemo(() => (role ? navFor(role, badges) : []), [role, badges]);
  const allHrefs = useMemo(() => groups.flatMap((g) => g.items.map((i) => i.href)), [groups]);
  const name = user?.fullName || roleLabel(rawRole) || t("shell.userFallback");

  async function logout() {
    await releaseDevice();
    setUnreadBadge(0);
    await fetch("/auth/logout", { method: "POST", credentials: "include" }).catch(() => undefined);
    dispatch(clearSession());
    router.push("/login");
  }

  const link = (it: NavItem) => {
    const on = isActive(pathname, it.href, allHrefs);
    return (
      <Link key={it.href} href={it.href} className={cx("s-i", on && "on", it.badge ? "dot" : "")} title={t(it.label)} aria-current={on ? "page" : undefined}>
        <Icon name={it.icon} />
        <span className="lx">{t(it.label)}</span>
        {it.badge ? <span className="cnt">{num(it.badge)}</span> : null}
      </Link>
    );
  };

  return (
    <div className="dash">
      <a className="skip-link" href="#main">
        {t("shell.skip")}
      </a>
      <aside className="side">
        <div className="s-brand">
          <Logo sub={role ? t(`shell.ctx.${role}`) : undefined} />
        </div>
        <nav aria-label={t("shell.sidebar")}>
          {role ? (
            groups.map((g, gi) => (
              <div key={g.title ?? gi}>
                {g.title ? <div className="s-g">{t(g.title)}</div> : null}
                {gi ? <div className="s-gsep" aria-hidden="true" /> : null}
                {g.items.map(link)}
              </div>
            ))
          ) : (
            <NavSkeleton />
          )}
        </nav>
        <div className="s-user">
          <Av name={name} />
          <div className="col grow lx" style={{ gap: 0 }}>
            <b className="sm" style={{ whiteSpace: "nowrap", overflow: "hidden", textOverflow: "ellipsis" }}>
              {name}
            </b>
            <span className="xs mut">{roleLabel(rawRole)}</span>
          </div>
          <Link className="btn ghost sm ic lx" href="/account/password" aria-label={t("shell.changePassword")}>
            <Icon name="key" size="s" />
          </Link>
          <button type="button" className="btn ghost sm ic lx" onClick={() => void logout()} aria-label={t("shell.logout")}>
            <Icon name="logout" className="flip" />
          </button>
        </div>
      </aside>

      <div className="dmain">
        <header className="dtop">
          <div className="mtitle">
            {back ? (
              <Link className="btn ghost sm ic" href={back} aria-label={t("shell.back")}>
                <Icon name="arrowR" />
              </Link>
            ) : (
              <Logo wordmark={false} size={32} href={null} />
            )}
            <span>{title}</span>
          </div>
          {role !== "dev" ? <SearchMenu inputRef={searchRef} /> : <span className="grow dt-x" />}
          {role !== "dev" ? <span className="kbd dt-x d-only">Ctrl K</span> : null}
          <div className="row gap-xs ms-auto">
            <LangSwitch className="dt-x" />
            <NotificationsMenu />
            <span className="row gap-s d-only" style={{ paddingInlineStart: 8 }}>
              <Av name={name} size="s" />
              <span className="sm m6">{name}</span>
            </span>
            <button type="button" className="tm-only" onClick={() => setMore(true)} aria-label={t("shell.account")}>
              <Av name={name} size="s" />
            </button>
          </div>
        </header>
        <div className="dbody">
          <main className="inner" id="main">
            {role ? <AppPrompt /> : null}
            {role ? children : <LoadingCards n={3} />}
          </main>
        </div>
      </div>

      <nav className="tabbar" aria-label={t("shell.bottomNav")}>
        {role
          ? TABS[role].map(([href, label, icon]) => (
              <Link key={href} href={href} className={isActive(pathname, href, allHrefs) ? "on" : ""}>
                <Icon name={icon} />
                {t(label)}
              </Link>
            ))
          : [0, 1, 2, 3].map((i) => (
              <div key={i} className="col gap-xs" style={{ alignItems: "center", paddingTop: 9 }} aria-hidden="true">
                <Skeleton h={23} w={23} style={{ borderRadius: 7 }} />
                <Skeleton h={9} w={32} />
              </div>
            ))}
        <button type="button" onClick={() => setMore(true)}>
          <Icon name="menu" />
          {t("shell.more")}
        </button>
      </nav>

      <Sheet open={more} onClose={() => setMore(false)} label={t("shell.allSections")}>
        <div className="row between">
          <div className="h3">{t("shell.allSections")}</div>
          <button type="button" className="btn ghost sm ic" onClick={() => setMore(false)} aria-label={t("shell.close")}>
            <Icon name="x" />
          </button>
        </div>
        {groups.map((g, gi) => (
          <div key={g.title ?? gi}>
            {g.title ? (
              <div className="xs faint m6" style={{ margin: "14px 4px 6px" }}>
                {t(g.title)}
              </div>
            ) : (
              <div style={{ height: 10 }} />
            )}
            <div className="g" style={{ ["--c" as string]: 4, ["--ct" as string]: 4, ["--cm" as string]: 3, gap: 8 }}>
              {g.items.map((it) => {
                const on = isActive(pathname, it.href, allHrefs);
                return (
                  <Link
                    key={it.href}
                    href={it.href}
                    className="col gap-xs"
                    style={{ alignItems: "center", textAlign: "center", padding: "12px 6px", borderRadius: 14, background: on ? "var(--teal-1)" : "var(--paper)", fontSize: 12.5, fontWeight: 600, position: "relative" }}
                  >
                    <Icon name={it.icon} />
                    {t(it.label)}
                    {it.badge ? (
                      <span className="pill bad" style={{ position: "absolute", top: 6, insetInlineEnd: 6, height: 18, paddingInline: 6 }}>
                        {num(it.badge)}
                      </span>
                    ) : null}
                  </Link>
                );
              })}
            </div>
          </div>
        ))}
        <div className="row" style={{ marginTop: 16, padding: 12, borderRadius: 14, background: "var(--paper)" }}>
          <Av name={name} />
          <div className="grow">
            <div className="m6 sm">{name}</div>
            <div className="xs mut">{roleLabel(rawRole)}</div>
          </div>
          <Link className="btn sec sm" href="/account/password">
            <Icon name="key" size="s" />
            {t("shell.password")}
          </Link>
          <button type="button" className="btn bad-o sm" onClick={() => void logout()}>
            {t("shell.logout")}
          </button>
        </div>
        <div className="row" style={{ marginTop: 10, justifyContent: "center" }}>
          <LangSwitch />
        </div>
      </Sheet>
    </div>
  );
}
