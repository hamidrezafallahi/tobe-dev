# ROADMAP.md — Language Institute Execution Roadmap

> **وضعیت سند:** برنامهٔ اجرایی فازبندی‌شده  
> **هم‌تراز با:** `PRODUCT.md` + `DOMAIN.md` + وضعیت فعلی ریپو  
> **تاریخ شروع برنامه:** 2026-08-12  
> **فرض تیم:** ۱–۲ مهندس فول‌استک + مالک محصول پاره‌وقت  
> **واحد فاز:** deliverable قابل ادغام (نه شعار اپیک)

---

## 0) قانون اجرا (رک و لازم‌الاجرا)

1. **فاز یعنی خروجی قابل دمو روی staging**، نه «۵۰٪ کار شده».
2. اولویت‌ها: `P0` بلاک‌کنندهٔ تولید / `P1` ارزش عملیاتی آموزشگاه / `P2` کیفیت و مقیاس / `P3` خوشگل/آینده.
3. اگر AV کلاس زنده خراب است، هیچ فاز Assessment/Marketing شروع نشود.
4. تاریخ‌ها **تقویمی پیشنهادی**اند؛ اگر لغزید، ترتیب را حفظ کن نه غرور تاریخ را.
5. هر فاز باید بهInvariantهای `DOMAIN.md` احترام بگذارد.
6. از فاز P030 به بعد، بدون پایلوت واقعی با حداقل ۱ کلاس واقعی، اولویت بازاریابی صفر است.
7. SFU/marketplace/AI native = خارج از این ۱۰۰ فاز مگر جایگزینی صریح با تصمیم جدید.

### نمادها
- **Pri:** P0 / P1 / P2 / P3  
- **Dep:** وابستگی به شماره فاز  
- **DoD:** تعریف اتمام کوتاه

---

## 1) نمای موج‌ها (Macro)

| موج | فازها | پنجرهٔ تقریبی | هدف |
|-----|-------|----------------|------|
| W0 Stabilize | P001–P012 | 2026-08-12 → 2026-09-15 | هستهٔ فعلی را از «دمو» به «قابل اتکا» |
| W1 Institute Ops | P013–P032 | 2026-09-16 → 2026-11-15 | ترم، ثبت‌نام واقعی، حضور، اعلان |
| W2 Learning Loop | P033–P052 | 2026-11-16 → 2027-01-31 | تکلیف، آزمون، نمره، ماژول |
| W3 Billing | P053–P068 | 2027-02-01 → 2027-03-31 | شهریه، فاکتور، وصول |
| W4 Classroom Prod | P069–P084 | 2027-04-01 → 2027-05-31 | TURN، کنترل معلم، استحکام AV |
| W5 Trust & Scale-lite | P085–P100 | 2027-06-01 → 2027-08-15 | گواهی، گزارش، i18n، hardening، پایلوت قفل |

> جمع: **۱۰۰ فاز خرد** در حدود ۱۲ ماه تقویمی با بافر واقعی برای یک تیم کوچک.

### الحاقیه معماری — 2026-08-24

| ID | وضعیت | عنوان | DoD |
|----|--------|-------|-----|
| ARCH-01 | **Done** | جداسازی repository و unit of work بین Domain، Application و Infrastructure | قراردادها در `Domain.Interfaces`، پیاده‌سازی EF و DI در `Infrastructure.Repository`، بدون `DbSet` در Application، build سبز |
| ARCH-02 | **Done** | تفکیک Application به Commands/Queries و CommandHandler/QueryHandler مطابق الگوی مرجع | هر feature فایل‌های request و handler جدا دارد؛ helperهای مشترک در `Handler/Shared` |

---

## 2) معیارهای پیشرفت سراسری (هر موج سبز شود)

