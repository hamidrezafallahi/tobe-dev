"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useEffect, useMemo, useRef, useState, type ReactNode } from "react";

import LangSwitch from "@components/shell/LangSwitch";
import NotificationsMenu from "@components/shell/NotificationsMenu";
import SearchMenu from "@components/shell/SearchMenu";
import { Av, Icon, LoadingCards, Logo, Skeleton, cx, type IconName } from "@components/ui/kit";
import { Sheet } from "@components/ui/overlay";
import { fa, ROLE_FA } from "@lib/fa";
import { useApi } from "@lib/useApi";
import type { HomeworkInbox, ReviewAdmin } from "@models/index";
import type { StaffDashboard } from "@models/redesign";
import type { ContactRequestList } from "@models/siteContent";
import { clearSession } from "@store/authSlice";
import { useAppDispatch, useAppSelector } from "@store/index";
import { useAuthReady } from "@store/provider";

type NavItem = { href: string; label: string; icon: IconName; badge?: number; directorOnly?: boolean };
type NavGroup = { title?: string; items: NavItem[] };
export type ShellRole = "student" | "teacher" | "staff" | "director" | "dev";

export function shellRole(role?: string | null): ShellRole {
  if (role === "Developer") return "dev";
  if (role === "Director") return "director";
  if (role === "Staff") return "staff";
  if (role === "Teacher") return "teacher";
  return "student";
}

const CTX: Record<ShellRole, string> = {
  student: "پنل زبان‌آموز",
  teacher: "پنل استاد",
  staff: "پنل کارمند",
  director: "پنل مدیر",
  dev: "ابزار فنی",
};

