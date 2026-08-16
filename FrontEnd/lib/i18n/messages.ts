import type { Locale } from "@lib/i18n/locale";

/** Nested message map for main UI shells (P089). */
export type MessageTree = {
  [key: string]: string | MessageTree;
};

export const messages: Record<Locale, MessageTree> = {
  fa: {
    lang: {
      fa: "فارسی",
      en: "English",
      switch: "زبان",
    },
    nav: {
      home: "خانه",
      schedule: "برنامه",
      grammar: "گرامر",
      library: "کتابخانه",
      verify: "تایید گواهی",
      dashboard: "داشبورد",
      login: "ورود",
      logout: "خروج",
      management: "مدیریت",
    },
    footer: {
      tagline: "سامانه آموزش آنلاین",
    },
    home: {
      headline: "آموزش زبان با کلاس زنده، منابع گرامر و کتابخانه چندرسانه‌ای",
      sub: "از برنامه هفتگی تا ورود به کلاس آنلاین — همه در یک سامانه یکپارچه.",
      ctaLogin: "ورود به حساب",
      ctaSchedule: "مشاهده برنامه",
      ctaVerify: "تایید گواهی",
      liveTitle: "کلاس زنده",
      liveBody: "ویدیو، گفتگو و وایت‌بورد هم‌زمان برای مدرس و زبان‌آموز.",
      grammarTitle: "گرامر ساخت‌یافته",
      grammarBody: "درس‌های موضوعی با دانلود PDF و سطح‌بندی واضح.",
      libraryTitle: "کتابخانه رسانه",
      libraryBody: "PDF، صوت و ویدیو برای تمرین داخل و خارج از کلاس.",
    },
    auth: {
      title: "ورود به سامانه",
      subtitle: "با حساب مؤسسه وارد شوید",
      email: "ایمیل",
      password: "رمز عبور",
      submit: "ورود",
      submitting: "در حال ورود…",
      failed: "ورود ناموفق بود",
      networkError: "خطا در ارتباط با سرور",
      userFallback: "کاربر",
    },
    dashboard: {
      sidebar: "داشبورد",
      overview: "نمای کلی",
      users: "کاربران",
      classes: "کلاس‌ها",
      calendar: "تقویم",
      terms: "ترم‌ها",
      programs: "کاتالوگ",
      fees: "شهریه",
      debtors: "بدهکاران",
      revenue: "درآمد ترم",
      sessionQuality: "کیفیت جلسه",
      features: "پرچم‌ها / ابزار",
      audit: "حسابرسی",
      schedules: "برنامه",
      library: "کتابخانه",
      grammar: "گرامر",
      placement: "سطح‌سنجی",
      questionBank: "بانک سؤال",
      myClasses: "کلاس‌های من",
      homework: "تکالیف",
      invoices: "فاکتورها",
    },
    public: {
      scheduleTitle: "برنامه کلاس‌ها",
      scheduleSub: "زمان‌بندی هفتگی مؤسسه",
      loading: "در حال بارگذاری…",
      sampleFallback: "نمایش نمونه (API در دسترس نیست)",
      grammarTitle: "گرامر",
      grammarSub: "درس‌های گرامر قابل مطالعه و دانلود",
      grammarSample: "نمونه محلی",
      libraryTitle: "کتابخانه",
      librarySub: "منابع چندرسانه‌ای برای تمرین",
    },
    verify: {
      title: "تایید گواهی",
      subtitle:
        "کد سریال روی گواهی را وارد کنید. بررسی عمومی و محدود است؛ نیازی به ورود نیست.",
      serial: "کد سریال",
      hash: "اثر انگشت داده (اختیاری)",
      hashPlaceholder: "برای ضدجعل ساده",
      serialPlaceholder: "مثلاً ATT-20260815-AB12CD34",
      submit: "بررسی اعتبار",
      submitting: "در حال بررسی…",
      serialRequired: "کد سریال گواهی را وارد کنید.",
      notFound: "گواهی با این کد یافت نشد.",
      networkError: "خطا در ارتباط با سرور.",
      valid: "گواهی معتبر است.",
      type: "نوع",
      student: "دانش‌آموز",
      class: "کلاس",
      serialLabel: "سریال",
      issuedAt: "تاریخ صدور",
      attendance: "حضور",
      finalGrade: "نمره نهایی",
      fingerprint: "اثر انگشت",
      hashMatch: "اثر انگشت داده مطابقت دارد.",
      hashMismatch: "اثر انگشت داده مطابقت ندارد.",
      typeAttendance: "گواهی حضور",
      typeCompletion: "گواهی اتمام دوره",
      loading: "بارگذاری…",
    },
  },
  en: {
    lang: {
      fa: "فارسی",
      en: "English",
      switch: "Language",
    },
    nav: {
      home: "Home",
      schedule: "Schedule",
      grammar: "Grammar",
      library: "Library",
      verify: "Verify certificate",
      dashboard: "Dashboard",
      login: "Sign in",
      logout: "Sign out",
      management: "Admin",
    },
    footer: {
      tagline: "Online learning platform",
    },
    home: {
      headline: "Language learning with live classes, grammar, and a media library",
      sub: "From weekly schedules to joining online class — in one platform.",
      ctaLogin: "Sign in",
      ctaSchedule: "View schedule",
      ctaVerify: "Verify certificate",
      liveTitle: "Live classroom",
      liveBody: "Video, chat, and whiteboard together for teacher and student.",
      grammarTitle: "Structured grammar",
      grammarBody: "Topic lessons with PDF downloads and clear levels.",
      libraryTitle: "Media library",
      libraryBody: "PDF, audio, and video for practice in and out of class.",
    },
    auth: {
      title: "Sign in",
      subtitle: "Use your institute account",
      email: "Email",
      password: "Password",
      submit: "Sign in",
      submitting: "Signing in…",
      failed: "Sign-in failed",
      networkError: "Could not reach the server",
      userFallback: "User",
    },
    dashboard: {
      sidebar: "Dashboard",
      overview: "Overview",
      users: "Users",
      classes: "Classes",
      calendar: "Calendar",
      terms: "Terms",
      programs: "Catalog",
      fees: "Fees",
      debtors: "Debtors",
      revenue: "Term revenue",
      sessionQuality: "Session quality",
      features: "Feature flags",
      audit: "Audit",
      schedules: "Schedules",
      library: "Library",
      grammar: "Grammar",
      placement: "Placement",
      questionBank: "Question bank",
      myClasses: "My classes",
      homework: "Homework",
      invoices: "Invoices",
    },
    public: {
      scheduleTitle: "Class schedule",
      scheduleSub: "Institute weekly timetable",
      loading: "Loading…",
      sampleFallback: "Showing sample (API unavailable)",
      grammarTitle: "Grammar",
      grammarSub: "Grammar lessons to read and download",
      grammarSample: "local sample",
      libraryTitle: "Library",
      librarySub: "Multimedia resources for practice",
    },
    verify: {
      title: "Verify certificate",
      subtitle:
        "Enter the serial on the certificate. Public limited check — no sign-in required.",
      serial: "Serial code",
      hash: "Payload fingerprint (optional)",
      hashPlaceholder: "Simple anti-tamper check",
      serialPlaceholder: "e.g. ATT-20260815-AB12CD34",
      submit: "Verify",
      submitting: "Checking…",
      serialRequired: "Enter the certificate serial code.",
      notFound: "No certificate found for this code.",
      networkError: "Could not reach the server.",
      valid: "Certificate is valid.",
      type: "Type",
      student: "Student",
      class: "Class",
      serialLabel: "Serial",
      issuedAt: "Issued",
      attendance: "Attendance",
      finalGrade: "Final grade",
      fingerprint: "Fingerprint",
      hashMatch: "Payload fingerprint matches.",
      hashMismatch: "Payload fingerprint does not match.",
      typeAttendance: "Attendance certificate",
      typeCompletion: "Completion certificate",
      loading: "Loading…",
    },
  },
};

export function lookupMessage(tree: MessageTree, path: string): string | undefined {
  const parts = path.split(".").filter(Boolean);
  let cur: string | MessageTree | undefined = tree;
  for (const part of parts) {
    if (cur == null || typeof cur === "string") return undefined;
    cur = cur[part];
  }
  return typeof cur === "string" ? cur : undefined;
}

export function translate(
  locale: Locale,
  path: string,
  vars?: Record<string, string | number>
): string {
  const raw =
    lookupMessage(messages[locale], path) ??
    lookupMessage(messages.fa, path) ??
    path;
  if (!vars) return raw;
  return Object.entries(vars).reduce(
    (acc, [k, v]) => acc.replaceAll(`{${k}}`, String(v)),
    raw
  );
}

/** Pure helpers for smoke tests (no DOM). */
export function resolveLocaleSwitch(current: Locale, next: Locale): Locale {
  return next === current ? current : next;
}