| متریک | هدف ورود موج بعد |
|------|-------------------|
| Join success (internal) | ≥ 90% سپس ≥ 95% |
| p95 API auth'd | < 300ms مسیرهای اصلی |
| Sev-1 open bugs در classroom | 0 قبل از W4 پایان |
| Staff spreadsheet dependency | حذف برای enroll/attendance/invoice |
| Pilot classes running fully in-system | ≥ 1 سپس ≥ 3 |

---

## 3) فازهای اجرایی (P001–P100)

### W0 — Stabilize Current Core (P001–P012)

| ID | تاریخ هدف | Pri | عنوان | Dep | DoD |
|----|-----------|-----|--------|-----|-----|
| P001 | 2026-08-14 | P0 | قفل اسناد PRODUCT/DOMAIN/ROADMAP در ریپو و لینک از README | — | سه فایل merge؛ README اشاره دارد |
| P002 | 2026-08-16 | P0 | ماتریس Authorization واقعی روی همهٔ Controllerها | P001 | تست نقش‌ها: Student به Users admin نرسد |
| P003 | 2026-08-18 | P0 | Unique enrollment `(ClassId,StudentUserId)` + تست تداخل | P002 | duplicate enroll = 409/DomainException |
| P004 | 2026-08-20 | P0 | Enforce ظرفیت هنگام enroll در Application/Domain | P003 | نفر ۱۱ رد می‌شود |
| P005 | 2026-08-22 | P0 | Join LiveSession فقط Teacher کلاس یا enrolled Active | P004 | کاربر غریبه 403 |
| P006 | 2026-08-25 | P0 | بستن session: جلوگیری از join/chat بعد از Close | P005 | تست integration |
| P007 | 2026-08-27 | P1 | Preflight دستگاه/مجوز mic-cam در UI قبل از Join | P005 | پیام خطای قابل فهم فارسی/انگلیسی |
| P008 | 2026-08-29 | P0 | لاگ ساختاریافتهٔ classroom (join/leave/signal errors) | P006 | در staging قابل tail |
| P009 | 2026-09-02 | P0 | Smoke scripts AV/signal در CI یا دستی مستند+سبز | P008 | اسکریپت‌های موجود پایدار و README/USER_TODO به‌روز |
| P010 | 2026-09-05 | P1 | اصلاح UX داشبورد اسکلت (Student/Teacher home حداقلی واقعی) | P002 | هر نقش صفحهٔ خانگی با دادهٔ واقعی می‌بیند |
| P011 | 2026-09-10 | P0 | سیاست رمز seed + چرخش + MustChangePassword پایه | P002 | seed password در prod ممنوع بدون rotate |
| P012 | 2026-09-15 | P0 | **Gate A:** ۵ کاربر همزمان Join روی staging با چک‌لیست | P007–P011 | گزارش Gate A امضا می‌شود |

---

### W1 — Institute Operations (P013–P032)