function navFor(role: ShellRole, badges: Record<string, number>): NavGroup[] {
  if (role === "student")
    return [
      {
        items: [
          { href: "/dashboard", label: "خانه", icon: "home" },
          { href: "/dashboard/calendar", label: "تقویم", icon: "cal" },
          { href: "/dashboard/homework", label: "تکالیف", icon: "inbox", badge: badges.homework },
          { href: "/dashboard/learn", label: "مسیر یادگیری", icon: "route" },
          { href: "/dashboard/words", label: "واژه‌های من", icon: "words", badge: badges.words },
          { href: "/dashboard/my-grammar", label: "گرامر من", icon: "note" },
          { href: "/dashboard/placement", label: "آزمون تعیین سطح", icon: "target" },
          { href: "/library", label: "کتابخانه", icon: "folder" },
          { href: "/grammar", label: "درس‌های گرامر", icon: "book" },
          { href: "/dashboard/invoices", label: "فاکتورها", icon: "receipt" },
        ],
      },
    ];
  if (role === "teacher")
    return [
      {
        items: [
          { href: "/dashboard", label: "کلاس‌های من", icon: "home" },
          { href: "/dashboard/calendar", label: "تقویم", icon: "cal" },
          { href: "/dashboard/recordings", label: "ضبط کلاس‌ها", icon: "rec" },
        ],
      },
      {
        title: "منابع",
        items: [
          { href: "/dashboard/question-bank", label: "بانک سؤال", icon: "layers" },
          { href: "/dashboard/grammar", label: "گرامر", icon: "note" },
          { href: "/dashboard/vocabulary", label: "واژه‌ها", icon: "words" },
          { href: "/dashboard/library", label: "کتابخانه", icon: "folder" },
        ],
      },
    ];
  if (role === "dev")
    return [
      {
        title: "ابزار فنی",
        items: [
          { href: "/dashboard/session-quality", label: "کیفیت جلسه", icon: "signal" },
          { href: "/dashboard/features", label: "پرچم‌ها و تنظیمات", icon: "toggle" },
          { href: "/dashboard/backup", label: "بک‌آپ و بازیابی", icon: "db" },
        ],
      },
    ];
  const groups: NavGroup[] = [
    {
      title: "عملیات",
      items: [
        { href: "/dashboard", label: "نمای کلی", icon: "home" },
        { href: "/dashboard/director", label: "نمای مدیر", icon: "chart", directorOnly: true },
        { href: "/dashboard/users", label: "کاربران", icon: "users" },
        { href: "/dashboard/classes", label: "کلاس‌ها", icon: "grid" },
        { href: "/dashboard/calendar", label: "تقویم", icon: "cal" },
        { href: "/dashboard/terms", label: "ترم‌ها", icon: "flag" },
        { href: "/dashboard/programs", label: "کاتالوگ دوره‌ها", icon: "layers" },
        { href: "/dashboard/schedules", label: "برنامهٔ هفتگی", icon: "clock" },
      ],
    },
    {
      title: "مالی",
      items: [
        { href: "/dashboard/fees", label: "شهریه", icon: "card" },
        { href: "/dashboard/debtors", label: "بدهکاران", icon: "alert", badge: badges.debtors },
        { href: "/dashboard/revenue", label: "درآمد ترم", icon: "trend", directorOnly: true },
      ],
    },
    {
      title: "تدریس",
      items: [
        { href: "/dashboard/library", label: "کتابخانه", icon: "folder" },
        { href: "/dashboard/recordings", label: "ضبط کلاس‌ها", icon: "rec", directorOnly: true },
        { href: "/dashboard/grammar", label: "گرامر", icon: "note" },
        { href: "/dashboard/vocabulary", label: "واژه‌ها", icon: "words" },
        { href: "/dashboard/placement/admit", label: "پذیرش از تعیین سطح", icon: "target" },
        { href: "/dashboard/question-bank", label: "بانک سؤال", icon: "quiz" },
      ],
    },
    {
      title: "سایت عمومی",
      items: [
        { href: "/dashboard/placement-requests", label: "درخواست‌های تعیین سطح", icon: "phone", badge: badges.requests },
        { href: "/dashboard/contact-requests", label: "درخواست‌های تماس", icon: "mail", badge: badges.contacts },
        { href: "/dashboard/reviews", label: "نظرات", icon: "star", badge: badges.reviews },
        { href: "/dashboard/faqs", label: "پرسش‌های پرتکرار", icon: "faq" },
        { href: "/dashboard/announcement-bars", label: "نوار اعلان", icon: "megaphone" },
        { href: "/dashboard/teacher-profiles", label: "صفحهٔ اساتید", icon: "user" },
        { href: "/dashboard/course-pages", label: "صفحهٔ دوره‌ها", icon: "file" },
        { href: "/dashboard/theme-settings", label: "تم سایت", icon: "palette", directorOnly: true },
      ],
    },
    {
      title: "ابزار",
      items: [
        { href: "/dashboard/audit", label: "حسابرسی", icon: "hist", directorOnly: true },
        { href: "/dashboard/backup", label: "بک‌آپ و بازیابی", icon: "db", directorOnly: true },
      ],
    },
  ];
  return groups
    .map((g) => ({ ...g, items: g.items.filter((i) => !i.directorOnly || role === "director") }))
    .filter((g) => g.items.length > 0);
}

