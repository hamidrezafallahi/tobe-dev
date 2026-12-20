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
import { apiService } from "@services/apiService";
import { clearSession } from "@store/authSlice";
import { persistor, useAppDispatch, useAppSelector } from "@store/index";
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
        { href: "/dashboard/courses", label: "shell.nav.programs", icon: "layers" },
        { href: "/dashboard/schedules", label: "shell.nav.schedules", icon: "clock" },
        { href: "/dashboard/broadcasts", label: "shell.nav.broadcasts", icon: "megaphone" },
      ],
    },
    {
      title: "shell.group.money",
      items: [
        { href: "/dashboard/fees", label: "shell.nav.fees", icon: "card" },
        { href: "/dashboard/debtors", label: "shell.nav.debtors", icon: "alert", badge: badges.debtors },
        { href: "/dashboard/payment-providers", label: "dashboard.paymentSettings", icon: "card", directorOnly: true },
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
        { href: "/dashboard/articles", label: "shell.nav.articles", icon: "note" },
        { href: "/dashboard/seo", label: "shell.nav.seo", icon: "search", directorOnly: true },
        { href: "/dashboard/seo", label: "shell.nav.seo", icon: "search", directorOnly: true },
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

const dockItem = "relative flex flex-col items-center gap-0.5 pt-[9px]! text-center! [&_svg.i]:size-[23px]!";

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
          <div className="skel hidden desktop:block" style={{ height: 12, width: `${w}%` }} />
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
  const displayName = <><bdi>{name}</bdi>{user?.id ? <> <bdi dir="ltr">#{user.id}</bdi></> : null}</>;

  async function logout() {
    await releaseDevice();
    setUnreadBadge(0);
    const ended = await fetch("/auth/logout", { method: "POST", credentials: "include" }).catch(() => null);
    if (!ended?.ok) window.alert(t("identityAdmin.logoutWarning"));
    dispatch(clearSession());
    dispatch(apiService.util.resetApiState());
    await persistor?.flush();
    window.location.replace("/login");
  }

  const link = (it: NavItem) => {
    const on = isActive(pathname, it.href, allHrefs);
    return (
      <Link
        key={it.href}
        href={it.href}
        title={t(it.label)}
        aria-current={on ? "page" : undefined}
        className={cx(
          "relative mb-0.5 flex h-12 items-center justify-center gap-3 rounded-[10px] text-[14.5px] whitespace-nowrap desktop:mb-0 desktop:h-[42px] desktop:justify-start desktop:px-3",
          on ? "bg-(--teal-1) font-bold text-(--teal-7)!" : "font-medium text-(--muted)! hover:bg-(--teal-0) hover:text-(--ink)!",
          Boolean(it.badge) && "max-desktop:after:absolute max-desktop:after:end-3.5 max-desktop:after:top-2.5 max-desktop:after:size-2 max-desktop:after:rounded-full max-desktop:after:bg-(--live)",
        )}
      >
        <Icon name={it.icon} />
        <span className="hidden desktop:inline">{t(it.label)}</span>
        {it.badge ? <span className="ms-auto hidden h-5 min-w-[22px] place-items-center rounded-[10px] bg-(--live) px-1.5 text-[11.5px] font-bold text-white desktop:grid">{num(it.badge)}</span> : null}
      </Link>
    );
  };

  return (
    <div data-dashboard className="grid h-dvh grid-cols-1 grid-rows-[minmax(0,1fr)_auto] bg-(--paper) sm:grid-cols-[80px_minmax(0,1fr)] sm:grid-rows-none desktop:grid-cols-[264px_minmax(0,1fr)] print:block print:h-auto">
      <a className="skip-link" href="#main">
        {t("shell.skip")}
      </a>
      <aside className="hidden min-h-0 flex-col border-e border-(--line) bg-(--card) sm:flex print:hidden">
        <div className="flex h-18 flex-none items-center justify-center desktop:justify-start desktop:px-5 border-b border-(--line-2) max-desktop:[&_.wm]:hidden!">
          <Logo sub={role ? t(`shell.ctx.${role}`) : undefined} />
        </div>
        <nav aria-label={t("shell.sidebar")} className="flex-1 overflow-auto px-3 pt-2 pb-4 [scrollbar-width:thin]">
          {role ? (
            groups.map((g, gi) => (
              <div key={g.title ?? gi}>
                {g.title ? <div className="hidden px-3 pt-4 pb-1.5 text-[12px] font-semibold text-(--faint) desktop:block">{t(g.title)}</div> : null}
                {gi ? <div className="mx-2.5 my-2 h-px bg-(--line-2) desktop:hidden" aria-hidden="true" /> : null}
                {g.items.map(link)}
              </div>
            ))
          ) : (
            <NavSkeleton />
          )}
        </nav>
        <div className="flex flex-none items-center justify-center gap-2.5 border-t border-(--line-2) py-3.5 desktop:justify-start desktop:px-4">
          <Av name={name} />
          <div className="hidden min-w-0 flex-1 flex-col desktop:flex">
            <b className="sm" style={{ whiteSpace: "nowrap", overflow: "hidden", textOverflow: "ellipsis" }}>
              {displayName}
            </b>
            <span className="xs mut">{roleLabel(rawRole)}</span>
          </div>
          <Link className="btn ghost sm ic max-desktop:hidden!" href="/account/password" aria-label={t("shell.changePassword")}>
            <Icon name="key" size="s" />
          </Link>
          <button type="button" className="btn ghost sm ic max-desktop:hidden!" onClick={() => void logout()} aria-label={t("shell.logout")}>
            <Icon name="logout" className="flip" />
          </button>
        </div>
      </aside>

      <div className="flex min-h-0 min-w-0 flex-col">
        <header className="relative z-20 flex h-15 flex-none items-center gap-1.5 border-b border-(--line) bg-(--card) ps-3 pe-4 sm:h-18 sm:gap-3 sm:px-6 desktop:px-8 max-sm:[&_.dt-x]:hidden! print:hidden">
          <div className="hidden min-w-0 flex-1 items-center gap-2 text-[16px] font-bold text-(--ink) max-sm:flex [&_.mk]:size-8! [&_.mk]:shadow-[0_0_0_1px_var(--line)]">
            {back ? (
              <Link className="btn ghost sm ic" href={back} aria-label={t("shell.back")}>
                <Icon name="arrowR" />
              </Link>
            ) : (
              <Logo wordmark={false} size={32} href={null} />
            )}
            <span className="truncate">{title}</span>
          </div>
          {role !== "dev" ? <SearchMenu inputRef={searchRef} /> : <span className="min-w-0 flex-1 dt-x" />}
          {role !== "dev" ? <span className="d-only rounded-[5px] border border-(--line) px-[5px] py-px font-(family-name:--fm) text-[11px] text-(--faint) [direction:ltr]">Ctrl K</span> : null}
          <div className="flex items-center gap-1 ms-auto">
            <LangSwitch className="dt-x" />
            <NotificationsMenu />
            <span className="d-only flex items-center gap-2 ps-2">
              <Av name={name} size="s" />
              <span className="sm m6">{displayName}</span>
            </span>
            <button type="button" className="tm-only" onClick={() => setMore(true)} aria-label={t("shell.account")}>
              <Av name={name} size="s" />
            </button>
          </div>
        </header>
        <div data-dashboard-scroll className="min-h-0 flex-1 overflow-auto px-4 pt-[18px] pb-7 max-sm:overscroll-y-contain sm:px-6 sm:pt-6 sm:pb-12 desktop:px-8 desktop:pt-8 desktop:pb-14 print:overflow-visible">
          <main className="mx-auto flex max-w-[1200px] flex-col gap-6 max-sm:gap-[18px]" id="main">
            {role ? <AppPrompt /> : null}
            {role ? children : <LoadingCards n={3} />}
          </main>
        </div>
      </div>

      <nav data-dashboard-dock className="hidden grid-cols-5 border-t border-(--line) bg-(--card) pb-[max(8px,env(safe-area-inset-bottom))] text-[11px] font-semibold text-(--faint) max-sm:grid print:hidden" aria-label={t("shell.bottomNav")}>
        {role
          ? TABS[role].map(([href, label, icon]) => (
              <Link key={href} href={href} className={cx(dockItem, isActive(pathname, href, allHrefs) && "text-(--teal-7)! before:absolute before:top-0 before:h-[3px] before:w-8 before:rounded-b-[3px] before:bg-(--teal)")}>
                <Icon name={icon} />
                {t(label)}
              </Link>
            ))
          : [0, 1, 2, 3].map((i) => (
              <div key={i} className="flex flex-col items-center gap-1 pt-[9px]" aria-hidden="true">
                <Skeleton h={23} w={23} style={{ borderRadius: 7 }} />
                <Skeleton h={9} w={32} />
              </div>
            ))}
        <button type="button" onClick={() => setMore(true)} className={dockItem}>
          <Icon name="menu" />
          {t("shell.more")}
        </button>
      </nav>

      <Sheet open={more} onClose={() => setMore(false)} label={t("shell.allSections")}>
        <div className="flex items-center gap-3 justify-between">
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
            <div className="grid grid-cols-3 gap-2 sm:grid-cols-4">
              {g.items.map((it) => {
                const on = isActive(pathname, it.href, allHrefs);
                return (
                  <Link
                    key={it.href}
                    href={it.href}
                    className="flex flex-col gap-1"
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
        <div className="flex items-center gap-3" style={{ marginTop: 16, padding: 12, borderRadius: 14, background: "var(--paper)" }}>
          <Av name={name} />
          <div className="min-w-0 flex-1">
            <div className="m6 sm">{displayName}</div>
            <div className="xs mut">{roleLabel(rawRole)}</div>
          </div>
          <Link className="btn sec sm" href="/account/password">
            <Icon name="key" size="s" />
            {t("shell.changePassword")}
          </Link>
          <button type="button" className="btn bad-o sm" onClick={() => void logout()}>
            {t("shell.logout")}
          </button>
        </div>
        <div className="flex items-center gap-3" style={{ marginTop: 10, justifyContent: "center" }}>
          <LangSwitch />
        </div>
      </Sheet>
    </div>
  );
}