| ID | تاریخ هدف | Pri | عنوان | Dep | DoD |
|----|-----------|-----|--------|-----|-----|
| P013 | 2026-09-18 | P0 | Entity `AcademicTerm` + CRUD Staff/Director | P012 | ترم Open/Closed |
| P014 | 2026-09-20 | P0 | اتصال `CourseClass.TermId` + migration دادهٔ Legacy-Term | P013 | کلاس بدون ترم نماند |
| P015 | 2026-09-23 | P1 | Entity `Program` + `Course` کاتالوگ | P014 | ساخت کلاس از روی Course ممکن |
| P016 | 2026-09-25 | P0 | نرمال‌سازی Level به CEFR code list | P015 | سطح آزاد بی‌قانون حذف/محدود |
| P017 | 2026-09-28 | P0 | Enrollment Status machine (Pending/Active/Dropped/…) | P014 | انتقال وضعیت با Audit اولیه |
| P018 | 2026-10-01 | P0 | UI Staff: enroll/drop/list فیلتر وضعیت | P017 | بدون اکسل برای یک کلاس آزمایشی |
| P019 | 2026-10-04 | P1 | Waitlist + offer وقتی ظرفیت آزاد شد | P018 | صف کار می‌کند |
| P020 | 2026-10-07 | P1 | Transfer دانش‌آموز بین کلاس‌ها با تاریخچه | P018 | مبدأ TransferredOut، مقصد Active |
| P021 | 2026-10-10 | P0 | `ClassSessionOccurrence` generator از Schedule | P014 | برای ۴ هفته جلو occurrence ساخته شود |
| P022 | 2026-10-13 | P1 | تقویم UI (معلم/دانش‌آموز) بر اساس Occurrence | P021 | دکمهٔ Join روی occurrence روز |
| P023 | 2026-10-16 | P0 | AttendanceRecord دستی معلم | P021 | Present/Late/Absent/Excused |
| P024 | 2026-10-18 | P1 | Attendance از LiveSession (auto-assist) | P023 + P012 | پیشنهاد خودکار + تأیید معلم |
| P025 | 2026-10-21 | P1 | گزارش حضور کلاس برای Staff (جدول+CSV) | P023 | CSV download |
| P026 | 2026-10-24 | P1 | تشخیص تداخل زمانی معلم در Schedules | P021 | هشدار هنگام ذخیره |
| P027 | 2026-10-27 | P1 | PlacementTest نسخهٔ ۱ (MCQ) + Attempt | P016 | recommended level ذخیره می‌شود |
| P028 | 2026-10-30 | P1 | جریان Staff: نتیجهٔ placement → پیشنهاد کلاس | P027 + P018 | مسیر پذیرش کوتاه |
| P029 | 2026-11-03 | P1 | Announcement سطح کلاس | P018 | دانش‌آموز در home می‌بیند |
| P030 | 2026-11-06 | P1 | Notification in-app برای announce + session soon | P029 | زنگولهٔ ساده |
| P031 | 2026-11-10 | P2 | Email notification حداقل برای session reminder | P030 | یک provider (SMTP) روی staging |
| P032 | 2026-11-15 | P0 | **Gate B:** یک ترم آزمایشی بدون اکسل enroll/attend | P018–P025 | چک‌لیست Gate B |

---

### W2 — Learning Loop (P033–P052)

| ID | تاریخ هدف | Pri | عنوان | Dep | DoD |
|----|-----------|-----|--------|-----|-----|
| P033 | 2026-11-18 | P0 | `ClassModule` + مرتب‌سازی مواد | P032 | معلم ماژول می‌سازد |
| P034 | 2026-11-21 | P1 | اتصال Grammar/Library به Module | P033 | دانش‌آموز مسیر مرتب می‌بیند |
| P035 | 2026-11-24 | P0 | Assignment entity + ایجاد توسط معلم | P033 | due date + max score |
| P036 | 2026-11-27 | P0 | Submission متن/فایل + وضعیت | P035 | دانش‌آموز تحویل می‌دهد |
| P037 | 2026-11-30 | P0 | Gradinq queue معلم + feedback | P036 | نمره + توضیح |
| P038 | 2026-12-03 | P1 | Late submission policy | P037 | AllowLate/reject درست کار می‌کند |
| P039 | 2026-12-06 | P1 | محدودیت حجم/نوع فایل submission | P036 | validation سرور |
| P040 | 2026-12-10 | P0 | Quiz MCQ/TF + Attempt امتیاز خودکار | P033 | یک آزمون پایلوت |
| P041 | 2026-12-14 | P1 | بانک سؤال سطح‌دار (minimal) | P040 | reuse سؤال بین کلاس‌ها محدود |
| P042 | 2026-12-17 | P1 | Gradebook per class (جدول) | P037 + P040 | وزن‌های پیش‌فرض |
| P043 | 2026-12-20 | P1 | تنظیم وزن نمره per Course/Class | P042 | ذخیرهٔ policy |
| P044 | 2026-12-24 | P1 | خروجی CSV نمرات برای Staff | P042 | فایل معتبر |
| P045 | 2026-12-28 | P2 | Rubric ساده برای Writing (اختیاری سبک) | P037 | ۳ معیار |
| P046 | 2027-01-04 | P1 | ProgressSnapshot (حضور+تکلیف+آزمون) | P024 + P042 | progress در student home |
| P047 | 2027-01-08 | P1 | بهبود Grammar authoring (MD preview/publish flow) | P034 | draft→publish واضح |
| P048 | 2027-01-12 | P1 | ACL سخت محتوا: دانش‌آموز فقط کلاس خودش | P034 | تست امنیتی |
| P049 | 2027-01-16 | P2 | لینک خارجی داخل Module (Classroom-like) | P033 | URL با عنوان |
| P050 | 2027-01-20 | P1 | Homework inbox دانش‌آموز (باز/گذشته) | P036 | یک صفحهٔ واحد |
| P051 | 2027-01-24 | P2 | اعلان due-soon برای تکلیف | P030 + P035 | in-app (+email اگر P031) |
| P052 | 2027-01-31 | P0 | **Gate C:** یک کلاس کامل با ماژول+تکلیف+نمره | P033–P042 | Gate C امضا |