const TABS: Record<ShellRole, Array<[string, string, IconName]>> = {
  student: [["/dashboard", "خانه", "home"], ["/dashboard/calendar", "تقویم", "cal"], ["/dashboard/homework", "تکالیف", "inbox"], ["/dashboard/learn", "یادگیری", "route"]],
  teacher: [["/dashboard", "کلاس‌ها", "home"], ["/dashboard/calendar", "تقویم", "cal"], ["/dashboard/question-bank", "سؤال‌ها", "layers"], ["/dashboard/library", "کتابخانه", "folder"]],
  staff: [["/dashboard", "خانه", "home"], ["/dashboard/classes", "کلاس‌ها", "grid"], ["/dashboard/users", "کاربران", "users"], ["/dashboard/debtors", "مالی", "card"]],
  director: [["/dashboard", "خانه", "home"], ["/dashboard/director", "مدیر", "chart"], ["/dashboard/classes", "کلاس‌ها", "grid"], ["/dashboard/debtors", "مالی", "card"]],
  dev: [["/dashboard/session-quality", "کیفیت", "signal"], ["/dashboard/features", "پرچم‌ها", "toggle"], ["/", "سایت", "globe"], ["/account/password", "رمز", "key"]],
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
  const name = user?.fullName || ROLE_FA[rawRole ?? ""] || "کاربر";

  async function logout() {
    await fetch("/auth/logout", { method: "POST", credentials: "include" }).catch(() => undefined);
    dispatch(clearSession());
    router.push("/login");
  }

  const link = (it: NavItem) => {
    const on = isActive(pathname, it.href, allHrefs);
    return (
      <Link key={it.href} href={it.href} className={cx("s-i", on && "on", it.badge ? "dot" : "")} title={it.label} aria-current={on ? "page" : undefined}>
        <Icon name={it.icon} />
        <span className="lx">{it.label}</span>
        {it.badge ? <span className="cnt">{fa(it.badge)}</span> : null}
      </Link>
    );
  };

  return (
    <div className="dash">
      <a className="skip-link" href="#main">
        پرش به محتوا
      </a>
      <aside className="side">
        <div className="s-brand">
          <Logo sub={role ? CTX[role] : undefined} />
        </div>
        <nav aria-label="ناوبری داشبورد">
          {role ? (
            groups.map((g, gi) => (
              <div key={g.title ?? gi}>
                {g.title ? <div className="s-g">{g.title}</div> : null}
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
            <span className="xs mut">{ROLE_FA[rawRole ?? ""] ?? ""}</span>
          </div>
          <Link className="btn ghost sm ic lx" href="/account/password" aria-label="تغییر رمز">
            <Icon name="key" size="s" />
          </Link>
          <button type="button" className="btn ghost sm ic lx" onClick={() => void logout()} aria-label="خروج">
            <Icon name="logout" className="flip" />
          </button>
        </div>
      </aside>

      <div className="dmain">
        <header className="dtop">
          <div className="mtitle">
            {back ? (
              <Link className="btn ghost sm ic" href={back} aria-label="بازگشت">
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
            <button type="button" className="tm-only" onClick={() => setMore(true)} aria-label="حساب کاربری">
              <Av name={name} size="s" />
            </button>
          </div>
        </header>
        <div className="dbody">
          <main className="inner" id="main">
            {role ? children : <LoadingCards n={3} />}
          </main>
        </div>
      </div>

      <nav className="tabbar" aria-label="ناوبری پایین">
        {role
          ? TABS[role].map(([href, label, icon]) => (
              <Link key={href} href={href} className={isActive(pathname, href, allHrefs) ? "on" : ""}>
                <Icon name={icon} />
                {label}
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
          بیشتر
        </button>
      </nav>

      <Sheet open={more} onClose={() => setMore(false)} label="همهٔ بخش‌ها">
        <div className="row between">
          <div className="h3">همهٔ بخش‌ها</div>
          <button type="button" className="btn ghost sm ic" onClick={() => setMore(false)} aria-label="بستن">
            <Icon name="x" />
          </button>
        </div>
        {groups.map((g, gi) => (
          <div key={g.title ?? gi}>
            {g.title ? (
              <div className="xs faint m6" style={{ margin: "14px 4px 6px" }}>
                {g.title}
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
                    {it.label}
                    {it.badge ? (
                      <span className="pill bad" style={{ position: "absolute", top: 6, insetInlineEnd: 6, height: 18, paddingInline: 6 }}>
                        {fa(it.badge)}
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
            <div className="xs mut">{ROLE_FA[rawRole ?? ""] ?? ""}</div>
          </div>
          <Link className="btn sec sm" href="/account/password">
            <Icon name="key" size="s" />
            رمز
          </Link>
          <button type="button" className="btn bad-o sm" onClick={() => void logout()}>
            خروج
          </button>
        </div>
        <div className="row" style={{ marginTop: 10, justifyContent: "center" }}>
          <LangSwitch />
        </div>
      </Sheet>
    </div>
  );
}