---

### W3 — Billing (P053–P068)

| ID | تاریخ هدف | Pri | عنوان | Dep | DoD |
|----|-----------|-----|--------|-----|-----|
| P053 | 2027-02-03 | P0 | FeePlan برای Course/Class+Term | P032 | مبلغ تعریف می‌شود |
| P054 | 2027-02-06 | P0 | Invoice + LineItems | P053 + P017 | صادر از روی enrollment |
| P055 | 2027-02-09 | P0 | PaymentRecord دستی (نقد/کارت/واریز) | P054 | رسید ثبت می‌شود |
| P056 | 2027-02-12 | P0 | وضعیت Invoice و Overdue job ساده | P055 | status درست |
| P057 | 2027-02-15 | P1 | سیاست Activate-on-Pay (feature flag) | P017 + P055 | PendingPayment تا پرداخت |
| P058 | 2027-02-18 | P1 | UI Staff مالی: بدهکاران، جستجو | P056 | لیست معوقه |
| P059 | 2027-02-21 | P1 | Receipt PDF | P055 | دانلود/چاپ |
| P060 | 2027-02-24 | P1 | Invoice PDF | P054 | قالب آموزشگاه |
| P061 | 2027-02-27 | P1 | تخفیف خطی روی Invoice با Audit | P054 | net درست |
| P062 | 2027-03-03 | P2 | Credit note / void امن | P055 | بدون پاک‌کردن تاریخچه |
| P063 | 2027-03-07 | P1 | گزارش درآمد ترم (Director) | P056 | جمع Paid در بازه |
| P064 | 2027-03-12 | P2 | اتصال اولیهٔ درگاه آنلاین محلی (اختیاری) | P055 | sandbox موفق؛ قابل خاموشی |
| P065 | 2027-03-16 | P1 | دانش‌آموز: مشاهدهٔ فاکتورها/وضعیت پرداخت | P056 | read-only |
| P066 | 2027-03-20 | P2 | یادآوری بدهی (in-app/email) | P031 + P056 | قالب مشخص |
| P067 | 2027-03-25 | P1 | تست‌های دامنهٔ مالی (INV-40..42) | P055–P062 | suite سبز |
| P068 | 2027-03-31 | P0 | **Gate D:** یک ترم پایلوت با وصول دستی کامل | P058–P063 | Gate D امضا |

---

### W4 — Classroom Production Hardening (P069–P084)

| ID | تاریخ هدف | Pri | عنوان | Dep | DoD |
|----|-----------|-----|--------|-----|-----|
| P069 | 2027-04-03 | P0 | TURN server در docker/prod و مستند | P012 | تست پشت NAT دو شبکه |
| P070 | 2027-04-06 | P0 | ICE restart / reconnect UX | P069 | قطع کوتاه بازیابی می‌شود |
| P071 | 2027-04-09 | P0 | Teacher: mute-all / mute one | P012 | کنترل اعمال می‌شود |
| P072 | 2027-04-11 | P0 | Teacher: kick + LockJoin | P071 | فرد اخراج‌شده برنمی‌گردد تا unlock |
| P073 | 2027-04-14 | P1 | Raise hand + Teacher acknowledge | P071 | state sync |
| P074 | 2027-04-17 | P1 | Waiting room ساده (اختیاری flag) | P072 | تأیید ورود |
| P075 | 2027-04-20 | P1 | Whiteboard sync پایدار + clear teacher | P012 | ۲ کلاینت همزمان بدون drift فاحش |
| P076 | 2027-04-23 | P1 | Media share معلم از Library با state | P075 | همه همان آیتم را می‌بینند |
| P077 | 2027-04-26 | P1 | Chat moderation (delete/hide) + rate limit | P006 | ضد اسپم |
| P078 | 2027-04-29 | P2 | Session quality telemetry (packet loss proxy/logs) | P069 | داشبورد سادهٔ Dev |
| P079 | 2027-05-03 | P1 | اتصال LiveSession اجباری به Occurrence | P021 | بدون occurrence یتیم در ترم جدید |
| P080 | 2027-05-07 | P2 | Breakout rooms v1 (۲ گروه) | P071 | فقط اگر AV پایدار |
| P081 | 2027-05-10 | P1 | Recording metadata (شروع/پایان/مسیر) بدون وعدهٔ کامل | P079 | فلگ Available/Failed |
| P082 | 2027-05-14 | P1 | ظرفیت و وضعیت اتاق در UI شفاف | P072 | پیام «۱۰/۱۰ پر» |
| P083 | 2027-05-20 | P0 | تست میدانی ۲۰ جلسهٔ داخلی / چک‌لیست شبکه | P069–P077 | گزارش موفقیت Join |
| P084 | 2027-05-31 | P0 | **Gate E:** Join success ≥ 95% داخلی + mute/kick | P083 | Gate E امضا |

---

### W5 — Trust, Certificates, i18n, Pilot Lock (P085–P100)

| ID | تاریخ هدف | Pri | عنوان | Dep | DoD |
|----|-----------|-----|--------|-----|-----|
| P085 | 2027-06-03 | P0 | AuditLog برای enroll/pay/role/grade/kick | P068 + P084 | جستجوی Director |
| P086 | 2027-06-07 | P1 | Certificate Attendance بر اساس درصد حضور | P025 + P046 | PDF + serial |
| P087 | 2027-06-10 | P1 | Certificate Completion با شروط نمره+حضور | P086 + P042 | صدور مشروط |
| P088 | 2027-06-14 | P1 | صفحهٔ تایید عمومی certificate با کد (اختیاری محدود) | P087 | verify page |
| P089 | 2027-06-18 | P1 | i18n کامل FA/EN برای سطوح اصلی UI | P010 | سوییچ زبان پایدار |
| P090 | 2027-06-22 | P1 | تاریخ شمسی در UI عملیاتی Staff | P089 | ترم/فاکتور شمسی |
| P091 | 2027-06-26 | P2 | Parent/Guardian read-only portal | P085 | حضور/نمره/فاکتور فرزند |
| P092 | 2027-06-30 | P1 | Backup/restore تمرین‌شده + runbook | P068 | restore تست‌شده |
| P093 | 2027-07-05 | P1 | Rate limit auth/chat/upload در edge/API | P077 | abuse تست |
| P094 | 2027-07-10 | P1 | Accessibility پایه (keyboard, labels, contrast) | P089 | چک‌لیست a11y |
| P095 | 2027-07-15 | P2 | Feature flags برای سیاست‌های institute | P057 | flags در config |
| P096 | 2027-07-20 | P1 | داشبورد Director: ظرفیت، حضور، وصول، churn ساده | P063 + P025 | یک صفحه |
| P097 | 2027-07-25 | P1 | پاکسازی نقش Developer از UI آموزشی؛ ابزار جدا | P085 | جداسازی سطح دسترسی |
| P098 | 2027-08-01 | P0 | پایلوت ۳ کلاس واقعی end-to-end (۹ قدم PRODUCT) | P084 + P068 + P052 | گزارش پایلوت |
| P099 | 2027-08-08 | P0 | رفع Sev-1/Sev-2 پایلوت + فریز فیچر | P098 | فقط bugfix |
| P100 | 2027-08-15 | P0 | **Gate F / Public Ready:** ادعای «سایت آموزشگاهی کامل» مجاز | P099 | چک‌لیست ۹ قدمی سبز |

### پس از P100 — UI Quality Track (جدا از فازهای محصول)

این موارد فاز جدید محصول نیستند و منطق دامنه، API، SignalR و WebRTC را تغییر نمی‌دهند:

| ID | وضعیت | عنوان | DoD |
|----|--------|-------|-----|
| UI-01 | Done — 2026-08-24 | polish پوسته داشبورد و responsive پایه | build فرانت سبز؛ فرم/جدول بدون شکستن viewport |
| UI-02 | Done — 2026-08-24 | responsive کلاس زنده | Chat/Whiteboard در موبایل bottom sheet؛ پنل دسکتاپ حفظ شود |
| UI-03 | Open | ممیزی صفحات پرترافیک | کلاس‌ها، تقویم، تکلیف، کاربران و مالی در عرض ۳۶۰ تا ۱۴۴۰ بررسی شوند |
| UI-04 | Open | تأیید بصری واقعی کلاس | Playwright/manual با backend و حساب معتبر؛ keyboard/focus و safe-area |

---

## 4) فازهای موازی پیشنهادی (اگر نفر دوم آزاد شد)

این‌ها جایگزین P0 نمی‌شوند؛ موازی با P1/P2:

| موازی | هم‌زمان با | شرح |
|-------|------------|------|
| UX polish public landing | W1 | برند + CTA؛ بدون scope creep |
| Object storage migration | W2–W3 | اگر حجم فایل درد شد |
| SMS provider ایران | بعد P031 | فقط اگر email کافی نبود |
| PWA installability | W4 | قبل از native |
| Observability (OpenTelemetry) | W4–W5 | برای prod |

---

## 5) صریحاً بعد از P100 (Backlog ممنوعه تا Gate F)

این‌ها را در backlog جدا نگه دار؛ داخل ۱۰۰ فاز قاتی نکن:

1. SFU (LiveKit/Mediasoup/Agora) و ظرفیت >۱۰  
2. Native mobile apps  
3. AI lesson summary / AI tutor  
4. Marketplace مدرس  
5. LTI ecosystem  
6. حسابداری کامل / حقوق و دستمزد  
7. Multi-tenant SaaS برای فروش به آموزشگاه‌های دیگر  
8. Placement speaking با AI  
9. Content marketplace عمومی  
10. Breakthrough gamification Duolingo-style  

---

## 6) تقویم تصمیم‌های معماری (با تاریخ تصمیم، نه پیاده‌سازی الزامی)

| تاریخ تصمیم | موضوع | خروجی لازم |
|-------------|--------|------------|
| 2026-09-15 (با Gate A) | آیا TURN از همین الان در staging اجباری شود؟ | بله/خیر + مسئول |
| 2026-11-15 (Gate B) | Activate-on-pay پیش‌فرض آموزشگاه؟ | flag default |
| 2027-01-31 (Gate C) | وزن نمرات استاندارد مؤسسه | جدول وزن |
| 2027-03-31 (Gate D) | درگاه آنلاین لازم است یا دستی کافی؟ | go/no-go P064 |
| 2027-05-31 (Gate E) | آیا mesh تا ۱۲ ماه دیگر کافی است یا RFP برای SFU؟ | تصمیم کتبی |
| 2027-08-15 (Gate F) | آیا محصول برای شعبهٔ دوم / زبان دوم گسترش یابد؟ | scope سال ۲ |

---

## 7) تعریف اولویت وقتی تاریخ می‌لغزد

اگر از برنامه عقب افتادی، این ترتیب cull است:

1. هرچه P3 است → به بعد از P100 برو  
2. Breakout / Waiting room / Rubric / Parent portal را عقب بینداز  
3. درگاه آنلاین را عقب بینداز؛ مالی دستی را نگه دار  
4. i18n کامل را به FA-first تقلیل بده اگر EN لازم نیست  
5. **هرگز** عقب ننداز: AuthZ، capacity، attendance، invoice دستی، TURN، mute/kick  

---

## 8) چک‌لیست Gateها (خلاصهٔ اجرایی)

### Gate A (2026-09-15)
- [ ] نقش‌ها قفل  
- [ ] enroll ظرفیت‌دار  
- [ ] join امن  
- [ ] ۵ نفر همزمان AV  
- [ ] seed password hygiene  

### Gate B (2026-11-15)
- [ ] Term  
- [ ] Enrollment status  
- [ ] Occurrence  
- [ ] Attendance  
- [ ] Staff بدون اکسل برای پایلوت کوچک  

### Gate C (2027-01-31)
- [ ] Module  
- [ ] Assignment/Submission/Grade  
- [ ] Quiz پایه  
- [ ] Gradebook  

### Gate D (2027-03-31)
- [x] FeePlan  
- [x] Invoice/Payment  
- [x] Debt report  
- [x] Receipt  

### Gate E (2027-05-31)
- [x] TURN  
- [x] Reconnect  
- [x] Mute/Kick/Lock  
- [x] Join ≥ 95% تست داخلی  

### Gate F (2027-08-15)
- [ ] مسیر ۹ قدمی PRODUCT §8 روی ≥۳ کلاس واقعی  
- [ ] Audit  
- [ ] Certificate  
- [ ] Backup restore  
- [ ] Sev-1 = 0  

---

## 9) نحوهٔ کار Agent / تیم روی این Roadmap

برای هر فاز در Cursor:

```
فاز: P0xx
هدف: <عنوان>
محدوده: فقط این فاز
قوانین: PRODUCT.md + DOMAIN.md
DoD: <از جدول>
خارج از محدوده: هر چیز دیگر
```

اگر Agent شروع کرد SFU/AI/Marketplace بسازد: **رد کن**. خارج از نقشه است.

---

## 10) وضعیت فعلی نسبت به نقشه (صادقانه)

| ناحیه | واقعیت امروز |
|------|---------------|
| Auth/Roles/Class/Live/Library/Grammar | اسکلت قابل اتکا بعد از W0 |
| Term/Occurrence/Attendance/Waitlist | تقریباً صفر → W1 |
| Assignment/Quiz/Gradebook | صفر → W2 |
| Billing | صفر → W3 |
| TURN/Teacher controls production-grade | ناکافی → W4 |
| Certificate/Audit/i18n کامل | ناکافی → W5 |

**یعنی:** شما «نیمهٔ دموی classroom» را دارید، نه «سایت آموزشگاهی کامل». این roadmap دقیقاً همان فاصله را پر می‌کند — بدون خودفریبی.

---

## 11) خلاصهٔ یک‌خطی

۱۲ ماه، ۱۰۰ فاز خرد، ۶ Gate؛ اول ثبات و عملیات آموزشگاه و پول و AV، آخر گواهی و گزارش — و تا Gate F هیچ ادعا و هیچ distraction براق.
