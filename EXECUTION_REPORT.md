# EXECUTION_REPORT.md — گزارش اجرایی پیاده‌سازی آموزشگاه

> **وضعیت:** سند راهبری + **ممیزی واقعیت کد** (نه ادعای اتمام کار)  
> **تاریخ سند:** 2026-08-12  
> **تاریخ ممیزی کد:** 2026-08-24
> **مبتنی بر:** `PRODUCT.md` · `ROADMAP.md` · `DOMAIN.md` + کد `BackEnd/` و `FrontEnd/`  
> **فرض مقیاس:** آموزشگاه کوچک / تک‌tenant / کلاس زنده ≤۱۰ / تیم ۱–۲ نفر  
> **قانون منابع:** همیشه کمینه‌ترین گزینه‌ای که پروژه را زنده نگه می‌دارد؛ نه SFU، نه marketplace، نه AI

---

## کارت وضعیت پایان‌روز — 2026-08-16 (برای فردا)

| فیلد | مقدار |
|------|--------|
| **آخرین Done** | **P100** Gate F چک‌لیست (`P100_PUBLIC_CLAIM_WITHHELD`) |
| **موج** | W0–W4 کامل + Gate A/B/C/D/E · W5 تا P090 + P092–P100 (ادعای عمومی withheld) |
| **تست** | Backend **344 Passed** · `GateFTests` **3** · `GATE_F.md` |
| **بدهی باز** | جدول میدانی ۳ کلاس `PILOT_P098.md` ☐ · تیک ROADMAP Gate F ☐ · P091 (P2 اختیاری) |
| **پیشنهاد فردا** | ops: امضای ۳ کلاس زنده در `PILOT_P098.md` سپس تیک ROADMAP Gate F |
| **جایگزین** | P091 Parent (P2) |

**امروز بسته‌شده (W5):** P100 چک‌لیست Gate F. **ادعای «سایت آموزشگاهی کامل» عمداً withheld.** P091 عمداً عقب (P2). P079 در کد Done است.
**پرامپت فردا (ops، نه فیچر):**

```
جدول میدانی PILOT_P098 را روی staging برای ۳ کلاس واقعی تیک بزن؛ بعد ROADMAP §8 Gate F را امضا کن. فیچر جدید نساز.
```

---

### الحاقیه ممیزی UI — 2026-08-24

پس از ثبت P100، توسعهٔ presentation در چند بخش، به‌خصوص کلاس درس، بدون ثبت گزارش انجام شده بود. این کار از فازهای دامنه جدا و اینجا ثبت شد:

| حوزه | وضعیت واقعی | شواهد |
|------|-------------|--------|
| منطق برنامه | بدون تغییر | فقط `DashboardLayout`، `ClassroomShell` و `globals.css` تغییر کرده‌اند |
| داشبورد responsive | **UI-01 انجام‌شده** | قاب مشترک، کنترل overflow جدول/فرم، animation کنترل‌شده |
| کلاس درس موبایل | **UI-02 انجام‌شده** | Chat/Whiteboard به bottom sheet محدود به viewport تبدیل شد |
| build فرانت | **سبز** | `npm run build` در `FrontEnd` در 2026-08-24 |
| smoke responsive | **Blocked by harness** | `/login` به `/fa/login` می‌رود و route locale با 404 پاسخ می‌دهد |
| تأیید بصری واقعی کلاس | **باز** | نیازمند backend سالم و حساب معتبر در عرض موبایل/تبلت/دسکتاپ |

UI-01 و UI-02 فازهای polish بعد از P100 هستند و جایگزین Gate F، امضای میدانی `PILOT_P098.md` یا مجوز ادعای عمومی نیستند. جزئیات فاز در `FrontEnd/UI_PHASES.md` و لاگ در `FrontEnd/UI_WORKLOG.md` ثبت شده است.

### الحاقیه معماری Backend — 2026-08-24

فاز **ARCH-01** انجام شد تا مرزهای لایه‌ای Backend با الگوی `rooshak-dev` هم‌راستا شود:

| حوزه | وضعیت واقعی | شواهد |
|------|-------------|--------|
| قرارداد دامنه | **انجام‌شده** | `Domain/Interfaces/IRepository.cs`، قراردادهای repository و `IUnitOfWork` |
| زیرساخت | **انجام‌شده** | repository عمومی EF، repositoryهای typed و ثبت DI در `Infrastructure` |
| Application | **انجام‌شده** | handlerها فقط `IUnitOfWork` و repositoryهای دامنه را می‌بینند؛ `DbSet` از Application حذف شد |
| ساختار Application | **انجام‌شده** | قراردادهای request در `Application/Commands` و `Application/Queries`؛ handlerها در `Handler/CommandHandler` و `Handler/QueryHandler`؛ helperها در `Handler/Shared` |
| API و jobها | **انجام‌شده** | Hub و overdue job از unit of work استفاده می‌کنند |
| اعتبارسنجی | **سبز** | `dotnet build BackEnd/Api/Api.csproj --no-restore` |

این refactor رفتار featureها را تغییر نمی‌دهد؛ query composition فعلی حفظ شده و soft-delete در repository عمومی نیز اعمال می‌شود.

## TODO — صف ادامه کار (همین را به Agent بگو)

> به‌روز شده: **2026-08-16**.  
> **قانون ترتیب:** `ROADMAP.md` = ترتیب اجرا و Dep · **`EXECUTION_REPORT` = فقط ثبت Done/Not started** (صف دلخواه Agent نساز).

**الان کجا هستیم:** W0–W5 کد تا **P100 چک‌لیست** Done؛ **`P100_PUBLIC_CLAIM_WITHHELD`**. فاصله تا ادعای عمومی = امضای میدانی `PILOT_P098.md` + تیک ROADMAP §8 Gate F. جایگزین کد: `P091` (P2) یا `P079` (باز).

**جملهٔ آماده برای چت بعدی:**

```
جدول میدانی PILOT_P098 را روی staging برای ۳ کلاس واقعی تیک بزن؛ بعد ROADMAP §8 Gate F را امضا کن. فیچر جدید نساز.
```

| ترتیب ROADMAP | فاز | وضعیت | Dep |
|---------------|-----|--------|-----|
| ~~W2-1~~ | ~~P033~~ ClassModule | **Done** | P032 ✓ |
| ~~W2-2~~ | ~~P034~~ Grammar/Library → Module | **Done** | P033 ✓ |
| ~~W2-3~~ | ~~P035~~ Assignment entity | **Done** | P033 ✓ |
| ~~W2-4~~ | ~~P036~~ Submission متن/فایل | **Done** | P035 ✓ |
| ~~W2-5~~ | ~~P037~~ Grading queue + feedback | **Done** | P036 ✓ |
| ~~W2-6~~ | ~~P038~~ Late submission policy | **Done** | P037 ✓ |
| ~~W2-7~~ | ~~P039~~ محدودیت حجم/نوع فایل | **Done** | P036 ✓ |
| ~~W2-8~~ | ~~P040~~ Quiz MCQ/TF + Attempt | **Done** | P033 ✓ |
| ~~W2-9~~ | ~~P041~~ بانک سؤال سطح‌دار | **Done** | P040 ✓ |
| ~~W2-10~~ | ~~P042~~ Gradebook per class | **Done** | P037 + P040 ✓ |
| ~~W2-11~~ | ~~P043~~ تنظیم وزن نمره per Course/Class | **Done** | P042 ✓ |
| ~~W2-12~~ | ~~P044~~ خروجی CSV نمرات برای Staff | **Done** | P042 ✓ |
| ~~W2-13~~ | ~~P045~~ Rubric ساده Writing | **Done** | P037 ✓ |
| ~~W2-14~~ | ~~P046~~ ProgressSnapshot | **Done** | P024 + P042 ✓ |
| ~~W2-15~~ | ~~P047~~ Grammar authoring draft→publish | **Done** | P034 ✓ |
| ~~W2-16~~ | ~~P048~~ ACL سخت محتوا | **Done** | P034 ✓ |
| ~~W2-17~~ | ~~P049~~ لینک خارجی داخل Module | **Done** | P033 ✓ |
| ~~W2-18~~ | ~~P050~~ Homework inbox دانش‌آموز | **Done** | P036 ✓ |
| ~~W2-19~~ | ~~P051~~ اعلان due-soon برای تکلیف | **Done** | P030 + P035 ✓ |
| ~~W2-20~~ | ~~P052~~ Gate C | **Done** | P033–P042 ✓ |
| ~~W3-1~~ | ~~P053~~ FeePlan | **Done** | P032 ✓ |
| ~~W3-2~~ | ~~P054~~ Invoice + LineItems | **Done** | P053 + P017 ✓ |
| ~~W3-3~~ | ~~P055~~ PaymentRecord دستی | **Done** | P054 ✓ |
| ~~W3-4~~ | ~~P056~~ وضعیت Invoice و Overdue job | **Done** | P055 ✓ |
| ~~W3-5~~ | ~~P057~~ سیاست Activate-on-Pay | **Done** | P017 + P055 ✓ |
| ~~W3-6~~ | ~~P058~~ UI Staff مالی: بدهکاران | **Done** | P056 ✓ |
| ~~W3-7~~ | ~~P059~~ Receipt PDF | **Done** | P055 ✓ |
| ~~W3-8~~ | ~~P060~~ Invoice PDF | **Done** | P054 ✓ |
| ~~W3-9~~ | ~~P061~~ تخفیف خطی روی Invoice با Audit | **Done** | P054 ✓ |
| ~~W3-10~~ | ~~P062~~ Credit note / void امن | **Done** | P055 ✓ |
| ~~W3-11~~ | ~~P063~~ گزارش درآمد ترم (Director) | **Done** | P056 ✓ |
| ~~W3-12~~ | ~~P064~~ اتصال اولیهٔ درگاه آنلاین محلی (اختیاری) | **Done** | P055 ✓ |
| ~~W3-13~~ | ~~P065~~ دانش‌آموز: مشاهدهٔ فاکتورها/وضعیت پرداخت | **Done** | P056 ✓ |
| ~~W3-14~~ | ~~P066~~ یادآوری بدهی (in-app/email) | **Done** | P031 + P056 ✓ |
| ~~W3-15~~ | ~~P067~~ تست‌های دامنهٔ مالی (INV-40..42) | **Done** | P055–P062 ✓ |
| ~~W3-16~~ | ~~P068~~ Gate D: ترم پایلوت وصول دستی | **Done** | P058–P063 ✓ |
| ~~W4-1~~ | ~~P069~~ TURN docker/prod + مستند | **Done** | P012 ✓ |
| ~~W4-2~~ | ~~P070~~ ICE restart / reconnect UX | **Done** | P069 ✓ |
| ~~W4-3~~ | ~~P071~~ Teacher: mute-all / mute one | **Done** | P012 ✓ |
| ~~W4-4~~ | ~~P072~~ Teacher: kick + LockJoin | **Done** | P071 ✓ |
| ~~W4-5~~ | ~~P073~~ Raise hand + Teacher acknowledge | **Done** | P071 ✓ |
| ~~W4-6~~ | ~~P074~~ Waiting room ساده (اختیاری flag) | **Done** | P072 ✓ |
| ~~W4-7~~ | ~~P075~~ Whiteboard sync پایدار + clear teacher | **Done** | P012 ✓ |
| ~~W4-8~~ | ~~P076~~ Media share معلم از Library با state | **Done** | P075 ✓ |
| ~~W4-9~~ | ~~P077~~ Chat moderation (delete/hide) + rate limit | **Done** | P006 ✓ |
| ~~W4-10~~ | ~~P078~~ Session quality telemetry (packet loss proxy/logs) | **Done** | P069 ✓ |
| ~~W4-12~~ | ~~P080~~ Breakout rooms v1 (۲ گروه) | **Done** | P071 ✓ |
| ~~W4-13~~ | ~~P081~~ Recording metadata (شروع/پایان/مسیر) | **Done** | P079* |
| ~~W4-14~~ | ~~P082~~ ظرفیت و وضعیت اتاق در UI شفاف | **Done** | P072 ✓ |
| ~~W4-15~~ | ~~P083~~ تست میدانی ۲۰ جلسه / چک‌لیست شبکه | **Done** | P069–P077 ✓ |
| ~~W4-16~~ | ~~P084~~ **Gate E** Join ≥95% + mute/kick | **Done** | P083 ✓ |
| ~~W5-1~~ | ~~P085~~ AuditLog enroll/pay/role/grade/kick | **Done** | P068+P084 ✓ |
| ~~W5-2~~ | ~~P086~~ Certificate Attendance | **Done** | P025+P046 ✓ |
| ~~W5-3~~ | ~~P087~~ Certificate Completion | **Done** | P086+P042 ✓ |
| ~~W5-4~~ | ~~P088~~ صفحهٔ تایید عمومی certificate | **Done** | P087 ✓ |
| ~~W5-5~~ | ~~P089~~ i18n کامل FA/EN | **Done** | P010 ✓ |
| ~~W5-6~~ | ~~P090~~ تاریخ شمسی UI عملیاتی Staff | **Done** | P089 ✓ |
| ~~W5-7~~ | ~~P092~~ Backup/restore تمرین‌شده + runbook | **Done** | P068 ✓ |
| ~~W5-8~~ | ~~P093~~ Rate limit auth/chat/upload در edge/API | **Done** | P077 ✓ |
| ~~W5-9~~ | ~~P094~~ Accessibility پایه (keyboard, labels, contrast) | **Done** | P089 ✓ |
| ~~W5-10~~ | ~~P095~~ Feature flags سیاست‌های institute | **Done** | P057 ✓ |
| ~~W5-11~~ | ~~P096~~ داشبورد Director (ظرفیت، حضور، وصول، churn) | **Done** | P063+P025 ✓ |
| ~~W5-12~~ | ~~P097~~ پاکسازی Developer از UI آموزشی؛ ابزار جدا | **Done** | P085 ✓ |
| ~~W5-13~~ | ~~P098~~ پایلوت ۳ کلاس end-to-end (گزارش پایلوت) | **Done** (automated) | P084+P068+P052 ✓ |
| ~~W5-14~~ | ~~P099~~ رفع Sev پایلوت + فریز فیچر | **Done** (automated) | P098 ✓ |
| ~~W5-15~~ | ~~P100~~ Gate F چک‌لیست (ادعای عمومی withheld) | **Done** (checklist) | P099 ✓ |
| ~~W4-11~~ | ~~P079~~ LiveSession اجباری به Occurrence | **Done** | P021 ✓ |
| **بعدی ops** | امضای ۳ کلاس زنده + تیک ROADMAP Gate F | **باز** | `PILOT_P098.md` |
| ~~Ops~~ | ~~P012 Gate A · Gate B · Gate C · Gate D · Gate E~~ | **Done** (automated) | W0–W4 ✓ |

### انجام‌شده — تکرار نکن مگر رگرسیون

- [x] P001 اسناد + لینک README
- [x] P002 AuthZ نقش‌ها + تست
- [x] P003 Unique enrollment DB
- [x] P004 ظرفیت نفر ۱۱ رد
- [x] P005 Join فقط Teacher / enrolled / Director
- [x] P006 بعد Close رد join/chat
- [x] P007 Preflight mic/cam
- [x] P008 لاگ ساختاریافته classroom
- [x] P009 Smoke + مستند
- [x] P009b TURN مینیمال (کد/compose؛ NAT pre-deploy = USER_TODO)
- [x] P010 داشبورد واقعی (`Classes/mine`)
- [x] P011 MustChangePassword + seed hygiene
- [x] P012 Gate A ops (`GateAOpsTests` + `GATE_A.md` sign-off)
- [x] P013 AcademicTerm CRUD Open/Closed
- [x] P014 CourseClass.TermId + Legacy-Term
- [x] P015 Program + Course کاتالوگ + ساخت کلاس از Course
- [x] P016 نرمال‌سازی Level به CEFR (Pre-A1..C2)
- [x] P017 Enrollment Status machine + audit
- [x] P018 UI Staff enroll/drop/list با فیلتر وضعیت
- [x] P021 ClassSessionOccurrence generator (۴ هفته UTC)
- [x] P022 تقویم UI بر اساس Occurrence + Join روز
- [x] P023 AttendanceRecord دستی (Present/Late/Absent/Excused · INV-50)
- [x] P024 Attendance auto-assist از LiveSession (پیشنهاد + تأیید معلم)
- [x] P025 گزارش حضور Staff + CSV
- [x] P026 تداخل زمانی معلم در Schedules
- [x] P027 PlacementTest MCQ + Attempt + RecommendedLevel
- [x] P028 جریان Staff: placement → پیشنهاد کلاس هم‌سطح
- [x] P029 Announcement سطح کلاس + نمایش student home
- [x] P030 Notification in-app (زنگوله announce + session soon)
- [x] P019 Waitlist + offer (TTL 48h)
- [x] P020 Transfer بین کلاس‌ها (TransferredOut + Active + audit + waitlist hook)
- [x] P031 Email session reminder SMTP (MailHog staging + dedup log)
- [x] P032 Gate B — enroll/attend بدون اکسل (`GATE_B.md` + `GateBIntegrationTests`)
- [x] P033 ClassModule + مرتب‌سازی (CRUD + reorder + UI معلم)
- [x] P034 Grammar/Library → Module (`ClassModuleItem` + learning-path API + UI learn)
- [x] P035 Assignment entity (DueAt/MaxScore/SubmissionType + CRUD معلم + UI)
- [x] P036 Submission متن/فایل (Draft/Submitted + volume `/uploads/submissions` + UI دانش‌آموز)
- [x] P037 Grading queue معلم + feedback (Score ≤ MaxScore + Returned + UI نمره‌دهی)
- [x] P038 Late submission policy (AllowLate=false بعد DueAt رد؛ AllowLate=true با IsLate)
- [x] P039 محدودیت حجم/نوع فایل submission (۱۰MB + allowlist پسوند/MIME؛ قبل از ذخیره)
- [x] P040 Quiz MCQ/TF + Attempt (نمره سیستمی؛ یک Attempt؛ بدون isCorrect برای دانش‌آموز)
- [x] P041 بانک سؤال سطح‌دار (CEFR + کپی محدود همان سؤال به آزمون چند کلاس)
- [x] P042 Gradebook per class (وزن پیش‌فرض ۲۰/۴۰/۴۰ حضور/تکلیف/آزمون؛ جدول محاسبه‌ای)
- [x] P043 تنظیم وزن نمره per Course/Class (policy ذخیره‌شده؛ کلاس > دوره > پیش‌فرض)
- [x] P044 خروجی CSV نمرات برای Staff (`GET /api/Gradebook/report.csv`؛ UTF-8؛ معلم/دانش‌آموز ۴۰۳)
- [x] P045 Rubric ساده Writing (۳ معیار محتوا/ساختار/زبان؛ نمره = میانگین؛ بدون Speaking)
- [x] P046 ProgressSnapshot (محاسبه حضور+تکلیف+آزمون روی student home؛ بدون XP)
- [x] P047 Grammar authoring draft→publish (MD preview؛ Teacher فقط draft؛ Staff/Director publish؛ `GrammarAuthoringTests` سبز)
- [x] P048 ACL سخت محتوا (دانش‌آموز فقط کلاس خودش؛ Library فیلترشده؛ `ContentAclTests` سبز)
- [x] P049 لینک خارجی داخل Module (عنوان+URL http/https؛ مسیر یادگیری؛ بدون LTI؛ `ExternalLinkTests` سبز)
- [x] P050 Homework inbox دانش‌آموز (یک صفحه باز/گذشته؛ `GET /api/Assignments/inbox`؛ `HomeworkInboxTests` سبز)
- [x] P051 اعلان due-soon برای تکلیف (in-app `assignment.dueSoon` + email dedup در ۲۴h؛ `AssignmentDueSoonTests` سبز)
- [x] P052 Gate C — یک کلاس کامل با ماژول+تکلیف+نمره (`GATE_C.md` + `GateCIntegrationTests`)
- [x] P053 FeePlan برای Course/Class+Term (مبلغ IRR؛ Staff upsert؛ resolve کلاس>دوره+ترم>دوره؛ `FeePlanTests` سبز)
- [x] P054 Invoice + LineItems (صدور از enrollment با snapshot FeePlan؛ Status=Issued؛ `InvoiceTests` سبز)
- [x] P055 PaymentRecord دستی (نقد/کارت/واریز؛ Issued→PartiallyPaid/Paid؛ بدون overpay؛ `PaymentTests` سبز)
- [x] P056 وضعیت Invoice و Overdue job (Issued/PartiallyPaid بعد DueDate → Overdue؛ Paid دست‌نخورده؛ `InvoiceOverdueTests` سبز)
- [x] P057 سیاست Activate-on-Pay (فلگ `Billing:ActivateOnPay`؛ PendingPayment تا Paid؛ `ActivateOnPayTests` سبز)
- [x] P058 UI Staff مالی: بدهکاران، جستجو (`GET /api/Invoices?status=Overdue&q=`؛ `/dashboard/debtors`؛ `DebtorTests` سبز)
- [x] P059 Receipt PDF (`GET /api/Invoices/{id}/payments/{paymentId}/receipt.pdf`؛ دانلود از enrollments؛ `ReceiptPdfTests` سبز)
- [x] P060 Invoice PDF (`GET /api/Invoices/{id}/invoice.pdf`؛ قالب آموزشگاه؛ دانلود از enrollments/بدهکاران؛ `InvoicePdfTests` سبز)
- [x] P061 تخفیف خطی روی Invoice با Audit (`PUT /api/Invoices/{id}/discount`؛ `InvoiceDiscountChange`؛ net ≥ paid؛ `InvoiceDiscountTests` سبز)
- [x] P062 Credit note / void امن (`POST /api/Invoices/{id}/void`؛ unpaid→Void؛ با پرداخت→CreditNote؛ بدون حذف Payment؛ `InvoiceVoidTests` سبز)
- [x] P063 گزارش درآمد ترم Director (`GET /api/Invoices/revenue`؛ جمع Paid در بازه؛ net پس از credit note؛ `TermRevenueTests` سبز)
- [x] P064 درگاه آنلاین محلی sandbox (`Billing:OnlineGatewayEnabled`؛ `POST .../gateway/start|verify`؛ `OnlinePaymentIntent`؛ `OnlineGatewayTests` سبز)
- [x] P065 دانش‌آموز مشاهده فاکتور (`GET /api/Invoices/mine`؛ read-only؛ ACL مال خودش؛ `StudentInvoiceTests` سبز)
- [x] P066 یادآوری بدهی (`invoice.debtReminder`؛ in-app + email؛ lead 7 روز؛ `InvoiceDebtReminderTests` سبز)
- [x] P067 تست دامنه مالی INV-40..42 (`MoneyInvariantTests`؛ amount>0؛ Σ≤net؛ void+credit note؛ suite سبز)
- [x] P068 Gate D — ترم پایلوت وصول دستی (`GATE_D.md` + `GateDIntegrationTests`؛ FeePlan→Invoice→Debt→Pay→Receipt)
- [x] P069 TURN docker/prod + مستند (`deploy/coturn`؛ `TURN.md`؛ `TurnConfigTests`؛ NAT دو شبکه = چک‌لیست ops)
- [x] P070 ICE restart / reconnect UX (`createOffer({ iceRestart })`؛ grace ۱.۵s؛ بنر/tile بازیابی؛ `iceRestartPolicy`)
- [x] P071 Teacher mute-all / mute one (`MuteAll`/`SetMediaPermission`؛ UI tile؛ `MuteControlTests` سبز)
- [x] P072 Teacher kick + LockJoin (`IsKicked` تا UnlockJoin؛ `LockJoin`؛ `KickLockTests` سبز)
- [x] P073 Raise hand + Teacher acknowledge (`IsHandRaised`؛ `HandStateChanged` sync؛ `RaiseHandTests` سبز)
- [x] P074 Waiting room ساده (`WaitingRoomEnabled`؛ `IsAdmitted`؛ Admit/Deny؛ `WaitingRoomTests` سبز)
- [x] P075 Whiteboard sync پایدار + clear teacher (`seq` + snapshot؛ `ClearWhiteboard` معلم؛ `WhiteboardSyncTests` سبز)
- [x] P076 Media share معلم از Library با state (`LibraryShareState`؛ معلم‌only؛ `LibraryShareTests` سبز)
- [x] P077 Chat moderation (delete/hide) + rate limit (`IsHidden`؛ hide/delete معلم؛ ۵ msg/۱۰s؛ `ChatModerationTests` سبز)
- [x] P078 Session quality telemetry (`ReportSessionQuality`؛ packet-loss proxy؛ `/dashboard/session-quality`؛ `SessionQualityTests` سبز)
- [x] P080 Breakout rooms v1 (`StartBreakout`/`EndBreakout`؛ ۲ گروه؛ سیگنال بین‌گروهی مسدود؛ `BreakoutRoomsTests` سبز)
- [x] P081 Recording metadata (`RecordingStatus` None/Pending/Available/Failed؛ start/end/path؛ `RecordingMetadataTests` سبز)
- [x] P082 ظرفیت اتاق در UI (`formatRoomOccupancyFa` → «۱۰/۱۰ پر»؛ بنر/وضعیت کلاس؛ `RoomCapacityUiTests` سبز)
- [x] P083 تست میدانی ۲۰ جلسه (`FieldSessionJoinTests`؛ `FIELD_P083.md` گزارش Join 20/20؛ چک‌لیست شبکه)
- [x] P084 Gate E (`GateEIntegrationTests`؛ Join ≥95٪؛ mute/kick/lock؛ `GATE_E.md` امضا)
- [x] P012 Gate A ops — `GateAOpsTests` + `GATE_A.md` sign-off (2026-08-14)
- [x] Gate B ops میدانی — `GateBIntegrationTests` + `GATE_B.md` sign-off (2026-08-14)
- [x] Gate C ops — `GateCIntegrationTests` + `GATE_C.md` sign-off (2026-08-14)
- [x] Gate D ops — `GateDIntegrationTests` + `GATE_D.md` sign-off (2026-08-15)
- [x] Gate E ops — `GateEIntegrationTests` + `GATE_E.md` sign-off (2026-08-15)

### Ops (فقط deploy VPS — خارج از صف Agent)

- [ ] Deploy staging: `TURN_EXTERNAL_IP` + smoke AV پشت NAT واقعی (`USER_TODO.md` §7–8)

### W3 — Billing · Done

- [x] **P053** FeePlan برای Course/Class+Term
- [x] **P054** Invoice + LineItems
- [x] **P055** PaymentRecord دستی
- [x] **P056** وضعیت Invoice و Overdue job
- [x] **P057** سیاست Activate-on-Pay
- [x] **P058** UI Staff مالی: بدهکاران
- [x] **P059** Receipt PDF
- [x] **P060** Invoice PDF
- [x] **P061** تخفیف خطی روی Invoice با Audit
- [x] **P062** Credit note / void امن
- [x] **P063** گزارش درآمد ترم (Director)
- [x] **P064** اتصال اولیهٔ درگاه آنلاین محلی (اختیاری)
- [x] **P065** دانش‌آموز: مشاهدهٔ فاکتورها/وضعیت پرداخت
- [x] **P066** یادآوری بدهی (in-app/email)
- [x] **P067** تست‌های دامنهٔ مالی (INV-40..42)
- [x] **P068** Gate D: یک ترم پایلوت با وصول دستی کامل

### W4 — Classroom Production Hardening · بعدی طبق ROADMAP

- [x] **P069** TURN server در docker/prod و مستند
- [x] **P070** ICE restart / reconnect UX
- [x] **P071** Teacher: mute-all / mute one
- [x] **P072** Teacher: kick + LockJoin
- [x] **P073** Raise hand + Teacher acknowledge
- [x] **P074** Waiting room ساده (اختیاری flag)
- [x] **P075** Whiteboard sync پایدار + clear teacher
- [x] **P076** Media share معلم از Library با state
- [x] **P077** Chat moderation (delete/hide) + rate limit
- [x] **P078** Session quality telemetry (packet loss proxy/logs)
- [x] **P080** Breakout rooms v1 (۲ گروه)
- [x] **P081** Recording metadata (شروع/پایان/مسیر)
- [x] **P082** ظرفیت و وضعیت اتاق در UI شفاف
- [x] **P083** تست میدانی ۲۰ جلسهٔ داخلی / چک‌لیست شبکه
- [x] **P084** Gate E ← **Done**
- [x] **P085** AuditLog ← **Done**
- [x] **P086** Certificate Attendance ← **Done**
- [x] **P087** Certificate Completion ← **Done**
- [x] **P088** verify page ← **Done**
- [x] **P089** i18n FA/EN ← **Done**
- [x] **P090** تاریخ شمسی Staff ← **Done**
- [x] **P092** Backup/restore ← **Done**
- [x] **P093** Rate limit auth/chat/upload ← **Done**
- [x] **P094** Accessibility پایه ← **Done**
- [x] **P095** Feature flags سیاست‌های institute ← **Done**
- [x] **P096** داشبورد Director ← **Done**
- [x] **P097** پاکسازی Developer از UI آموزشی ← **Done**
- [x] **P098** پایلوت ۳ کلاس (گزارش + پروکسی TestServer) ← **Done**
- [x] **P099** رفع Sev پایلوت + فریز فیچر ← **Done**
- [x] **P100** Gate F چک‌لیست ← **Done** (`P100_PUBLIC_CLAIM_WITHHELD`)
- [x] **P079** اتصال LiveSession اجباری به Occurrence ← **Done** (کد+`LiveSessionOccurrenceTests`)
- [ ] **P091** Parent/Guardian portal (P2، عمداً عقب)
- [ ] امضای میدانی Gate F (۳ کلاس واقعی + تیک ROADMAP §8)

---

## AUDIT — آیا اصلاح ریسک‌ها و حلقهٔ بیلد تا محصول نهایی انجام شده؟

### حکم رک (یک پاراگراف)

**خیر برای ادعای عمومی / بله برای هستهٔ عملیاتی تا P090 + P092–P100 (چک‌لیست).**  
W0–W5 کد تا **P100 چک‌لیست** Done است؛ `GATE_F.md` صریحاً `P100_PUBLIC_CLAIM_WITHHELD` دارد. فاصله تا ادعای «سایت آموزشگاهی کامل» = **امضای میدانی ۳ کلاس** در `PILOT_P098.md` + تیک ROADMAP §8 Gate F (+ بدهی اختیاری P091/P079). پروکسی TestServer ≠ پایلوت واقعی.

| درخواست شما | وضعیت واقعی |
|-------------|-------------|
| جاافتادگی‌ها را به‌ترتیب اصلاح کن | **W0 کد Done** (P002–P011 + P009b)؛ W1+ هنوز Not started |
| هر بار بهترین گزینهٔ کمینه منابع | coturn لاغر در compose؛ بدون SFU؛ تست SQLite |
| حلقه بیلد تا سالم بودن محصول نهایی | حلقهٔ W0 اجرا شد؛ Gate F خیر |
| تا محصول نهایی | فاصله از W1–W5 باقی است؛ هستهٔ فعلی قابل اتکاتر است |

### جدول وضعیت فازهای نزدیک (W0) در برابر کد

| فاز | ادعا در برنامه | واقعیت کد | شواهد |
|-----|----------------|-----------|--------|
| **P001** | قفل اسناد + لینک README | **Done** | `PRODUCT.md` / `DOMAIN.md` / `ROADMAP.md` / `EXECUTION_REPORT.md` + لینک در `README.md` |
| **P002** | AuthZ کامل + تست نقش‌ها | **Done** | Roles روی Controllers؛ `Wave0StabilizeTests` Student→Users = 403 |
| **P003** | Unique enrollment DB | **Done** | `.IsUnique()` روی `(ClassId, StudentUserId)` + migration + تست 409 |
| **P004** | ظرفیت نفر ۱۱ رد | **Done** | Application + تست نفر ۱۱ = 409 |
| **P005** | Join فقط Teacher/enrolled | **Done** | Join دامنه + 403 غریبه/Staff؛ Director طبق DOMAIN مجاز |
| **P006** | بعد Close رد join/chat | **Done** | Join/chat بعد Close = 409 + تست |
| **P007** | Preflight mic/cam UI | **Done** | `ClassroomPreflight` پیام FA/EN قبل از Join |
| **P008** | لاگ ساختاریافته classroom | **Done** | `ClassroomHub` join/leave/signal error با SessionId/UserId |
| **P009** | Smoke پایدار + مستند | **Done** | اسکریپت‌ها + README/USER_TODO/GATE_A |
| **P009b** | TURN مینیمال | **Done (کد/compose)** | coturn در `docker-compose.dev.yml`؛ ICE از API؛ NAT میدانی = ops |
| **P010** | داشبورد واقعی | **Done** | `GET Classes/mine`؛ بدون `sampleClasses` |
| **P011** | MustChangePassword / seed hygiene | **Done** | فیلد + منع seed پیش‌فرض در Production + `/account/password` |
| **P012** | Gate A امضا | **Done (automated)** | `GateAOpsTests` + `GATE_A.md`؛ NAT واقعی = pre-deploy |
| **P013** | AcademicTerm CRUD | **Done** | Entity + API/UI Open/Closed؛ تست‌ها سبز؛ seed `LEGACY` |
| **P014** | CourseClass.TermId + Legacy-Term | **Done** | TermId اجباری؛ مهاجرت کلاس‌های موجود به LEGACY؛ enroll در ترم بسته = 409 |
| **P015** | Program + Course کاتالوگ | **Done** | Entity + API/UI؛ `POST /api/Courses/{id}/classes`؛ تست‌های P015 سبز |
| **P016** | نرمال‌سازی Level به CEFR | **Done** | `CefrLevels` روی Course/Class؛ `GET /api/Levels`؛ رد سطح آزاد؛ تست‌های P016 سبز |
| **P017** | Enrollment Status machine | **Done** | Status + transitions DOMAIN §7.1؛ audit `EnrollmentStatusChanges`؛ Join/capacity = Active؛ تست‌های P017 سبز |
| **P018** | UI Staff enroll/drop/list | **Done** | `/dashboard/classes/[id]/enrollments`؛ فیلتر وضعیت؛ enroll/activate/drop/suspend/resume/complete |
| **P021** | ClassSessionOccurrence generator | **Done** | `SessionOccurrenceGenerator` ۴ هفته UTC؛ `POST /api/Occurrences/generate` idempotent؛ تست‌های P021 سبز |
| **P022** | تقویم UI بر اساس Occurrence | **Done** | `/dashboard/calendar`؛ `GET Occurrences/mine`؛ Join روی occurrence روز؛ FE build سبز |
| **P023** | AttendanceRecord دستی | **Done** | Entity + INV-50 unique؛ `GET/PUT /api/Attendance`؛ Present/Late/Absent/Excused؛ UI `/dashboard/attendance/[id]`؛ تست‌های P023 سبز |
| **P024** | Attendance auto-assist از Live | **Done** | پیشنهاد از presence + تأیید معلم؛ Source=`LiveSessionAuto`؛ Manual بازنویسی نمی‌شود؛ تست‌های P024 سبز |
| **P025** | گزارش حضور Staff + CSV | **Done** | `GET /api/Attendance/report` + `report.csv`؛ UI Staff؛ تست‌های P025 سبز |
| **P026** | تداخل زمانی معلم در Schedules | **Done** | هم‌پوشانی همان روز/ساعت برای همان معلم = 409؛ UI هشدار روی ذخیره؛ تست‌های P026 سبز |
| **P027** | PlacementTest MCQ + Attempt | **Done** | `GET/POST /api/Placement`؛ RecommendedLevel روی Attempt؛ seed آزمون CEFR؛ تست‌های P027 سبز |
| **P028** | Staff: placement → پیشنهاد کلاس | **Done** | `GET /api/Placement/suggestions`؛ UI `/dashboard/placement/admit` + enroll؛ تست‌های P028 سبز |
| **P029** | Announcement سطح کلاس | **Done** | `POST/GET /api/Announcements`؛ Teacher/Staff ایجاد؛ student home؛ تست‌های P029 سبز |
| **P030** | Notification in-app | **Done** | `InAppNotification`؛ fan-out اعلان؛ session soon ۲۴h؛ زنگوله NavBar؛ تست‌های P030 سبز |
| **P019** | Waitlist + offer | **Done** | `WaitlistEntry`؛ offer بعد از آزاد شدن ظرفیت؛ TTL 48h؛ UI صف + پذیرش student؛ تست‌های P019 سبز |
| **P020** | Transfer بین کلاس‌ها | **Done** | `POST /api/Classes/enrollments/{id}/transfer`؛ مبدأ TransferredOut + مقصد Active + audit؛ UI Staff؛ تست‌های P020 (5) سبز |
| **P031** | Email session reminder SMTP | **Done** | `IEmailSender` + SMTP؛ sync با session.soon؛ `EmailNotificationLog` dedup؛ MailHog در compose؛ تست P031 سبز |
| **P032** | Gate B | **Done** | `GATE_B.md` + `GateBIntegrationTests` + ops sign-off 2026-08-14 |
| **P033** | ClassModule + sort | **Done** | `ClassModule`؛ `ModulesController`؛ UI modules؛ `ClassModuleTests` (4) سبز |
| **P034** | Grammar/Library → Module | **Done** | `ClassModuleItem` + learning-path؛ UI learn؛ `ModuleContentTests` سبز |
| **P035** | Assignment entity | **Done** | DueAt/MaxScore/SubmissionType؛ CRUD معلم؛ UI؛ `AssignmentTests` (5) سبز |
| **P036** | Submission متن/فایل | **Done** | `AssignmentSubmission` Draft/Submitted؛ فایل volume؛ UI دانش‌آموز؛ `SubmissionTests` (7) سبز |
| **P037** | Grading queue + feedback | **Done** | صف معلم؛ Score ≤ MaxScore؛ Status=Returned؛ دانش‌آموز نمره/بازخورد می‌بیند؛ `GradingTests` (7) سبز |
| **P038** | Late submission policy | **Done** | AllowLate=false بعد DueAt = 400؛ AllowLate=true با IsLate؛ پیش‌نویس بعد مهلت مجاز؛ `LateSubmissionTests` (4) سبز |
| **P039** | محدودیت حجم/نوع فایل | **Done** | ۱۰MB؛ allowlist PDF/Word/متن/تصویر/صوت؛ رد قبل از ذخیره؛ `SubmissionFileRulesTests` + API سبز |
| **P040** | Quiz MCQ/TF + Attempt | **Done** | `ClassQuiz` + MCQ/TF؛ Attempt یک‌باره + Score سیستمی؛ UI کلاس؛ `QuizAttemptTests` + `QuizScorerTests` سبز |
| **P041** | بانک سؤال سطح‌دار | **Done** | `QuestionBankItem` + CEFR؛ کپی snapshot به Quiz؛ reuse بین کلاس‌ها؛ `QuestionBankTests` سبز |
| **P042** | Gradebook per class | **Done** | وزن ثابت ۲۰/۴۰/۴۰؛ جدول محاسبه‌ای؛ UI معلم/Staff؛ `GradebookTests` + `GradebookPolicyTests` سبز |
| **P043** | تنظیم وزن نمره per Course/Class | **Done** | `GradebookWeightPolicy` upsert؛ اولویت کلاس>دوره>پیش‌فرض؛ UI ذخیره وزن؛ تست‌های P043 سبز |
| **P044** | CSV نمرات برای Staff | **Done** | `GET /api/Gradebook/report.csv`؛ UTF-8 BOM؛ Staff-only؛ `GradebookCsvTests` سبز |
| **P045** | Rubric ساده Writing | **Done** | ۳ معیار محتوا/ساختار/زبان روی تکلیف متنی؛ نمره میانگین؛ `WritingRubricTests` + P045 API سبز |
| **P046** | ProgressSnapshot | **Done** | `GET /api/Progress/mine` محاسبه‌ای؛ student home؛ هم‌وزن کارنامه؛ `ProgressSnapshotTests` سبز |
| **P047** | Grammar authoring draft→publish | **Done** | MD preview؛ Teacher draft-only؛ `POST /api/Grammar/{id}/publish` Staff/Director؛ `GrammarAuthoringTests` سبز |
| **P048** | ACL سخت محتوا | **Done** | INV-32؛ دانش‌آموز کلاس دیگر ۴۰۳؛ Library فقط assigned؛ `ContentAclTests` سبز |
| **P049** | لینک خارجی داخل Module | **Done** | عنوان+URL http/https؛ UI معلم/دانش‌آموز؛ بدون LTI؛ `ExternalLinkTests` سبز |
| **P050** | Homework inbox | **Done** | `GET /api/Assignments/inbox` باز/گذشته؛ صفحه واحد دانش‌آموز؛ `HomeworkInboxTests` سبز |
| **P051** | اعلان due-soon | **Done** | in-app + email ۲۴h قبل از DueAt؛ بدون یادآوری بعد از تحویل؛ `AssignmentDueSoonTests` سبز |
| **P052** | Gate C | **Done** | `GATE_C.md` + `GateCIntegrationTests` + ops sign-off 2026-08-14 |
| **P053** | FeePlan | **Done** | Course XOR Class + Term اختیاری؛ IRR؛ Staff UI `/dashboard/fees`؛ `FeePlanTests` سبز |
| **P054** | Invoice + LineItems | **Done** | صدور از enrollment؛ یک خط از FeePlan؛ Issued؛ UI ثبت‌نام؛ `InvoiceTests` سبز |
| **P055** | PaymentRecord دستی | **Done** | نقد/کارت/واریز؛ بدون overpay؛ Issued→PartiallyPaid/Paid؛ UI ثبت رسید؛ `PaymentTests` سبز |
| **P056** | وضعیت Invoice و Overdue job | **Done** | Issued/PartiallyPaid بعد DueDate → Overdue؛ Paid/آینده نه؛ job ساعتی + POST sweep؛ `InvoiceOverdueTests` سبز |
| **P057** | سیاست Activate-on-Pay | **Done** | فلگ config؛ PendingPayment تا Paid کامل؛ ظرفیت پر → فعال نمی‌شود؛ `ActivateOnPayTests` سبز |
| **P058** | UI Staff مالی: بدهکاران | **Done** | لیست معوقه + جستجو نام/ایمیل/کلاس؛ `/dashboard/debtors`؛ `DebtorTests` سبز |
| **P059** | Receipt PDF | **Done** | PDF رسید پرداخت Staff؛ دانلود/چاپ از enrollments؛ `ReceiptPdfTests` سبز |
| **P060** | Invoice PDF | **Done** | PDF فاکتور با قالب آموزشگاه؛ دانلود/چاپ Staff؛ `InvoicePdfTests` سبز |

### جدول وضعیت ریسک‌ها (R) در برابر کد

| ID | موضوع | وضعیت کد | توضیح کوتاه |
|----|--------|----------|-------------|
| R01 | بدون TURN | **Mitigated (staging compose)** | coturn + ice-servers API؛ NAT میدانی باقی است |
| R02 | AV-first vs تقویم | **تصمیم سندی Done / TURN کد Done** | mute/kick هنوز W4 |
| R03 | AuthZ | **Done (W0)** | تست Student→Users 403؛ Join دامنه قفل شد |
| R04 | Unique+capacity | **Done** | unique DB + نفر ۱۱ = 409 |
| R05 | Join ناامن / Close | **Done** | Join فقط معلم/enrolled/Director؛ Close سخت |
| R06 | سیاست دامنه | **Partial** | Staff AV منع شد؛ Grammar publish = Staff/Director/Dev (P047)؛ Teacher فقط draft؛ rejoin کامل نیست |
| R07 | Seed password | **Done** | MustChangePassword + منع prod پیش‌فرض |
| R08 | Term/Occurrence | **Mitigated** | Term + generator + تقویم UI + Attendance دستی (P023) |
| R09 | Enrollment lifecycle | **Done (کد+UI)** | Status machine + Staff UI + Waitlist (P019) + Transfer (P020) |
| R10 | Object storage | **Open (قابل تحمل تا Submission)** | فایل روی مسیر فعلی؛ هنوز درد Submission نیست |
| R11 | مالی/اکسل | **Partial** | تا مشاهدهٔ دانش‌آموز هست؛ یادآوری بدهی هنوز نیست |
| R12 | متریک Join | **Partial** | لاگ ساختاریافته هست؛ داشبورد Dev نیست |
| R13 | LicenseNote | **Open** | فیلد نیست |
| R14 | چندشعبه | **عمداً Out** | تک‌tenant — OK برای مقیاس کوچک |
| R15 | Hybrid/Onsite | **عمداً تعویق** | Modality عملیاتی نیست — OK فعلاً |
| R16 | ۱۰۰ فاز تئاتر | **فرایند** | W0 کد جلو رفت؛ Gate A میدانی باز است |

### حلقهٔ بیلد — واقعیت

```
انجام‌شده:  W0 کد (P002–P011 + P009b) + تست هدف‌دار + compile loop در 2026-08-13
انجام‌نشده: امضای میدانی ۵ نفر NAT (P012) و فازهای W1+
```

**معیار «سالم بودن پروژه» برای W0 کد برقرار است؛ برای پایلوت واقعی تا امضای `GATE_A.md` میدانی نه.**

### صف واقعی بعدی (کمینه منابع — از روی ممیزی)

→ جزئیات و جملهٔ آماده: بخش **TODO** بالای سند.

1. ops: امضای ۳ کلاس زنده در `PILOT_P098.md` → تیک ROADMAP §8 Gate F → سپس `P100_PUBLIC_CLAIM_ALLOWED`
2. یا کد: **P091** Parent (P2) / **P079** occurrence binding (باز)
3. (اختیاری ops) NAT دو شبکه — `TURN.md` · restore staging — `BACKUP.md`

---

## 0) حکم شروع (قفل تصمیم — همچنان معتبر)

### 0.1 AV-first یا AV-late؟ کدام برای شروع مناسب‌تر است؟

**پاسخ رک: AV-first مناسب‌تر است — اما نسخهٔ لاغر، نه W4 کامل.**

| گزینه | معنی | حکم |
|-------|------|-----|
| **AV-late (تقویم فعلی ROADMAP)** | TURN/mute/kick تا W4 (۲۰۲۷-۰۴) | برای شروع **نامناسب**؛ با PRODUCT §6.2 و §11 و قانون ROADMAP #3 تناقض دارد |
| **AV-first کامل (کل Wave E از روز اول)** | mute/kick/breakout/recording همه الان | برای تیم کوچک **اسراف منابع**؛ Assessment/Ops را ماه‌ها عقب می‌اندازد |
| **AV-first لاغر (انتخاب ما)** | در W0/Gate A: Join امن + preflight + لاگ + **TURN staging** + smoke؛ کنترل‌های معلم و breakout بعداً | **شروع درست** |

**تصمیم قفل‌شده:** ترتیب اجرا = **Stabilize AV مینیمال → Institute Ops → Learning → Billing → Classroom Hardening کامل → Trust**.  
یعنی ROADMAP را نگه می‌داریم، ولی **P069 (TURN) را از نظر اولویت اجرایی به داخل Gate A / بلافاصله بعد از P009 می‌کشیم** به‌صورت spike ops (حتی اگر شماره فاز P069 بماند). بدون TURN، پایلوت واقعی شروع نشود.

**وضعیت اجرا:** تصمیم سندی قفل است؛ **TURN مینیمال در کد/compose Done است** (`P009b`)؛ امضای NAT میدانی هنوز `P012` است.

### 0.2 کلاس آنلاین — گزینهٔ معقول (قفل)

**انتخاب قطعی برای این پروژه:**

1. **WebRTC mesh ≤۱۰** (کد فعلی)  
2. **TURN اجباری در staging و prod** (coturn در Docker؛ بدون ساخت SFU) — **کد/compose Done** (`docker-compose.dev.yml` + ICE API)؛ NAT میدانی = `P012`  
3. **SignalR فقط signaling** (SDP/ICE در Domain ذخیره نشود — DOMAIN §4.4/§12)  
4. **SFU/LiveKit/Agora/Mediasoup:** ممنوع تا تصمیم کتبی Gate E  
5. **Zoom به‌عنوان هسته:** ممنوع؛ فقط عقب‌گرد اضطراری موقت اگر Join Sev-1 ماند

**چرا برای مقیاس کوچک کافی است؟**  
چند اتاق موازی با سقف ۱۰ نفر، گلوگاه معمولاً NAT/آپلود کاربر است نه CPU سرور اپ. سرور را برای API + SignalR + DB + فایل اندازه بگیرید؛ media را به کلاینت + TURN بسپارید.

### 0.3 قانون انتخاب در هر تعارض

وقتی بین دو راه ماندید:

1. پایداری Join/AV مینیمال  
2. صحت AuthZ / capacity / enrollment  
3. Staff flow بدون اکسل (term/enroll/attend)  
4. تکلیف/نمره  
5. مالی دستی  
6. زیبایی UI / فیچر براق  

همیشه **کمینه‌ترین پیاده‌سازی که invariant دامنه را حفظ کند**.

---

## 1) جاافتادگی‌ها و ریسک‌ها — صف اصلاح (کمینه منابع) + وضعیت کد

ترتیب زیر = صف اصلاح واقعی. برای هر مورد: **گزینهٔ انتخاب‌شده**، **نه‌گزیده**، **معیار Done**، و **وضعیت کد الان**.

### R01 — AV شکننده بدون TURN (بحرانی) — وضعیت: MITIGATED (کد P069) / OPEN (امضای NAT میدانی)
- **استناد:** PRODUCT §4.1/§4.5/§10 · DOMAIN §14  
- **انتخاب:** coturn در `docker-compose` + ICE servers در فرانت؛ تست دو شبکه/NAT  
- **نه‌گزیده:** ساخت SFU، اجاره Agora از روز اول  
- **فاز مرتبط:** P009b + **P069**  
- **معیار Done کد:** compose prod + `TURN.md` + ICE با credential  
- **کد الان:** `deploy/coturn` + `TURN.md`؛ تیک NAT دو شبکه روی VPS = ops (`USER_TODO`)

### R02 — تناقض AV-first vs تقویم W4 (بحرانی) — وضعیت: DECISION DONE / TURN کد DONE
- **استناد:** PRODUCT §11 vs ROADMAP W4 · قانون اجرا #3  
- **انتخاب:** همین سند؛ TURN مینیمال قبل Gate A؛ mute/kick در W4 بماند  
- **نه‌گزیده:** بازنویسی کل ۱۰۰ فاز یا شروع از Billing  
- **معیار Done:** چک‌لیست Gate A شامل ردیف TURN + اجرای TURN  
- **کد الان:** TURN staging در کد Done؛ mute/kick هنوز W4؛ امضای میدانی Gate A باز

### R03 — Authorization ناقص / نقش‌ها (بحرانی عملیاتی) — وضعیت: DONE (W0)
- **استناد:** ROADMAP P002 · DOMAIN §2 · PRODUCT §4.1  
- **انتخاب:** ماتریس نقش روی Controllerها + تست منفی Student→Admin  
- **نه‌گزیده:** ABAC پیچیده، IdP خارجی  
- **فاز:** P002  
- **معیار Done:** تست نقش‌ها سبز  
- **کد الان:** Roles روی Controllers؛ `Wave0StabilizeTests` Student→Users = 403

### R04 — Unique enrollment + capacity enforce (بحرانی دامنه) — وضعیت: DONE
- **استناد:** DOMAIN INV-01/02 · P003–P004 · PRODUCT §7  
- **انتخاب:** Unique index + reject نفر ۱۱ در Domain/Application  
- **نه‌گزیده:** افزایش ظرفیت UI به ۵۰، waitlist قبل از enforce  
- **فاز:** P003–P004  
- **معیار Done:** duplicate=409/unique DB ؛ ۱۱=رد  
- **کد الان:** unique DB + نفر ۱۱ = 409 + تست

### R05 — Join ناامن / session بعد Close (بحرانی) — وضعیت: DONE
- **استناد:** DOMAIN §4.4 · P005–P006  
- **انتخاب:** Join فقط Teacher کلاس یا Enrollment (غیرحذف‌شده تا Status بیاید)؛ بعد Close رد join/chat  
- **نه‌گزیده:** Staff به‌عنوان AV participant پیش‌فرض  
- **فاز:** P005–P006  
- **معیار Done:** غریبه/غیرenrolled رد؛ Closed سخت + تست  
- **کد الان:** Join فقط معلم/enrolled/Director؛ Close سخت؛ تست‌ها سبز

### R06 — سیاست‌های دامنه باز (بالا) — وضعیت: PARTIAL
- **استناد:** DOMAIN §2.2 footnotes · rejoin · grammar publish  
- **انتخاب (قفل موقت کمینه):**  
  - Staff وارد AV نمی‌شود (مشاهده‌گر = بعداً/flag)  
  - Publish گرامر: Staff/Director (+ Teacher فقط draft)  
  - Rejoin: reopen همان Participant row اگر LeftAt set شده  
- **نه‌گزیده:** سه سیاست موازی بدون سند  
- **معیار Done:** کد مطابق قفل بالا  
- **کد الان:** Staff AV منع شد؛ Grammar publish = Staff/Director/Dev (P047 `POST .../publish`)؛ Teacher فقط draft؛ rejoin کامل نیست

### R07 — Seed password / MustChangePassword (بالا امنیتی) — وضعیت: DONE
- **استناد:** P011 · PRODUCT §10 نقش Developer  
- **انتخاب:** MustChangePassword + ممنوع seed ضعیف در prod  
- **نه‌گزیده:** 2FA کامل الان  
- **فاز:** P011  
- **کد الان:** MustChangePassword + منع seed پیش‌فرض در Production + `/account/password`

### R08 — Absence of Term / Occurrence (بالا محصولی) — وضعیت: MITIGATED (Term+Occurrence+تقویم+Attendance دستی)
- **استناد:** DOMAIN §0/§4.2 · ROADMAP W1 · PRODUCT Wave B  
- **انتخاب:** AcademicTerm + Legacy-Term migration + Occurrence generator ۴ هفته  
- **نه‌گزیده:** HolidayCalendar کامل قبل از Attendance دستی  
- **فاز:** P013–P014 · P021–P023  
- **کد الان:** AcademicTerm + TermId + Occurrence generator + تقویم UI + Attendance دستی + auto-assist + گزارش Staff/CSV Done
### R09 — Enrollment بدون lifecycle (بالا) — وضعیت: DONE (P017+P018)
- **استناد:** DOMAIN §4.3 · P017–P018  
- **انتخاب:** Status machine ساده + UI Staff enroll/drop  
- **نه‌گزیده:** Activate-on-pay اجباری قبل از مالی دستی  
- **فاز:** P017–P018  
- **کد الان:** Status + transitions + audit + UI Staff با فیلتر وضعیت

### R10 — فایل روی دیسک بدون سیاست storage (بالا وقتی Submission بیاید) — وضعیت: DEFERRED OK
- **استناد:** PRODUCT §7 · موازی ROADMAP  
- **انتخاب تا W2:** volume مشخص + محدودیت حجم/نوع (P039) + بکاپ پوشه  
- **نه‌گزیده:** S3 کامل قبل از درد واقعی  
- **فاز:** همراه P036/P039  
- **کد الان:** فایل روی volume + validation حجم ۱۰MB و نوع (P039)؛ بکاپ پوشه هنوز ops

### R11 — مالی عقب / اکسل زنده (بالا پذیرش) — وضعیت: DONE (Gate D 2026-08-15)
- **استناد:** PRODUCT §4.4 · Gate D  
- **انتخاب:** W3 بعد Gate B/C؛ اگر پذیرش اکسل مالی را رها نکرد P053–P055 را به Quiz اضافی ترجیح بده  
- **نه‌گزیده:** درگاه آنلاین قبل از دستی پایدار  
- **کد الان:** FeePlan→Invoice→Payment→Debt→Receipt؛ `GATE_D.md` امضا شده

### R12 — متریک بدون اندازه‌گیری (متوسط) — وضعیت: PARTIAL
- **استناد:** PRODUCT §6.9/§9 · P008  
- **انتخاب:** از P008 لاگ join/leave/signal + شمارش دستی Join-success در Gateها  
- **نه‌گزیده:** OpenTelemetry کامل قبل از W4  
- **کد الان:** لاگ ساختاریافته هست؛ داشبورد Dev نیست

### R13 — محتوای حقوقی / LicenseNote (متوسط→بالا در پایلوت) — وضعیت: OPEN
- **استناد:** PRODUCT §5.6/§10 · DOMAIN LibraryItem  
- **انتخاب:** فیلد متنی LicenseNote + هشدار Staff  
- **نه‌گزیده:** DRM  
- **کد الان:** فیلد نیست

### R14 — چندشعبه بدون مدل Branch (متوسط) — وضعیت: WONTFIX تا Gate F
- **انتخاب:** تک‌شعبه؛ حداکثر LocationText  
- **نه‌گزیده:** multi-tenant الان  

### R15 — Hybrid/Onsite بدون جریان (متوسط) — وضعیت: DEFERRED
- **انتخاب:** پیش‌فرض Online؛ Attendance دستی بعداً برای هر دو  

### R16 — ۱۰۰ فاز = تئاتر (متوسط مدیریتی) — وضعیت: PROCESS
- **انتخاب:** مدیریت بر Gate A–F و صف AUDIT؛ P2/P3 را cull کن  

---

## 2) حلقهٔ بیلد تا سالم بودن پروژه

این حلقه **اجباری** است تا Gate F. هر فاز یا هر اصلاح ریسک:

```
1) انتخاب یک آیتم از صف (Rn یا P0xx) — فقط یکی
2) پیاده‌سازی کمینه مطابق Scope/DoD
3) Build Backend:  dotnet build BackEnd/LanguageInstitute.sln
4) Build Frontend: npm run build  (در FrontEnd)
5) تست هدف‌دار فاز (unit/integration/smoke مرتبط)
6) اگر خطا: همان را درست کن؛ فیچر جدید اضافه نکن
7) تا سبز شدن همان آیتم تکرار کن
8) بعد برو سراغ آیتم بعدی صف
```

### وضعیت حلقه الان
- [x] Baseline compile یک‌بار سبز شد (۲۰۲۶-۰۸-۱۲)  
- [x] حلقه برای P005/P003/P002/P006/P007/P008/P009/P009b/P010/P011 شروع و در کد بسته شد (۲۰۲۶-۰۸-۱۳)  
- [x] حلقه برای P013/P014 (Term) بسته شد (۲۰۲۶-۰۸-۱۳)  
- [x] حلقه برای P015 (Program/Course catalog) بسته شد (۲۰۲۶-۰۸-۱۳)  
- [x] حلقه برای P016 (CEFR levels) بسته شد (۲۰۲۶-۰۸-۱۳)  
- [x] حلقه برای P017 (Enrollment status) بسته شد (۲۰۲۶-۰۸-۱۳)  
- [x] حلقه برای P018 (Staff enroll UI) بسته شد (۲۰۲۶-۰۸-۱۳)  
- [x] حلقه برای P021 (Occurrence generator) بسته شد (۲۰۲۶-۰۸-۱۳)  
- [x] حلقه برای P022 (تقویم UI) بسته شد (۲۰۲۶-۰۸-۱۳)  
- [x] Gate A ops (automated — `GateAOpsTests` + `GATE_A.md` 2026-08-14)
- [x] Gate B ops (automated — `GateBIntegrationTests` + `GATE_B.md` 2026-08-14)
- [x] Gate C ops (automated — `GateCIntegrationTests` + `GATE_C.md` 2026-08-14)
- [x] Gate D ops (automated — `GateDIntegrationTests` + `GATE_D.md` 2026-08-15)
- [x] Gate F چک‌لیست کد (`GATE_F.md`) — ادعای عمومی withheld  
- [ ] Gate F / ادعای عمومی «سایت کامل» (نیاز پایلوت واقعی)  

### معیار «سالم» در هر سطح
| سطح | سبز یعنی | الان |
|-----|----------|------|
| بعد هر فاز | build BE+FE بدون error؛ DoD فاز | W0 + P013–P018 + P021–P022 سبز در کد |
| Gate A | ۵ نفر Join + TURN staging + AuthZ/capacity/join | **Done (automated)** — NAT واقعی pre-deploy |
| Gate B | یک ترم بدون اکسل enroll/attend | **Done** — `GATE_B.md` sign-off 2026-08-14 |
| Gate C | یک کلاس با module+assignment+grade | **Done** — `GATE_C.md` sign-off 2026-08-14 |
| Gate D | وصول دستی یک ترم | **Done** — `GATE_D.md` sign-off 2026-08-15 |
| Gate E | Join ≥95% داخلی + mute/kick + TURN | **Done (automated 2026-08-15)** |
| Gate F | مسیر ۹ قدمی PRODUCT §8 روی ≥۳ کلاس واقعی | **چک‌لیست کد Done · ادعای عمومی withheld** (`GATE_F.md`) |

### Cull وقتی منابع کم است (از ROADMAP §7)
1. P3 → بعد از P100  
2. Breakout / Waiting room / Rubric / Parent portal عقب  
3. درگاه آنلاین عقب؛ مالی دستی بماند  
4. i18n → FA-first اگر EN لازم نیست  
5. **هرگز عقب نرو:** AuthZ، capacity، attendance، invoice دستی، TURN، mute/kick  

---

## 3) صف اجرای پیشنهادی ۱۲ هفتهٔ اول (هم‌تراز ۵۰ فاز اول با اصلاح AV)

| هفته | تمرکز | خروجی | پیشرفت واقعی |
|------|--------|--------|--------------|
| 1 | R05/R04/R03 · P005→P003→P002→P006 | Join امن + unique + AuthZ تست | **Done** |
| 2 | P007–P012 + TURN مینیمال (P009b) | Gate A امضا | **کد Done؛ P012 میدانی باز** |
| 3–4 | P013–P018 | Term + enrollment status + UI Staff | **Done** |
| 5–6 | P019–P025 | Occurrence + Attendance | **P021–P025 Done** |
| 7 | P026–P032 | Placement سبک + اعلان + Gate B | **Done (W1 کد)** |
| 8–10 | P033–P042 | Module + Assignment + Quiz + Gradebook | **P033–P042 Done** |
| 11–12 | P043–P052 | وزن/CSV/ACL/inbox + Gate C | **P043–P052 Done (W2 کد)** |

> W2 بسته شد (`P033`–`P052`). بعدی W3 Billing از **P053**.

---

## 4) گزینهٔ معقول کلاس آنلاین — جزئیات اجرا

### باید داشته باشید
- coturn (یا TURN معادل) با credential موقت/چرخش‌پذیر — **کد/compose هست**؛ NAT میدانی باز  
- `iceServers` در کلاینت از config نه فقط STUN گوگل — **API ice-servers Done**  
- preflight mic/cam — **Done** (`ClassroomPreflight`)  
- لاگ join/leave/signal error — **Done** (`ClassroomHub`)  
- سقف ۱۰ در Domain + UI شفاف — **Done (P082):** برچسب «۱۰/۱۰ پر» + بنر پر بودن اتاق  
- smoke scripts موجود — **فایل‌ها هستند؛ Gate A میدانی امضا نشده**

### نباید الان بسازید
- SFU خودنویس  
- ظرفیت >۱۰ در API  
- وعده وبینار/۱۰۰ نفر  
- ضبط کامل MCU  
- Breakout قبل از پایداری AV

### برآورد منابع (مقیاس کوچک)
| جزء | فشار |
|-----|------|
| کلاینت mesh ۱۰ نفره | متوسط–بالا روی آپلود کاربر |
| SignalR hub | کم–متوسط |
| TURN relay | متوسط پهنای باند وقتی P2P شکست بخورد |
| DB/API | کم برای live presence |

---

## 5) پنجاه فاز اول — پرامپت آمادهٔ Agent Mode

> **هشدار:** پرامپت‌های زیر برای فازهای **باقی‌مانده** است. `P001`–`P011` + `P009b` + `P013`–`P014` در کد Done‌اند. وضعیت را از بخش **TODO** و **AUDIT** بخوانید.

برای هر فاز زیر را در Cursor Agent Mode پیست کنید. قوانین سراسری همه یکسان است.

**بلوک قوانین سراسری (اول هر پرامپت فرض می‌شود):**

```
قوانین الزامی:
- منبع حقیقت: PRODUCT.md + DOMAIN.md + ROADMAP.md + EXECUTION_REPORT.md
- فقط همین فاز؛ PR قابل دمو؛ بدون scope creep
- Capacity ≤10؛ Join فقط Teacher کلاس یا Enrollment Active
- SFU / marketplace / AI tutor / native mobile / multi-tenant SaaS ممنوع
- بعد از تغییر: dotnet build + npm run build تا سبز
- اگر خطا: همان را درست کن؛ فاز بعدی را شروع نکن
```

---

### P001 — قفل اسناد PRODUCT/DOMAIN/ROADMAP (+ این گزارش) در ریپو و لینک از README
- **Status کد:** Done  
- **Pri:** P0 · **Dep:** — · **Wave:** W0  
- **Scope:** اطمینان از merge/وجود `PRODUCT.md`, `DOMAIN.md`, `ROADMAP.md`, `EXECUTION_REPORT.md` و لینک از `README.md`. بدون تغییر رفتار runtime.  
- **Done criteria:** README به چهار سند اشاره دارد؛ فایل‌ها در ریشه موجودند.  
- **Out of scope:** فیچر جدید، refactor دامنه، SFU/AI.

**پرامپت:**
```
فاز: P001
هدف: قفل اسناد PRODUCT/DOMAIN/ROADMAP/EXECUTION_REPORT و لینک از README
Scope: فقط اسناد و README؛ بدون تغییر رفتار runtime.
Done criteria: چهار سند در ریشه؛ README لینک دارد.
Out of scope: کد فیچر، SFU، AI، marketplace.
بعد از کار: اگر فقط md تغییر کرد build الزامی نیست؛ لینک‌ها را دستی چک کن.
```

---

### P002 — ماتریس Authorization واقعی روی همهٔ Controllerها
- **Status کد:** Done  
- **Pri:** P0 · **Dep:** P001  
- **Scope:** هم‌ترازی Authorize/policy با DOMAIN §2.2؛ تست منفی Student به Users admin.  
- **Done criteria:** تست نقش‌ها سبز؛ Student به admin users نرسد.  
- **Out of scope:** UI جدید، schema، AV.

**پرامپت:**
```
فاز: P002
هدف: ماتریس Authorization واقعی روی همهٔ Controllerها
Scope: سیاست نقش مطابق DOMAIN §2.2 روی Controllers + تست منفی/مثبت.
Done criteria: Student به Users admin نرسد؛ تست‌ها سبز.
Out of scope: UI جدید، migration دامنه، classroom AV.
Build loop: dotnet build و تست‌های AuthZ تا سبز.
```

---

### P003 — Unique enrollment (ClassId, StudentUserId)
- **Status کد:** Done  
- **Pri:** P0 · **Dep:** P002  
- **Scope:** Unique index + enforce Domain/Application؛ migration امن.  
- **Done criteria:** duplicate enroll → 409/DomainException.  
- **Out of scope:** Waitlist، Transfer، Billing.

**پرامپت:**
```
فاز: P003
هدف: Unique enrollment (ClassId,StudentUserId) + تست تداخل
Scope: unique index + enforce؛ migration امن؛ تست duplicate.
Done criteria: duplicate enroll = 409/DomainException.
Out of scope: Waitlist، Transfer، Billing.
Build loop: migration + dotnet build + تست تا سبز.
```

---

### P004 — Enforce ظرفیت هنگام enroll
- **Status کد:** Done  
- **Pri:** P0 · **Dep:** P003  
- **Scope:** INV-01/02؛ Active count ≤ Capacity؛ رد نفر ۱۱.  
- **Done criteria:** نفر ۱۱ رد می‌شود.  
- **Out of scope:** UI waitlist، MaxPolicy>10.

**پرامپت:**
```
فاز: P004
هدف: Enforce ظرفیت هنگام enroll در Application/Domain
Scope: Active enrollments ≤ Capacity؛ رد صریح پر بودن.
Done criteria: نفر ۱۱ رد می‌شود.
Out of scope: Waitlist UI، افزایش ظرفیت بالای ۱۰.
Build loop: dotnet build + تست capacity تا سبز.
```

---

### P005 — Join LiveSession فقط Teacher یا enrolled Active
- **Status کد:** Done  
- **Pri:** P0 · **Dep:** P004  
- **Scope:** قفل Join در API/Hub؛ Staff به‌صورت پیش‌فرض وارد AV نشود (R06).  
- **Done criteria:** کاربر غریبه 403.  
- **Out of scope:** TURN کامل ops، mute/kick، waiting room.

**پرامپت:**
```
فاز: P005
هدف: Join LiveSession فقط Teacher کلاس یا enrolled Active
Scope: قوانین Join DOMAIN §4.4؛ تست غریبه و غیر Active؛ Staff AV پیش‌فرض خیر.
Done criteria: غریبه 403.
Out of scope: TURN infra کامل، mute/kick، waiting room.
Build loop: dotnet build + تست join تا سبز.
```

---

### P006 — بستن session؛ جلوگیری از join/chat بعد Close
- **Status کد:** Done  
- **Pri:** P0 · **Dep:** P005  
- **Scope:** Close یک‌باره؛ بعد Closed رد join/chat.  
- **Done criteria:** تست integration سبز.  
- **Out of scope:** Recording، breakout، moderation پیشرفته.

**پرامپت:**
```
فاز: P006
هدف: بستن session و جلوگیری از join/chat بعد از Close
Scope: Close یک‌بار؛ join/chat بعد Closed رد.
Done criteria: تست integration سبز.
Out of scope: Recording، breakout، moderation پیشرفته.
Build loop: dotnet build + integration تا سبز.
```

---

### P007 — Preflight mic-cam قبل از Join
- **Status کد:** Done  
- **Pri:** P1 · **Dep:** P005  
- **Scope:** UI preflight مجوزها؛ پیام خطای قابل فهم FA/EN.  
- **Done criteria:** پیام خطای قابل فهم.  
- **Out of scope:** ICE restart کامل، SFU.

**پرامپت:**
```
فاز: P007
هدف: Preflight دستگاه/مجوز mic-cam در UI قبل از Join
Scope: UI preflight + پیام خطا FA/EN؛ بدون تغییر پروتکل signaling.
Done criteria: پیام خطای قابل فهم فارسی/انگلیسی.
Out of scope: ICE restart کامل، TURN setup سنگین، SFU.
Build loop: npm run build تا سبز؛ چک دستی preflight.
```

---

### P008 — لاگ ساختاریافته classroom
- **Status کد:** Done  
- **Pri:** P0 · **Dep:** P006  
- **Scope:** structured logs join/leave/signal errors؛ بدون PII اضافه.  
- **Done criteria:** در staging قابل tail.  
- **Out of scope:** داشبورد Dev کامل، OTel اجباری.

**پرامپت:**
```
فاز: P008
هدف: لاگ ساختاریافته classroom (join/leave/signal errors)
Scope: structured logs؛ حداقل PII.
Done criteria: در staging قابل tail.
Out of scope: OpenTelemetry کامل، داشبورد محصول.
Build loop: dotnet build تا سبز؛ نمونه لاگ مستند شود.
```

---

### P009 — Smoke scripts AV/signal پایدار
- **Status کد:** Done  
- **Pri:** P0 · **Dep:** P008  
- **Scope:** پایدارسازی smokeهای موجود؛ README/USER_TODO.  
- **Done criteria:** اسکریپت‌ها پایدار و مستند.  
- **Out of scope:** تست میدانی ۲۰ جلسه، SFU.

**پرامپت:**
```
فاز: P009
هدف: Smoke scripts AV/signal مستند و سبز
Scope: اسکریپت‌های FrontEnd/scripts classroom-* پایدار؛ مستند اجرا.
Done criteria: README/USER_TODO به‌روز؛ مسیر اجرای دستی مشخص.
Out of scope: ۲۰ جلسه میدانی، SFU.
Build loop: npm run build؛ در صورت امکان smoke:signal.
```

---

### P009b — TURN مینیمال staging (اصلاح R01؛ اولویت اجرایی)
- **Status کد:** Done (کد/compose؛ NAT = P012)  
- **Pri:** P0 اجرایی · **Dep:** P009 · **هم‌تراز روحی با P069 زودهنگام**  
- **Scope:** coturn در docker-compose؛ تنظیم iceServers فرانت؛ تست پشت NAT یا حداقل مستند دو شبکه‌ای.  
- **Done criteria:** کلاینت از TURN استفاده می‌کند وقتی P2P شکست بخورد؛ مستند روشن.  
- **Out of scope:** mute/kick، breakout، تعویض به SFU.

**پرامپت:**
```
فاز: P009b (جلو کشیدن عملی TURN از P069)
هدف: TURN مینیمال در staging برای Gate A
Scope: coturn docker + iceServers config + مستند؛ بدون SFU.
Done criteria: تست/مستند NAT؛ Join با relay ممکن است.
Out of scope: mute/kick، breakout، Agora/LiveKit.
Build loop: compose up؛ npm/dotnet build؛ smoke در صورت امکان.
```

---

### P010 — UX داشبورد اسکلت Student/Teacher
- **Status کد:** Done  
- **Pri:** P1 · **Dep:** P002  
- **Scope:** Home با داده واقعی کلاس‌ها / جلسه بعدی.  
- **Done criteria:** هر نقش صفحه خانگی با داده واقعی.  
- **Out of scope:** Director analytics، redesign برند، i18n کامل.

**پرامپت:**
```
فاز: P010
هدف: اصلاح UX داشبورد اسکلت Student/Teacher
Scope: home با داده API واقعی.
Done criteria: هر نقش صفحه خانگی با داده واقعی می‌بیند.
Out of scope: Director BI، i18n کامل، landing برند.
Build loop: npm run build تا سبز.
```

---

### P011 — سیاست رمز seed + MustChangePassword
- **Status کد:** Done  
- **Pri:** P0 · **Dep:** P002  
- **Scope:** MustChangePassword + منع seed ضعیف prod + مسیر rotate.  
- **Done criteria:** seed password در prod ممنوع بدون rotate.  
- **Out of scope:** 2FA، IdP خارجی.

**پرامپت:**
```
فاز: P011
هدف: سیاست رمز seed + چرخش + MustChangePassword پایه
Scope: فلگ MustChangePassword + سیاست seed prod.
Done criteria: seed ضعیف در prod بدون rotate ممنوع.
Out of scope: 2FA کامل، OAuth خارجی.
Build loop: dotnet build + تست تا سبز.
```

---

### P012 — Gate A
- **Status کد:** Partial (کد آماده؛ امضای میدانی مانده)  
- **Pri:** P0 · **Dep:** P007–P011 + P009b  
- **Scope:** چک‌لیست Gate A شامل AuthZ، capacity، join امن، ۵ نفر AV، seed hygiene، **TURN staging**. فقط bugfix blocker.  
- **Done criteria:** گزارش Gate A امضا می‌شود.  
- **Out of scope:** شروع فیچر W1 قبل از امضا.

**پرامپت:**
```
فاز: P012
هدف: Gate A — ۵ کاربر همزمان Join روی staging + TURN
Scope: اجرای چک‌لیست Gate A (ROADMAP §8 + TURN از EXECUTION_REPORT)؛ فقط رفع blocker.
Done criteria: گزارش Gate A امضا؛ Sev-1 classroom باز نباشد.
Out of scope: Term/Assignment/Billing جدید.
Build loop: BE+FE build سبز؛ smoke؛ گزارش امضا.
```

---

### P013 — Entity AcademicTerm + CRUD
- **Status کد:** Done  
- **Pri:** P0 · **Dep:** P012  
- **Scope:** AcademicTerm + CRUD Staff/Director؛ وضعیت Open/Closed حداقل.  
- **Done criteria:** ترم Open/Closed کار می‌کند.  
- **Out of scope:** Billing، Certificate، Placement.

**پرامپت:**
```
فاز: P013
هدف: Entity AcademicTerm + CRUD Staff/Director
Scope: entity + API/UI حداقل؛ Open/Closed.
Done criteria: ترم Open/Closed.
Out of scope: Billing، Certificate، Placement.
Build loop: migration + dotnet build + npm run build تا سبز.
```

---

### P014 — CourseClass.TermId + Legacy-Term migration
- **Status کد:** Done  
- **Pri:** P0 · **Dep:** P013  
- **Scope:** TermId روی کلاس؛ Legacy-Term برای داده موجود (DOMAIN §11).  
- **Done criteria:** کلاس بدون ترم نماند.  
- **Out of scope:** Program/Course اگر خارج نیاز اجباری نیست در همین PR اجباری نکن — P015 جدا.

**پرامپت:**
```
فاز: P014
هدف: اتصال CourseClass.TermId + migration Legacy-Term
Scope: TermId + مهاجرت داده؛ هیچ کلاس بدون ترم.
Done criteria: کلاس بدون ترم نماند.
Out of scope: کاتالوگ Program کامل (P015)، مالی.
Build loop: migration + builds تا سبز.
```

---

### P015 — Program + Course کاتالوگ
- **Status کد:** Done  
- **Pri:** P1 · **Dep:** P014  
- **Scope:** Program/Course؛ ساخت Class از روی Course با defaultها.  
- **Done criteria:** ساخت کلاس از Course ممکن.  
- **Out of scope:** Syllabus سنگین، LTI، فروش عمومی.

**پرامپت:**
```
فاز: P015
هدف: Entity Program + Course کاتالوگ
Scope: Program/Course + ساخت CourseClass از Course.
Done criteria: ساخت کلاس از روی Course ممکن.
Out of scope: LTI، marketplace دوره، syllabus ناشر.
Build loop: builds تا سبز.
```

---

### P016 — نرمال‌سازی Level به CEFR
- **Status کد:** Done  
- **Pri:** P0 · **Dep:** P015  
- **Scope:** CEFR list DOMAIN §13؛ محدود کردن سطح آزاد.  
- **Done criteria:** سطح آزاد بی‌قانون حذف/محدود.  
- **Out of scope:** AI placement speaking.

**پرامپت:**
```
فاز: P016
هدف: نرمال‌سازی Level به CEFR code list
Scope: code list Pre-A1..C2 روی Course/Class + mapping.
Done criteria: سطح آزاد بی‌قانون محدود/حذف.
Out of scope: AI speaking test.
Build loop: builds + تست تا سبز.
```

---

### P017 — Enrollment Status machine
- **Status کد:** Done  
- **Pri:** P0 · **Dep:** P014  
- **Scope:** PendingPayment/Active/Dropped/… + transitions + audit اولیه؛ Activate-on-pay هنوز اجباری نیست (R09).  
- **Done criteria:** انتقال وضعیت با Audit اولیه.  
- **Out of scope:** درگاه پرداخت، credit note.

**پرامپت:**
```
فاز: P017
هدف: Enrollment Status machine
Scope: state machine DOMAIN §7.1 + audit اولیه؛ Staff می‌تواند Active کند (پیش‌فرض موقت).
Done criteria: انتقال وضعیت با Audit اولیه.
Out of scope: Activate-on-pay اجباری، gateway.
Build loop: builds + تست state تا سبز.
```

---

### P018 — UI Staff enroll/drop/list
- **Status کد:** Done  
- **Pri:** P0 · **Dep:** P017  
- **Scope:** UI Staff فیلتر وضعیت؛ مسیر بدون اکسل برای یک کلاس آزمایشی.  
- **Done criteria:** بدون اکسل برای یک کلاس آزمایشی.  
- **Out of scope:** Transfer، Waitlist، Finance UI.

**پرامپت:**
```
فاز: P018
هدف: UI Staff enroll/drop/list فیلتر وضعیت
Scope: صفحات Staff برای مدیریت enrollment بر اساس status.
Done criteria: یک کلاس آزمایشی بدون اکسل.
Out of scope: Waitlist، Transfer، Finance.
Build loop: npm run build تا سبز؛ چک دستی Staff.
```

---

### P019 — Waitlist + offer
- **Status کد:** Done (2026-08-14)
- **Pri:** P1 · **Dep:** P018  
- **Scope:** WaitlistEntry + offer وقتی ظرفیت آزاد؛ TTL ساده.  
- **Done criteria:** صف کار می‌کند.  
- **Out of scope:** SMS، پرداخت خودکار offer.  
- **Cull:** اگر منابع کم، بعد از P023 انجام بده.
- **کد:** `WaitlistEntry` (Waiting/Offered/Accepted/Expired/Cancelled)؛ `POST/GET /api/Classes/{id}/waitlist`؛ offer خودکار بعد از drop/suspend/complete؛ TTL 48h؛ `POST /api/Waitlist/{id}/accept`؛ UI enrollments + student home؛ تست‌های `WaitlistTests` سبز.

**پرامپت:**
```
فاز: P019
هدف: Waitlist + offer وقتی ظرفیت آزاد شد
Scope: صف Waiting/Offered/Expired حداقلی.
Done criteria: صف کار می‌کند.
Out of scope: SMS، پرداخت خودکار.
Build loop: builds تا سبز.
```

---

### P020 — Transfer بین کلاس‌ها
- **Status کد:** Done  
- **Pri:** P1 · **Dep:** P018  
- **Scope:** مبدأ TransferredOut + مقصد Active + Audit.  
- **Done criteria:** تاریخچه درست.  
- **Out of scope:** تسویه مالی خودکار.
- **شواهد:** `TransferEnrollmentCommand`؛ `POST /api/Classes/enrollments/{id}/transfer`؛ UI انتقال در enrollments؛ `EnrollmentTransferTests` **5 Passed**؛ FE build سبز.

**پرامپت:**
```
فاز: P020
هدف: Transfer دانش‌آموز بین کلاس‌ها با تاریخچه
Scope: EnrollmentService.transfer + audit.
Done criteria: مبدأ TransferredOut، مقصد Active.
Out of scope: تسویه مالی خودکار transfer.
Build loop: builds + تست تا سبز.
```

---

### P021 — ClassSessionOccurrence generator
- **Status کد:** Done  
- **Scope:** تولید Occurrence از Schedule برای ۴ هفته جلو؛ UTC.  
- **Done criteria:** برای ۴ هفته جلو occurrence ساخته شود.  
- **Out of scope:** HolidayCalendar کامل، UI fancy.

**پرامپت:**
```
فاز: P021
هدف: ClassSessionOccurrence generator از Schedule
Scope: materialize ۴ هفته؛ Ends>Starts؛ ذخیره UTC.
Done criteria: occurrenceهای ۴ هفته ساخته می‌شود.
Out of scope: تقویم تعطیلات کامل، UI تقویم (P022).
Build loop: migration + builds تا سبز.
```

---

### P022 — تقویم UI بر اساس Occurrence
- **Status کد:** Done
- **Pri:** P1 · **Dep:** P021  
- **Scope:** تقویم معلم/دانش‌آموز؛ Join روی occurrence روز.  
- **Done criteria:** دکمه Join روی occurrence روز.  
- **Out of scope:** Google Calendar sync.

**پرامپت:**
```
فاز: P022
هدف: تقویم UI معلم/دانش‌آموز بر اساس Occurrence
Scope: نمایش occurrence + Join روز جاری/نزدیک.
Done criteria: دکمه Join روی occurrence روز.
Out of scope: sync تقویم خارجی.
Build loop: npm run build تا سبز.
```

---

### P023 — AttendanceRecord دستی
- **Status کد:** Done (2026-08-14)
- **Pri:** P0 · **Dep:** P021  
- **Scope:** Present/Late/Absent/Excused روی Occurrence؛ unique.  
- **Done criteria:** چهار وضعیت کار می‌کند.  
- **Out of scope:** auto از Live، گواهی.
- **کد:** `AttendanceRecord` + migration؛ `GET/PUT /api/Attendance`؛ AuthZ Teacher کلاس / Staff؛ فقط Active enrollment؛ UI از تقویم → `/dashboard/attendance/[occurrenceId]`؛ تست‌های `AttendanceManualTests` سبز.
---

### P024 — Attendance auto-assist از LiveSession
- **Status کد:** Done (2026-08-14)
- **Pri:** P1 · **Dep:** P023 (+ P012 ops موازی، بلاک‌کنندهٔ کد نیست)
- **Scope:** پیشنهاد خودکار + تأیید معلم؛ جایگزین کامل دستی نشود.  
- **Done criteria:** پیشنهاد + تأیید معلم.  
- **Out of scope:** biometrics، proctoring.
- **کد:** `LiveAttendancePolicy`؛ `GET /api/Attendance/suggestions`؛ `POST /api/Attendance/confirm-suggestions`؛ لینک Occurrence↔Live در Open؛ UI پیشنهاد/تأیید روی صفحه حضور؛ Manual حفظ می‌شود؛ تست‌های `AttendanceAutoAssistTests` + `LiveAttendancePolicyTests` سبز.

---

### P025 — گزارش حضور Staff + CSV
- **Status کد:** Done (2026-08-14)
- **Pri:** P1 · **Dep:** P023  
- **Scope:** جدول + CSV download.  
- **Done criteria:** CSV download.  
- **Out of scope:** BI خارجی.
- **کد:** `GET /api/Attendance/report` + `GET /api/Attendance/report.csv` (Staff/Director/Developer)؛ UI `/dashboard/classes/[id]/attendance-report`؛ تست‌های `AttendanceReportTests` سبز.

---

### P026 — تداخل زمانی معلم در Schedules
- **Status کد:** Done (2026-08-14)
- **Pri:** P1 · **Dep:** P021  
- **Scope:** هشدار هنگام ذخیره schedule تداخلی.  
- **Done criteria:** هشدار هنگام ذخیره.  
- **Out of scope:** بهینه‌ساز خودکار زمان‌بندی.
- **کد:** `TeacherScheduleConflict`؛ Create/Update Schedule → 409 اگر هم‌پوشانی همان معلم؛ UI `/dashboard/schedules` پیام تداخل؛ تست‌های `TeacherScheduleConflictTests` + `TeacherScheduleConflictApiTests` سبز.

---

### P027 — PlacementTest v1 MCQ + Attempt
- **Status کد:** Done (2026-08-14)
- **Pri:** P1 · **Dep:** P016  
- **Scope:** MCQ + RecommendedLevel ذخیره.  
- **Done criteria:** recommended level ذخیره می‌شود.  
- **Out of scope:** AI speaking، proctoring.  
- **کد:** `PlacementTest`/`Attempt`؛ `PlacementScorer` روی CEFR؛ `GET/POST /api/Placement`؛ UI `/dashboard/placement`؛ تست‌های `PlacementScorerTests` + `PlacementAttemptTests` سبز.

---

### P028 — جریان Staff: placement → پیشنهاد کلاس
- **Status کد:** Done (2026-08-14)
- **Pri:** P1 · **Dep:** P027 + P018  
- **Scope:** مسیر پذیرش کوتاه از نتیجه placement به کلاس.  
- **Done criteria:** مسیر پذیرش کوتاه.  
- **Out of scope:** ثبت‌نام سلف‌سرویس عمومی کامل.
- **کد:** `GET /api/Placement/suggestions?studentUserId=` (Staff)؛ کلاس‌های Active هم‌سطح CEFR؛ UI `/dashboard/placement/admit` با enroll؛ تست‌های `PlacementAdmissionTests` سبز.

---

### P029 — Announcement سطح کلاس
- **Status کد:** Done (2026-08-14)
- **Pri:** P1 · **Dep:** P018  
- **Scope:** Announcement per class؛ نمایش در student home.  
- **Done criteria:** دانش‌آموز در home می‌بیند.  
- **Out of scope:** شبکه اجتماعی، push native.
- **کد:** `ClassAnnouncement`؛ `POST /api/Announcements` (Teacher کلاس یا Staff)؛ `GET /api/Announcements/mine`؛ UI داشبورد home؛ تست‌های `ClassAnnouncementTests` سبز.

**پرامپت:**
```
فاز: P029
هدف: Announcement سطح کلاس
Scope: ایجاد توسط Teacher/Staff؛ نمایش student home.
Done criteria: دانش‌آموز در home می‌بیند.
Out of scope: social feed، native push.
Build loop: builds تا سبز.
```

---

### P030 — Notification in-app
- **Status کد:** Done (2026-08-14)
- **Pri:** P1 · **Dep:** P029  
- **Scope:** زنگوله برای announce + session soon.  
- **Done criteria:** زنگوله ساده.  
- **Out of scope:** SMS، marketing automation.
- **کد:** `InAppNotification`؛ fan-out روی `POST /api/Announcements`؛ sync `session.soon` در ۲۴h؛ `GET /api/Notifications/mine` + unread + read؛ `NotificationBell` در NavBar؛ تست‌های `InAppNotificationTests` سبز.

**پرامپت:**
```
فاز: P030
هدف: Notification in-app برای announce + session soon
Scope: in-app bell ساده.
Done criteria: زنگوله کار می‌کند.
Out of scope: SMS، کمپین مارکتینگ.
Build loop: builds تا سبز.
```

---

### P031 — Email session reminder (SMTP)
- **Status کد:** Done  
- **Pri:** P2 · **Dep:** P030  
- **Scope:** یک SMTP provider روی staging.  
- **Done criteria:** یک provider روی staging.  
- **Out of scope:** ESP پیچیده.  
- **شواهد:** `IEmailSender`/`SmtpEmailSender`؛ `EmailNotificationLog` dedup؛ sync در `GET /api/Notifications/*`؛ MailHog در `docker-compose.dev.yml`؛ `.env.example`؛ `EmailSessionReminderTests` **1 Passed**.

**پرامپت:**
```
فاز: P031
هدف: Email notification حداقل برای session reminder
Scope: SMTP staging + قالب reminder.
Done criteria: یک provider (SMTP) روی staging.
Out of scope: ESP سازمانی، SMS.
Build loop: builds تا سبز؛ ارسال تستی.
```

---

### P032 — Gate B
- **Status کد:** Done  
- **Pri:** P0 · **Dep:** P018–P025  
- **Scope:** یک ترم آزمایشی بدون اکسل enroll/attend؛ فقط blocker fix.  
- **Done criteria:** چک‌لیست Gate B امضا.  
- **Out of scope:** شروع Assignment قبل از امضا.
- **شواهد:** `GATE_B.md`؛ `GateBIntegrationTests`؛ fix تداخل slot تست (`TestOccurrenceHelper`)؛ **83/83 Passed**؛ FE build سبز.

**پرامپت:**
```
فاز: P032
هدف: Gate B — یک ترم آزمایشی بدون اکسل enroll/attend
Scope: چک‌لیست Gate B؛ فقط رفع blocker.
Done criteria: Gate B امضا.
Out of scope: Assignment/Quiz/Billing جدید.
Build loop: BE+FE سبز؛ سناریوی Staff دستی ثبت شود.
```

---

### P033 — ClassModule + مرتب‌سازی
- **Status کد:** Done  
- **Pri:** P0 · **Dep:** P032  
- **Scope:** معلم ماژول می‌سازد؛ SortOrder.  
- **Done criteria:** معلم ماژول می‌سازد.  
- **Out of scope:** Quiz، Gradebook، Rubric.
- **شواهد:** `ClassModule`؛ `GET/POST/PUT/DELETE /api/Modules` + reorder؛ UI `/dashboard/classes/[id]/modules`؛ `ClassModuleTests` **4 Passed**؛ suite **87/87**.

**پرامپت:**
```
فاز: P033
هدف: ClassModule + مرتب‌سازی مواد
Scope: CRUD ماژول + sort برای معلم کلاس.
Done criteria: معلم ماژول می‌سازد.
Out of scope: Quiz، Gradebook.
Build loop: builds تا سبز.
```

---

### P034 — اتصال Grammar/Library به Module
- **Pri:** P1 · **Dep:** P033  
- **Scope:** لینک محتوا؛ مسیر مرتب دانش‌آموز.  
- **Done criteria:** دانش‌آموز مسیر مرتب می‌بیند.  
- **Out of scope:** تولید هزار درس ناشر.

**پرامپت:**
```
فاز: P034
هدف: اتصال Grammar/Library به Module
Scope: لینک آیتم‌ها به ماژول؛ ACL اولیه کلاس.
Done criteria: دانش‌آموز مسیر مرتب می‌بیند.
Out of scope: محتوای ناشر بین‌المللی.
Build loop: builds تا سبز.
```

---

### P035 — Assignment entity
- **Pri:** P0 · **Dep:** P033  
- **Scope:** due date + max score؛ ایجاد معلم.  
- **Done criteria:** due date + max score.  
- **Out of scope:** AI grading، plagiarism.

**پرامپت:**
```
فاز: P035
هدف: Assignment entity + ایجاد توسط معلم
Scope: Assignment با DueAt/MaxScore/SubmissionType.
Done criteria: due date + max score.
Out of scope: AI tutor، plagiarism.
Build loop: builds تا سبز.
```

---

### P036 — Submission متن/فایل
- **Pri:** P0 · **Dep:** P035 · **Status:** Done (2026-08-14)  
- **Scope:** تحویل دانش‌آموز؛ وضعیت Draft/Submitted؛ ذخیره فایل روی volume با محدودیت ذهنی برای P039.  
- **Done criteria:** دانش‌آموز تحویل می‌دهد.  
- **Out of scope:** S3 اجباری مگر blocker؛ AI grading.

**پرامپت:**
```
فاز: P036
هدف: Submission متن/فایل + وضعیت
Scope: submission lifecycle حداقلی؛ فایل روی storage فعلی پروژه.
Done criteria: دانش‌آموز تحویل می‌دهد.
Out of scope: object storage کامل مگر درد فوری؛ AI grade.
Build loop: builds تا سبز.
```

---

### P037 — Grading queue + feedback
- **Pri:** P0 · **Dep:** P036 · **Status:** Done (2026-08-14)  
- **Scope:** نمره + توضیح معلم.  
- **Done criteria:** نمره + توضیح.  
- **Out of scope:** Rubric پیچیده، منحنی نمره.

**پرامپت:**
```
فاز: P037
هدف: Grading queue معلم + feedback
Scope: صف نمره‌دهی؛ Score ≤ MaxScore؛ feedback متنی.
Done criteria: نمره + توضیح.
Out of scope: Rubric چندبعدی اجباری.
Build loop: builds تا سبز.
```

---

### P038 — Late submission policy
- **Pri:** P1 · **Dep:** P037 · **Status:** Done (2026-08-14)  
- **Scope:** AllowLate / reject.  
- **Done criteria:** AllowLate/reject درست.  
- **Out of scope:** تقویم استثنای پیچیده.

**پرامپت:**
```
فاز: P038
هدف: Late submission policy
Scope: AllowLate و رد بعد DueAt وقتی false.
Done criteria: AllowLate/reject درست کار می‌کند.
Out of scope: holiday exceptions پیچیده.
Build loop: builds + تست تا سبز.
```

---

### P039 — محدودیت حجم/نوع فایل submission
- **Pri:** P1 · **Dep:** P036 · **Status:** Done (2026-08-14)  
- **Scope:** validation سرور MIME/size.  
- **Done criteria:** validation سرور.  
- **Out of scope:** antivirus کامل، CDN جهانی.

**پرامپت:**
```
فاز: P039
هدف: محدودیت حجم/نوع فایل submission
Scope: validation سرور + پیام خطا واضح.
Done criteria: validation سرور اعمال می‌شود.
Out of scope: antivirus سازمانی، CDN.
Build loop: builds + تست تا سبز.
```

---

### P040 — Quiz MCQ/TF + Attempt
- **Pri:** P0 · **Dep:** P033 · **Status:** Done (2026-08-14)
- **Scope:** یک آزمون پایلوت با نمره خودکار.
- **Done criteria:** یک آزمون پایلوت.
- **Out of scope:** FillBlank پیشرفته، bank عظیم، proctoring.

**پرامپت:**
```
فاز: P040
هدف: Quiz MCQ/TF + Attempt امتیاز خودکار
Scope: Quiz پایه + Attempt + score سیستمی.
Done criteria: یک آزمون پایلوت کار می‌کند.
Out of scope: proctoring، AI question gen.
Build loop: builds تا سبز.
```

---

### P041 — بانک سؤال سطح‌دار (minimal)
- **Pri:** P1 · **Dep:** P040 · **Status:** Done (2026-08-14)
- **Scope:** reuse محدود بین کلاس‌ها.
- **Done criteria:** reuse سؤال محدود ممکن.
- **Out of scope:** marketplace سؤال.
- **Cull:** اگر مالی پذیرش درد دارد، بعد از Invoice دستی.

**پرامپت:**
```
فاز: P041
هدف: بانک سؤال سطح‌دار (minimal)
Scope: bank مینیمال سطح‌دار با reuse محدود.
Done criteria: reuse سؤال بین کلاس‌ها محدود ممکن است.
Out of scope: marketplace سؤال، AI.
Build loop: builds تا سبز.
```

---

### P042 — Gradebook per class
- **Pri:** P1 · **Dep:** P037 + P040 · **Status:** Done (2026-08-14)
- **Scope:** جدول نمرات با وزن پیش‌فرض DOMAIN.
- **Done criteria:** وزن‌های پیش‌فرض.
- **Out of scope:** LTI grade passback، accreditation.

**پرامپت:**
```
فاز: P042
هدف: Gradebook per class (جدول)
Scope: جدول نمره کلاس؛ وزن پیش‌فرض Attendance/Homework/Quizzes.
Done criteria: وزن‌های پیش‌فرض اعمال/نمایش می‌شود.
Out of scope: LTI، outcomes دانشگاهی.
Build loop: builds تا سبز.
```

---

### P043 — تنظیم وزن نمره per Course/Class
- **Pri:** P1 · **Dep:** P042 · **Status:** Done (2026-08-14)
- **Scope:** ذخیره policy وزن.
- **Done criteria:** ذخیره policy.
- **Out of scope:** Rubric Speaking پیچیده.

**پرامپت:**
```
فاز: P043
هدف: تنظیم وزن نمره per Course/Class
Scope: ذخیره و اعمال policy وزن.
Done criteria: policy ذخیره می‌شود.
Out of scope: rubric speaking پیشرفته.
Build loop: builds تا سبز.
```

---

### P044 — CSV نمرات برای Staff
- **Pri:** P1 · **Dep:** P042 · **Status:** Done (2026-08-14)
- **Scope:** خروجی CSV معتبر.
- **Done criteria:** فایل معتبر.
- **Out of scope:** SIS دانشگاهی.

**پرامپت:**
```
فاز: P044
هدف: خروجی CSV نمرات برای Staff
Scope: export CSV gradebook.
Done criteria: فایل معتبر قابل باز شدن.
Out of scope: یکپارچگی SIS دولتی.
Build loop: builds تا سبز.
```

---

### P045 — Rubric ساده Writing (اختیاری)
- **Pri:** P2 · **Dep:** P037 · **Status:** Done (2026-08-14)
- **Scope:** ۳ معیار؛ اگر زمان کم → skip طبق cull.
- **Done criteria:** ۳ معیار یا تصمیم skip مستند.
- **Out of scope:** اجبار قبل از Gate C.

**پرامپت:**
```
فاز: P045
هدف: Rubric ساده برای Writing (اختیاری)
Scope: حداکثر ۳ معیار؛ اگر منابع کم Skip و در گزارش بنویس.
Done criteria: ۳ معیار یا skip مستند طبق ROADMAP §7.
Out of scope: اجباری کردن قبل از Gate C.
Build loop: اگر پیاده شد builds تا سبز.
```

---

### P046 — ProgressSnapshot
- **Pri:** P1 · **Dep:** P024 + P042 · **Status:** Done (2026-08-14)
- **Scope:** حضور+تکلیف+آزمون در student home.
- **Done criteria:** progress در student home.
- **Out of scope:** gamification، CEFR AI.

**پرامپت:**
```
فاز: P046
هدف: ProgressSnapshot (حضور+تکلیف+آزمون)
Scope: محاسبه ساده + نمایش student home.
Done criteria: progress در student home دیده می‌شود.
Out of scope: Duolingo-style XP، AI CEFR.
Build loop: builds تا سبز.
```

---

### P047 — Grammar authoring draft→publish
- **Pri:** P1 · **Dep:** P034 · **Status:** Done (2026-08-14)
- **Scope:** MD preview + publish واضح؛ طبق R06 Teacher فقط draft مگر Staff/Director publish.
- **Done criteria:** draft→publish واضح.
- **Out of scope:** تولید محتوا در مقیاس ناشر.

**پرامپت:**
```
فاز: P047
هدف: بهبود Grammar authoring (MD preview/publish)
Scope: preview + جریان draft→publish؛ سیاست publish = Staff/Director.
Done criteria: draft→publish واضح.
Out of scope: کتابخانه هزار درسی آماده.
Build loop: builds تا سبز.
```

---

### P048 — ACL سخت محتوا
- **Pri:** P1 · **Dep:** P034 · **Status:** Done (2026-08-14)
- **Scope:** دانش‌آموز فقط کلاس خودش؛ تست امنیتی منفی.
- **Done criteria:** تست امنیتی سبز.
- **Out of scope:** ABAC پیچیده.

**پرامپت:**
```
فاز: P048
هدف: ACL سخت محتوا — دانش‌آموز فقط کلاس خودش
Scope: INV-32 + تست منفی دسترسی کلاس دیگر.
Done criteria: تست امنیتی سبز.
Out of scope: ABAC، share عمومی اینترنت.
Build loop: builds + تست امنیتی تا سبز.
```

---

### P049 — لینک خارجی داخل Module
- **Pri:** P2 · **Dep:** P033 · **Status:** Done (2026-08-14)
- **Scope:** URL با عنوان؛ cullاگر زمان کم.
- **Done criteria:** URL با عنوان یا skip مستند.
- **Out of scope:** LTI 1.3.

**پرامپت:**
```
فاز: P049
هدف: لینک خارجی داخل Module
Scope: ExternalLink عنوان+URL؛ اگر زمان کم skip مستند.
Done criteria: URL با عنوان کار می‌کند یا skip طبق §7.
Out of scope: LTI launch.
Build loop: اگر پیاده شد builds تا سبز.
```

---

### P050 — Homework inbox دانش‌آموز
- **Pri:** P1 · **Dep:** P036 · **Status:** Done (2026-08-14)
- **Scope:** یک صفحه باز/گذشته.
- **Done criteria:** یک صفحه واحد.
- **Out of scope:** اپ native.

**پرامپت:**
```
فاز: P050
هدف: Homework inbox دانش‌آموز (باز/گذشته)
Scope: یک صفحه inbox تکالیف.
Done criteria: یک صفحه واحد باز/گذشته.
Out of scope: native mobile app.
Build loop: npm run build تا سبز؛ چک دستی دانش‌آموز.
```

---

### P051 — اعلان due-soon برای تکلیف
- **Pri:** P2 · **Dep:** P030 + P035 · **Status:** Done (2026-08-14)
- **Scope:** in-app (+email چون P031 موجود است).
- **Done criteria:** اعلان مهلت نزدیک برای تکلیف تحویل‌نشده در پنجرهٔ ۲۴ ساعت.
- **Out of scope:** SMS، native push، background worker جدا.

**پرامپت:**
```
فاز: P051
هدف: اعلان due-soon برای تکلیف
Scope: in-app + email اگر P031 موجود است.
Done criteria: دانش‌آموز قبل از مهلت اعلان می‌بیند.
Out of scope: SMS، marketing automation.
Build loop: builds تا سبز.
```

---

### P052 — Gate C
- **Status کد:** Done  
- **Pri:** P0 · **Dep:** P033–P042  
- **Scope:** یک کلاس کامل با ماژول+تکلیف+نمره؛ فقط امضا + تست یکپارچه.  
- **Done criteria:** چک‌لیست Gate C امضا.  
- **Out of scope:** FeePlan/Invoice (Gate D)، mute/kick (Gate E).
- **شواهد:** `GATE_C.md`؛ `GateCIntegrationTests`؛ `scripts/gate-ops-verify.ps1` شامل Gate C؛ **181/181 Passed**؛ FE build سبز.

**پرامپت:**
```
فاز: P052
هدف: Gate C — یک کلاس کامل با ماژول+تکلیف+نمره
Scope: چک‌لیست Gate C؛ فقط رفع blocker.
Done criteria: Gate C امضا.
Out of scope: Billing / mute-kick جدید.
Build loop: BE+FE سبز؛ سناریوی یکپارچه ثبت شود.
```

---

### P053 — FeePlan
- **Status کد:** Done  
- **Pri:** P0 · **Dep:** P032  
- **Scope:** مبلغ شهریه برای Course یا Class+Term؛ ارز IRR.  
- **Done criteria:** مبلغ تعریف می‌شود.  
- **Out of scope:** Invoice، Payment، درگاه آنلاین، job دیرکرد.
- **شواهد:** `FeePlan`؛ `PUT/GET /api/FeePlans` + `GET resolve`؛ UI `/dashboard/fees`؛ migration `FeePlan`؛ **10** تست FeePlan؛ suite **191 Passed**؛ FE build سبز.

**پرامپت:**
```
فاز: P053
هدف: FeePlan برای Course/Class+Term
Scope: تعریف مبلغ شهریه؛ XOR دوره/کلاس؛ Term اختیاری.
Done criteria: مبلغ تعریف می‌شود.
Out of scope: Invoice، Payment، درگاه.
Build loop: builds تا سبز.
```

---

### P054 — Invoice + LineItems
- **Status کد:** Done  
- **Pri:** P0 · **Dep:** P053 + P017  
- **Scope:** صدور فاکتور از روی enrollment با یک LineItem از FeePlan.  
- **Done criteria:** صادر از روی enrollment.  
- **Out of scope:** PaymentRecord، درگاه، PDF، تخفیف خطی، Overdue job.
- **شواهد:** `Invoice` + `InvoiceLineItem`؛ `POST/GET /api/Invoices`؛ UI صدور روی enrollments؛ **8** تست Invoice؛ suite **199 Passed**؛ FE build سبز.

**پرامپت:**
```
فاز: P054
هدف: Invoice + LineItems
Scope: صدور از روی enrollment با خط از FeePlan.
Done criteria: فاکتور صادر می‌شود.
Out of scope: Payment، PDF، تخفیف، درگاه.
Build loop: builds تا سبز.
```

---

### P055 — PaymentRecord دستی
- **Status کد:** Done  
- **Pri:** P0 · **Dep:** P054  
- **Scope:** ثبت رسید نقد/کارت/واریز روی فاکتور Issued/PartiallyPaid؛ جمع پرداخت ≤ NetAmount؛ وضعیت Paid وقتی جمع برابر Net.  
- **Done criteria:** رسید ثبت می‌شود.  
- **Out of scope:** OnlineGateway، Receipt/Invoice PDF، Overdue job، Activate-on-Pay، Void/credit note، لیست بدهکاران، مشاهدهٔ دانش‌آموز.
- **شواهد:** `PaymentRecord`؛ `POST /api/Invoices/{id}/payments`؛ UI ثبت رسید روی enrollments؛ **7** تست دامنه+API پرداخت + رگرسیون Invoice؛ suite **206 Passed**؛ FE build سبز.

**پرامپت:**
```
فاز: P055
هدف: PaymentRecord دستی (نقد/کارت/واریز)
Scope: ثبت رسید Staff روی Invoice؛ Issued→PartiallyPaid/Paid.
Done criteria: رسید ثبت می‌شود.
Out of scope: درگاه، PDF، Overdue job، Activate-on-Pay.
Build loop: builds تا سبز.
```

---

### P056 — وضعیت Invoice و Overdue job
- **Status کد:** Done  
- **Pri:** P0 · **Dep:** P055  
- **Scope:** Issued/PartiallyPaid بعد از DueDate → Overdue؛ Paid/Void دست‌نخورده؛ پرداخت کامل Overdue را Paid می‌کند.  
- **Done criteria:** status درست.  
- **Out of scope:** PDF، درگاه، Activate-on-Pay، لیست بدهکاران UI، یادآوری بدهی.
- **شواهد:** `MarkOverdueIfPastDue`؛ `POST /api/Invoices/overdue-sweep`؛ `InvoiceOverdueHostedService` ساعتی (غیر Testing)؛ UI ثبت رسید روی Overdue؛ **6** تست P056 + رگرسیون Invoice/Payment؛ suite **212 Passed**؛ FE build سبز.

**پرامپت:**
```
فاز: P056
هدف: وضعیت Invoice و Overdue job ساده
Scope: Issued/PartiallyPaid بعد DueDate → Overdue؛ job ساعتی + sweep دستی Staff.
Done criteria: status درست بماند.
Out of scope: PDF، درگاه، Activate-on-Pay، لیست بدهکاران.
Build loop: builds تا سبز.
```

---

### P057 — سیاست Activate-on-Pay
- **Status کد:** Done  
- **Pri:** P1 · **Dep:** P017 + P055  
- **Scope:** فلگ `Billing:ActivateOnPay`؛ وقتی روشن، ثبت‌نام PendingPayment می‌ماند تا فاکتور Paid شود؛ پیش‌پرداخت فعال نمی‌کند؛ اگر ظرفیت پر باشد پرداخت ثبت می‌شود ولی enrollment فعال نمی‌شود.  
- **Done criteria:** PendingPayment تا پرداخت.  
- **Out of scope:** درگاه آنلاین، PDF، لیست بدهکاران، void/credit note، UI فلگ‌های عمومی (P095).
- **شواهد:** `BillingOptions`؛ `GET /api/Invoices/billing-policy`؛ فعال‌سازی روی Paid؛ UI enrollments؛ **3** تست P057؛ suite **215 Passed**؛ FE build سبز.

**پرامپت:**
```
فاز: P057
هدف: سیاست Activate-on-Pay (feature flag)
Scope: فلگ config؛ PendingPayment تا Paid کامل.
Done criteria: PendingPayment تا پرداخت.
Out of scope: درگاه، PDF، بدهکاران، void.
Build loop: builds تا سبز.
```

---

### P058 — UI Staff مالی: بدهکاران، جستجو
- **Status کد:** Done  
- **Pri:** P1 · **Dep:** P056  
- **Scope:** فهرست معوقه + جستجو نام/ایمیل/کلاس؛ فیلتر همه بدهکاران (Issued/PartiallyPaid/Overdue).  
- **Done criteria:** لیست معوقه.  
- **Out of scope:** PDF رسید/فاکتور، درگاه، گزارش درآمد ترم، یادآوری بدهی، مشاهدهٔ دانش‌آموز.
- **شواهد:** `GET /api/Invoices?status=Overdue&q=` و `unpaid=true`؛ `/dashboard/debtors`؛ **3** تست `DebtorTests`؛ suite **218 Passed**؛ FE build سبز.

**پرامپت:**
```
فاز: P058
هدف: UI Staff مالی: بدهکاران، جستجو
Scope: لیست معوقه + جستجو؛ لینک ثبت رسید به enrollments.
Done criteria: لیست معوقه قابل دیدن و جستجو باشد.
Out of scope: PDF، درگاه، گزارش درآمد، یادآوری بدهی.
Build loop: builds تا سبز.
```

---

### P059 — Receipt PDF
- **Status کد:** Done  
- **Pri:** P1 · **Dep:** P055  
- **Scope:** PDF رسید یک PaymentRecord برای چاپ پذیرش Staff.  
- **Done criteria:** دانلود/چاپ.  
- **Out of scope:** Invoice PDF، درگاه، گزارش درآمد، مشاهدهٔ دانش‌آموز.
- **شواهد:** `GET /api/Invoices/{id}/payments/{paymentId}/receipt.pdf`؛ QuestPDF + Vazirmatn؛ دکمه دانلود در enrollments؛ **2** تست `ReceiptPdfTests`؛ suite **220 Passed**؛ FE build سبز.

**پرامپت:**
```
فاز: P059
هدف: Receipt PDF
Scope: PDF رسید پرداخت Staff؛ دانلود از enrollments.
Done criteria: دانلود/چاپ رسید پرداخت.
Out of scope: Invoice PDF، درگاه، گزارش درآمد.
Build loop: builds تا سبز.
```

---

### P060 — Invoice PDF
- **Status کد:** Done  
- **Pri:** P1 · **Dep:** P054  
- **Scope:** PDF فاکتور با قالب آموزشگاه برای چاپ پذیرش Staff.  
- **Done criteria:** قالب آموزشگاه؛ دانلود/چاپ.  
- **Out of scope:** درگاه، تخفیف خطی، credit note، گزارش درآمد ترم، مشاهدهٔ دانش‌آموز.
- **شواهد:** `GET /api/Invoices/{id}/invoice.pdf`؛ QuestPDF + Vazirmatn A4؛ دانلود از enrollments و بدهکاران؛ **2** تست `InvoicePdfTests`؛ suite **222 Passed**؛ FE build سبز.

**پرامپت:**
```
فاز: P060
هدف: Invoice PDF
Scope: PDF فاکتور Staff با قالب آموزشگاه؛ دانلود از enrollments.
Done criteria: قالب آموزشگاه؛ دانلود/چاپ فاکتور.
Out of scope: درگاه، تخفیف خطی، credit note، گزارش درآمد ترم.
Build loop: builds تا سبز.
```

---

### P061 — تخفیف خطی روی Invoice با Audit
- **Status کد:** Done
- **Pri:** P1 · **Dep:** P054
- **Scope:** تخفیف مبلغی (flat) روی Invoice؛ Net = Total − Discount؛ Audit هر تغییر؛ Net ≥ Paid؛ رد روی Paid/Void/Draft.
- **Done criteria:** net درست؛ ردیف Audit.
- **Out of scope:** Scholarship entity، credit note، void، درگاه، گزارش درآمد، مشاهدهٔ دانش‌آموز.
- **شواهد:** `Invoice.ApplyDiscount` + `InvoiceDiscountChange`؛ `PUT /api/Invoices/{id}/discount`؛ UI تخفیف در enrollments؛ **8** تست دامنه+API تخفیف؛ suite **230 Passed**؛ FE build سبز.

**پرامپت:**
```
فاز: P061
هدف: تخفیف خطی روی Invoice با Audit
Scope: مبلغ تخفیف روی فاکتور + ردیف Audit؛ net درست.
Done criteria: net درست.
Out of scope: scholarship کامل، credit note، void، درگاه.
Build loop: builds تا سبز.
```

---

### P062 — Credit note / void امن
- **Status کد:** Done
- **Pri:** P2 · **Dep:** P055
- **Scope:** ابطال فاکتور بدون حذف تاریخچه پرداخت؛ unpaid→Void+Audit؛ با پرداخت→CreditNote برابر PaidAmount + Void؛ دلیل الزامی؛ صدور مجدد پس از Void مجاز.
- **Done criteria:** بدون پاک‌کردن تاریخچه.
- **Out of scope:** درگاه، گزارش درآمد ترم، مشاهدهٔ دانش‌آموز، enrollment rollback، credit note جزئی بدون void.
- **شواهد:** `Invoice.Void` + `CreditNote` + `InvoiceVoidChange`؛ `POST /api/Invoices/{id}/void`؛ UI ابطال در enrollments؛ **7** تست دامنه+API؛ suite **237 Passed**؛ FE build سبز.

**پرامپت:**
```
فاز: P062
هدف: Credit note / void امن
Scope: ابطال فاکتور؛ با پرداخت credit note؛ بدون حذف Payment.
Done criteria: بدون پاک‌کردن تاریخچه.
Out of scope: درگاه، گزارش درآمد، مشاهدهٔ دانش‌آموز.
Build loop: builds تا سبز.
```

---

### P063 — گزارش درآمد ترم (Director)
- **Status کد:** Done
- **Pri:** P1 · **Dep:** P056
- **Scope:** جمع PaymentRecord در بازه برای کلاس‌های یک Term؛ پیش‌فرض بازه = تاریخ ترم؛ credit note همان بازه از خالص کسر؛ فقط Director/Developer.
- **Done criteria:** جمع Paid در بازه.
- **Out of scope:** درگاه، مشاهدهٔ دانش‌آموز، یادآوری بدهی، Gate D، CSV export.
- **شواهد:** `GET /api/Invoices/revenue?termId=&from=&to=`؛ UI `/dashboard/revenue`؛ **4** تست `TermRevenueTests`؛ suite **241 Passed**؛ FE build سبز.

**پرامپت:**
```
فاز: P063
هدف: گزارش درآمد ترم (Director)
Scope: جمع Paid در بازه برای ترم.
Done criteria: جمع Paid در بازه.
Out of scope: درگاه، مشاهدهٔ دانش‌آموز، یادآوری بدهی.
Build loop: builds تا سبز.
```

---

### P064 — اتصال اولیهٔ درگاه آنلاین محلی (اختیاری)
- **Status کد:** Done
- **Pri:** P2 · **Dep:** P055
- **Scope:** فلگ `Billing:OnlineGatewayEnabled` (پیش‌فرض false)؛ start/verify sandbox محلی؛ PaymentRecord با Method=OnlineGateway + Authority؛ بدون PSP واقعی.
- **Done criteria:** sandbox موفق؛ قابل خاموشی.
- **Out of scope:** PSP واقعی (زرین‌پال و غیره)، مشاهدهٔ دانش‌آموز، یادآوری بدهی، Gate D.
- **شواهد:** `OnlinePaymentIntent`؛ `POST /api/Invoices/{id}/gateway/start` + `POST /api/Invoices/gateway/verify`؛ UI sandbox؛ **4** تست؛ suite **245 Passed**؛ FE build سبز.

**پرامپت:**
```
فاز: P064
هدف: اتصال اولیهٔ درگاه آنلاین محلی (اختیاری)
Scope: sandbox محلی با فلگ خاموش‌شدنی.
Done criteria: sandbox موفق؛ قابل خاموشی.
Out of scope: PSP واقعی، مشاهدهٔ دانش‌آموز، یادآوری بدهی.
Build loop: builds تا سبز.
```

---

### P065 — دانش‌آموز: مشاهدهٔ فاکتورها/وضعیت پرداخت
- **Status کد:** Done
- **Pri:** P1 · **Dep:** P056
- **Scope:** `GET /api/Invoices/mine` فقط Student؛ فقط فاکتورهای خودش؛ وضعیت/مانده/پرداخت‌ها؛ UI فقط‌خواندنی.
- **Done criteria:** read-only.
- **Out of scope:** پرداخت توسط دانش‌آموز، PDF، یادآوری بدهی، تغییر فاکتور.
- **شواهد:** `GetMyInvoicesQuery`؛ `/dashboard/invoices`؛ **3** تست `StudentInvoiceTests`؛ suite **248 Passed**؛ FE build سبز.

**پرامپت:**
```
فاز: P065
هدف: دانش‌آموز مشاهده فاکتورها/وضعیت پرداخت
Scope: read-only لیست فاکتورهای خود دانش‌آموز.
Done criteria: read-only.
Out of scope: پرداخت دانش‌آموز، PDF، یادآوری بدهی.
Build loop: builds تا سبز.
```

---

### P066 — یادآوری بدهی (in-app/email)
- **Status کد:** Done
- **Pri:** P2 · **Dep:** P031 + P056
- **Scope:** قالب `invoice.debtReminder`؛ sync روی poll اعلان‌ها؛ فاکتور unpaid با DueDate ≤ امروز+۷؛ یک in-app + یک email per invoice؛ bell → `/dashboard/invoices`.
- **Done criteria:** قالب مشخص.
- **Out of scope:** PSP، SMS، job جدا، تغییر فاکتور، تست INV-40..42.
- **شواهد:** `NotificationSync.EnsureInvoiceDebtReminderAsync` + email sync؛ **2** تست `InvoiceDebtReminderTests`؛ suite **250 Passed**؛ FE build سبز.

**پرامپت:**
```
فاز: P066
هدف: یادآوری بدهی (in-app/email)
Scope: قالب invoice.debtReminder؛ lead ۷ روز؛ dedupe؛ لینک invoices.
Done criteria: قالب مشخص.
Out of scope: PSP، SMS، Gate D، تست INV.
Build loop: builds تا سبز.
```

---

### P067 — تست‌های دامنهٔ مالی (INV-40..42)
- **Status کد:** Done
- **Pri:** P1 · **Dep:** P055–P062
- **Scope:** unit tests صریح برای DOMAIN Money: INV-40 amount>0؛ INV-41 Σ payments ≤ net؛ INV-42 void بدون پرداخت یا با CreditNote.
- **Done criteria:** suite سبز.
- **Out of scope:** API جدید، UI، Gate D، PSP.
- **شواهد:** `MoneyInvariantTests` (**5**)؛ suite **255 Passed**.

**پرامپت:**
```
فاز: P067
هدف: تست‌های دامنه مالی INV-40..42
Scope: MoneyInvariantTests فقط؛ بدون feature جدید.
Done criteria: suite سبز.
Out of scope: Gate D، UI، درگاه.
Build loop: builds تا سبز.
```

---

### P068 — Gate D: ترم پایلوت وصول دستی
- **Status کد:** Done (automated ops sign-off)
- **Pri:** P0 · **Dep:** P058–P063
- **Scope:** سناریوی یکپارچهٔ یک ترم: FeePlan → Invoice → Overdue/Debt → Payment دستی → Receipt PDF → revenue؛ سند `GATE_D.md`؛ اسکریپت ops.
- **Done criteria:** Gate D امضا.
- **Out of scope:** PSP واقعی، Gate E/F، feature جدید billing.
- **شواهد:** `GATE_D.md`؛ `GateDIntegrationTests`؛ `scripts/gate-ops-verify.ps1` شامل Gate D؛ suite **256 Passed**.

**پرامپت:**
```
فاز: P068
هدف: Gate D — یک ترم پایلوت با وصول دستی کامل
Scope: GateDIntegrationTests + GATE_D.md + gate-ops-verify.
Done criteria: Gate D امضا.
Out of scope: PSP، mute/kick، Gate E.
Build loop: builds تا سبز.
```

---

### P069 — TURN server در docker/prod و مستند
- **Status کد:** Done (کد/compose/docs؛ امضای NAT میدانی = ops)
- **Pri:** P0 · **Dep:** P012
- **Scope:** `deploy/coturn/docker-compose.yml`؛ `TURN.md` با چک‌لیست NAT دو شبکه؛ env credential؛ `TurnConfigTests`.
- **Done criteria:** تست/مستند پشت NAT دو شبکه.
- **Out of scope:** ICE restart (P070)، mute/kick، SFU، turns: TLS.
- **شواهد:** `TURN.md`؛ `deploy/coturn`؛ **3** تست `TurnConfigTests`؛ suite **259 Passed**.

**پرامپت:**
```
فاز: P069
هدف: TURN در docker/prod + مستند
Scope: deploy/coturn + TURN.md + TurnConfigTests؛ بدون reconnect UX.
Done criteria: مستند NAT دو شبکه + compose prod.
Out of scope: P070، mute/kick، SFU.
Build loop: builds تا سبز.
```

---

### P070 — ICE restart / reconnect UX
- **Status کد:** Done
- **Pri:** P0 · **Dep:** P069
- **Scope:** پس از `disconnected` (grace ۱.۵s) یا `failed`، renegotiate با `iceRestart`؛ سقف ۳ تلاش؛ بنر کلاس + badge روی tile.
- **Done criteria:** قطع کوتاه بازیابی می‌شود.
- **Out of scope:** mute/kick، waiting room، SFU، telemetry کامل.
- **شواهد:** `useWebRtcMesh` + `iceRestartPolicy`؛ `node scripts/ice-restart-policy-smoke.mjs`؛ FE build سبز.

**پرامپت:**
```
فاز: P070
هدف: ICE restart / reconnect UX
Scope: mesh ICE restart + UX بازیابی؛ بدون mute/kick.
Done criteria: قطع کوتاه بازیابی می‌شود.
Out of scope: P071+، SFU.
Build loop: npm run build تا سبز.
```

---

### P071 — Teacher: mute-all / mute one
- **Status کد:** Done
- **Pri:** P0 · **Dep:** P012
- **Scope:** hub `MuteAll` / `SetMediaPermission`؛ UI میوت‌همه + میوت/آن‌میوت per tile برای معلم جلسه؛ دانش‌آموز force-mute؛ تست کنترل اعمال می‌شود.
- **Done criteria:** کنترل اعمال می‌شود.
- **Out of scope:** kick / LockJoin (P072)، raise hand، waiting room.
- **شواهد:** `MuteControlTests` (**4**)؛ suite **263 Passed**؛ FE build سبز.

**پرامپت:**
```
فاز: P071
هدف: Teacher mute-all / mute one
Scope: کنترل میکروفون معلم؛ UI + تست؛ بدون kick.
Done criteria: کنترل اعمال می‌شود.
Out of scope: P072 kick/lock.
Build loop: builds تا سبز.
```

---

### P072 — Teacher: kick + LockJoin
- **Status کد:** Done
- **Pri:** P0 · **Dep:** P071
- **Scope:** `Kick` با `IsKicked`؛ `LockJoin` / `UnlockJoin` (رفع بن اخراج)؛ UI اخراج + قفل Join؛ Join رد تا unlock.
- **Done criteria:** فرد اخراج‌شده برنمی‌گردد تا unlock.
- **Out of scope:** raise hand، waiting room، breakout.
- **شواهد:** migration `LiveSessionLockJoinAndKick`؛ `KickLockTests` (**3**)؛ suite **266 Passed**؛ FE build سبز.

**پرامپت:**
```
فاز: P072
هدف: Teacher kick + LockJoin
Scope: اخراج + قفل Join؛ بدون raise hand.
Done criteria: اخراج‌شده تا unlock برنمی‌گردد.
Out of scope: P073+.
Build loop: builds تا سبز.
```

---

### P073 — Raise hand + Teacher acknowledge
- **Status کد:** Done
- **Pri:** P1 · **Dep:** P071
- **Scope:** `IsHandRaised`؛ hub RaiseHand/LowerHand/AcknowledgeHand؛ رویداد `HandStateChanged` + RoomState؛ UI دست دانش‌آموز + تأیید معلم.
- **Done criteria:** state sync.
- **Out of scope:** waiting room، breakout، mute تغییر.
- **شواهد:** migration `LiveSessionHandRaised`؛ `RaiseHandTests` (**3**)؛ suite **269 Passed**؛ FE build سبز؛ گروه‌بندی hub با `RoomCode`.

**پرامپت:**
```
فاز: P073
هدف: Raise hand + Teacher acknowledge
Scope: دست بلند + تأیید معلم + sync؛ بدون waiting room.
Done criteria: state sync.
Out of scope: P074+.
Build loop: builds تا سبز.
```

---

### P074 — Waiting room ساده (اختیاری flag)
- **Status کد:** Done
- **Pri:** P1 · **Dep:** P072
- **Scope:** `WaitingRoomEnabled`؛ `IsAdmitted`؛ hub SetWaitingRoom / AdmitWaiting / DenyWaiting؛ دانش‌آموز تا تأیید وارد AV/اتاق نمی‌شود؛ UI اتاق انتظار + تأیید/رد.
- **Done criteria:** تأیید ورود.
- **Out of scope:** whiteboard، breakout، capacity UI.
- **شواهد:** migration `LiveSessionWaitingRoom`؛ `WaitingRoomTests` (**3**)؛ suite **272 Passed**؛ FE build سبز.

**پرامپت:**
```
فاز: P074
هدف: Waiting room ساده (اختیاری flag)
Scope: فلگ اتاق انتظار + Admit/Deny؛ بدون whiteboard/breakout.
Done criteria: تأیید ورود.
Out of scope: P075+.
Build loop: builds تا سبز.
```

---

### P075 — Whiteboard sync پایدار + clear teacher
- **Status کد:** Done
- **Pri:** P1 · **Dep:** P012
- **Scope:** state وایت‌بورد در hub با `seq`؛ snapshot برای late join؛ صف ops در FE؛ `ClearWhiteboard` فقط معلم؛ canvas/text همزمان mount.
- **Done criteria:** ۲ کلاینت همزمان بدون drift فاحش.
- **Out of scope:** media share library state، chat moderation، breakout.
- **شواهد:** `WhiteboardSyncTests` (**3**)؛ suite **275 Passed**؛ FE build سبز.

**پرامپت:**
```
فاز: P075
هدف: Whiteboard sync پایدار + clear teacher
Scope: sync با seq/snapshot + clear معلم؛ بدون media share.
Done criteria: ۲ کلاینت بدون drift فاحش.
Out of scope: P076+.
Build loop: builds تا سبز.
```

---

### P076 — Media share معلم از Library با state
- **Status کد:** Done
- **Pri:** P1 · **Dep:** P075
- **Scope:** `ShareLibraryItem` معلم‌only با state در hub؛ `LibraryShareState` برای late join؛ `ClearSharedLibrary`؛ UI اشتراک فقط معلم.
- **Done criteria:** همه همان آیتم را می‌بینند.
- **Out of scope:** chat moderation، rate limit، breakout.
- **شواهد:** `LibraryShareTests` (**3**)؛ suite **278 Passed**؛ FE build سبز.

**پرامپت:**
```
فاز: P076
هدف: Media share معلم از Library با state
Scope: اشتراک Library با state همگام؛ بدون chat moderation.
Done criteria: همه همان آیتم را می‌بینند.
Out of scope: P077+.
Build loop: builds تا سبز.
```

---

### P077 — Chat moderation (delete/hide) + rate limit
- **Status کد:** Done
- **Pri:** P1 · **Dep:** P006
- **Scope:** `IsHidden` + soft-delete؛ hub HideChatMessage/DeleteChatMessage معلم‌only؛ rate limit ۵ پیام / ۱۰ ثانیه؛ UI پنهان/حذف.
- **Done criteria:** ضد اسپم.
- **Out of scope:** telemetry، edge rate limit (P093)، breakout.
- **شواهد:** migration `ChatMessageHidden`؛ `ChatModerationTests` (**2**)؛ suite **280 Passed**؛ FE build سبز.

**پرامپت:**
```
فاز: P077
هدف: Chat moderation (delete/hide) + rate limit
Scope: پنهان/حذف معلم + ضد اسپم چت؛ بدون telemetry.
Done criteria: ضد اسپم.
Out of scope: P078+.
Build loop: builds تا سبز.
```

---

### P078 — Session quality telemetry (packet loss proxy/logs)
- **Status کد:** Done
- **Pri:** P2 · **Dep:** P069
- **Scope:** `getStats` → packet-loss proxy؛ hub `ReportSessionQuality` + لاگ ساختاریافته؛ store حافظه‌ای؛ API Dev؛ صفحه `/dashboard/session-quality`.
- **Done criteria:** داشبورد سادهٔ Dev.
- **Out of scope:** occurrence binding، breakout، recording، SFU.
- **شواهد:** `SessionQualityTests` (**3**)؛ smoke `session-quality-stats-smoke.mjs`؛ suite **283 Passed**؛ FE build سبز.

**پرامپت:**
```
فاز: P078
هدف: Session quality telemetry (packet loss proxy/logs)
Scope: proxy loss + لاگ + داشبورد Dev؛ بدون breakout/recording.
Done criteria: داشبورد سادهٔ Dev.
Out of scope: P079+.
Build loop: builds تا سبز.
```

---

### P080 — Breakout rooms v1 (۲ گروه)
- **Status کد:** Done
- **Pri:** P2 · **Dep:** P071
- **Scope:** `StartBreakout` / `EndBreakout`؛ تخصیص round-robin به ۲ گروه؛ فیلتر `RoomState` + مسدود کردن `SendSignal` بین‌گروهی (معلم مستثنی)؛ UI معلم + `syncPeers` در mesh.
- **Done criteria:** AV پایدار (Gate A–D) + ۲ گروه عملی.
- **Out of scope:** recording، capacity UI، occurrence binding، SFU، N>2 گروه.
- **شواهد:** `BreakoutRoomsTests` (**3**)؛ suite **289 Passed**؛ FE build سبز.

**پرامپت:**
```
فاز: P080
هدف: Breakout rooms v1 (۲ گروه)
Scope: start/end + فیلتر سیگنال/peer؛ بدون recording/capacity.
Done criteria: دو گروه عملی وقتی AV پایدار است.
Out of scope: P081+.
Build loop: builds تا سبز.
```

---

### P081 — Recording metadata (شروع/پایان/مسیر) بدون وعدهٔ کامل
- **Status کد:** Done
- **Pri:** P1 · **Dep:** P079 (در ROADMAP؛ اجرا روی LiveSession بدون تکمیل رسمی P079)
- **Scope:** `RecordingStatus` None/Pending/Available/Failed؛ فیلدهای start/end/path؛ REST + Hub؛ Close وقتی Pending → Failed؛ UI معلم.
- **Done criteria:** فلگ Available/Failed.
- **Out of scope:** ضبط واقعی media، پخش، SFU، capacity UI، occurrence binding کامل.
- **شواهد:** migration `LiveSessionRecordingMetadata`؛ `RecordingMetadataTests` (**4**)؛ suite **293 Passed**؛ FE build سبز.

**پرامپت:**
```
فاز: P081
هدف: Recording metadata (شروع/پایان/مسیر)
Scope: Pending→Available/Failed + path؛ بدون ضبط واقعی.
Done criteria: فلگ Available/Failed.
Out of scope: P082+.
Build loop: builds تا سبز.
```

---

### P082 — ظرفیت و وضعیت اتاق در UI شفاف
- **Status کد:** Done
- **Pri:** P1 · **Dep:** P072
- **Scope:** برچسب اشغال اتاق از `maxParticipants`؛ پیام DoD «۱۰/۱۰ پر»؛ بنر/وضعیت «اتاق پر»؛ نمایش در لیست جلسات باز؛ map خطای Join پر.
- **Done criteria:** پیام «۱۰/۱۰ پر».
- **Out of scope:** افزایش ظرفیت >۱۰، SFU، Gate E، occurrence binding.
- **شواهد:** `lib/roomCapacity.ts`؛ smoke `room-capacity-ui-smoke.mjs`؛ `RoomCapacityUiTests` (**4**)؛ suite **297 Passed**؛ FE build سبز.

**پرامپت:**
```
فاز: P082
هدف: ظرفیت و وضعیت اتاق در UI شفاف
Scope: برچسب ۱۰/۱۰ پر + بنر؛ بدون SFU/Gate E.
Done criteria: پیام «۱۰/۱۰ پر».
Out of scope: P083+.
Build loop: builds تا سبز.
```

---

### P083 — تست میدانی ۲۰ جلسهٔ داخلی / چک‌لیست شبکه
- **Status کد:** Done (automated field proxy + checklist doc)
- **Pri:** P0 · **Dep:** P069–P077
- **Scope:** ۲۰ سیکل open→Join hub→leave→close؛ گزارش موفقیت Join؛ چک‌لیست شبکه در `FIELD_P083.md`؛ verify script.
- **Done criteria:** گزارش موفقیت Join.
- **Out of scope:** امضای Gate E (P084)، mute/kick field sample، SFU، NAT دو شبکه واقعی (ops).
- **شواهد:** `FieldSessionJoinTests` (**1** — 20/20 Join)؛ `FIELD_P083.md`؛ `scripts/field-p083-verify.ps1`؛ suite **298 Passed**.

**پرامپت:**
```
فاز: P083
هدف: تست میدانی ۲۰ جلسهٔ داخلی / چک‌لیست شبکه
Scope: گزارش Join success + checklist؛ بدون Gate E امضا.
Done criteria: گزارش موفقیت Join.
Out of scope: P084+.
Build loop: builds تا سبز.
```

---

### P084 — Gate E: Join success ≥ 95% داخلی + mute/kick
- **Status کد:** Done (automated Gate E sign-off)
- **Pri:** P0 · **Dep:** P083
- **Scope:** `GateEIntegrationTests` (Join ≥95٪ روی ۲۰ session؛ mute+kick+unlock؛ TURN + hub rejoin)؛ `GATE_E.md`؛ تصمیم کتبی mesh (بدون SFU RFP).
- **Done criteria:** Gate E امضا.
- **Out of scope:** Gate F، SFU، AuditLog (P085)، occurrence binding، NAT دو شبکه واقعی (ops).
- **شواهد:** `GateEIntegrationTests` (**3**)؛ `GATE_E.md`؛ suite **301 Passed**.

**پرامپت:**
```
فاز: P084
هدف: Gate E — Join ≥95% داخلی + mute/kick
Scope: امضای Gate E؛ بدون SFU/Gate F.
Done criteria: Gate E امضا.
Out of scope: P085+.
Build loop: builds تا سبز.
```

---

### P085 — AuditLog برای enroll/pay/role/grade/kick
- **Status کد:** Done
- **Pri:** P0 · **Dep:** P068 + P084
- **Scope:** `AuditLog` entity + writer؛ هوک روی enroll / payment دستی / role change / grade / kick؛ `GET /api/AuditLogs` (Director/Developer)؛ صفحهٔ `/dashboard/audit`؛ migration.
- **Done criteria:** جستجوی Director.
- **Out of scope:** CertificateIssue (P086+)، i18n، Parent portal، occurrence binding (P079)، Gate F.
- **شواهد:** `AuditLogTests` (**2**)؛ migration `AuditLog`؛ FE `/dashboard/audit`؛ suite **303 Passed**.

**پرامپت:**
```
فاز: P085
هدف: AuditLog برای enroll/pay/role/grade/kick
Scope: entity + write hooks + Director search API/UI؛ بدون certificate/i18n.
Done criteria: جستجوی Director.
Out of scope: P086+.
Build loop: builds تا سبز.
```

---

### P086 — Certificate Attendance بر اساس درصد حضور
- **Status کد:** Done
- **Pri:** P1 · **Dep:** P025 + P046
- **Scope:** `Certificate` (Type=Attendance) + serial یکتا + PayloadHash؛ آستانهٔ `Certificates:MinAttendancePercent` (پیش‌فرض ۸۰٪ Present+Excused)؛ صدور Staff؛ PDF Quest؛ eligibility روی گزارش حضور؛ Audit `CertificateIssue`.
- **Done criteria:** PDF + serial.
- **Out of scope:** Completion (P087)، verify page (P088)، i18n، باطل‌سازی Director UI گسترده، occurrence binding.
- **شواهد:** `AttendanceCertificateTests` (**3**)؛ migration `AttendanceCertificate`؛ UI در attendance-report؛ suite **306 Passed**.

**پرامپت:**
```
فاز: P086
هدف: Certificate Attendance بر اساس درصد حضور
Scope: entity + eligibility + issue + PDF/serial؛ بدون Completion/verify.
Done criteria: PDF + serial.
Out of scope: P087+.
Build loop: builds تا سبز.
```

---

### P087 — Certificate Completion با شروط نمره+حضور
- **Status کد:** Done
- **Pri:** P1 · **Dep:** P086 + P042
- **Scope:** صدور مشروط Completion: Enrollment=`Completed` + حضور ≥ `MinAttendancePercent` + نمره نهایی ≥ `MinFinalPercent`؛ serial `CMP-…`؛ PDF؛ eligibility روی gradebook؛ Audit.
- **Done criteria:** صدور مشروط.
- **Out of scope:** verify page (P088)، Achievement، i18n، باطل‌سازی UI، occurrence binding.
- **شواهد:** `CompletionCertificateTests` (**3**)؛ migration `CompletionCertificate`؛ UI gradebook؛ suite **309 Passed**.

**پرامپت:**
```
فاز: P087
هدف: Certificate Completion با شروط نمره+حضور
Scope: issue مشروط + PDF/serial؛ بدون verify page.
Done criteria: صدور مشروط.
Out of scope: P088+.
Build loop: builds تا سبز.
```

---

### P088 — صفحهٔ تایید عمومی certificate با کد
- **Status کد:** Done
- **Pri:** P1 · **Dep:** P087
- **Scope:** `GET /api/Certificates/verify?serial=` (AllowAnonymous، فیلدهای محدود)؛ hash اختیاری؛ صفحهٔ عمومی `/verify`؛ لینک Nav/Home.
- **Done criteria:** verify page.
- **Out of scope:** i18n (P089)، باطل‌سازی، PDF عمومی بدون auth، rate limit (P093)، occurrence binding.
- **شواهد:** `CertificateVerifyTests` (**2**)؛ FE `/verify`؛ suite **311 Passed**.

**پرامپت:**
```
فاز: P088
هدف: صفحهٔ تایید عمومی certificate با کد
Scope: API عمومی محدود + /verify؛ بدون i18n.
Done criteria: verify page.
Out of scope: P089+.
Build loop: builds تا سبز.
```

---

### P089 — i18n کامل FA/EN برای سطوح اصلی UI
- **Status کد:** Done
- **Pri:** P1 · **Dep:** P010
- **Scope:** دیکشنری FA/EN؛ `I18nProvider` + cookie/localStorage پایدار؛ `LanguageSwitcher`؛ ترجمهٔ سطوح اصلی (Nav، Home، Login، Public shells، Dashboard sidebar، Verify).
- **Done criteria:** سوییچ زبان پایدار.
- **Out of scope:** تاریخ شمسی (P090)، ترجمهٔ عمیق همهٔ صفحات داشبورد، Parent portal، Jalali، occurrence binding.
- **شواهد:** `I18nLocaleTests` (**1**)؛ `npm run smoke:i18n`؛ FE build؛ suite **312 Passed**.

**پرامپت:**
```
فاز: P089
هدف: i18n کامل FA/EN برای سطوح اصلی UI
Scope: سوییچ پایدار + پوسته‌های اصلی؛ بدون شمسی.
Done criteria: سوییچ زبان پایدار.
Out of scope: P090+.
Build loop: builds تا سبز.
```

---

### P090 — تاریخ شمسی در UI عملیاتی Staff
- **Status کد:** Done
- **Pri:** P1 · **Dep:** P089
- **Scope:** `formatJalaliDate` با `fa-IR-u-ca-persian`؛ نمایش شمسی ترم (لیست + پیش‌نمایش فرم)؛ فاکتور Staff (بدهکاران، ثبت‌نام/صدور)؛ بازهٔ گزارش درآمد ترم.
- **Done criteria:** ترم/فاکتور شمسی.
- **Out of scope:** Jalali date-picker کامل، تغییر API به شمسی، تقویم occurrence کل سیستم، Parent portal (P091)، student invoices فقط‌خواندنی.
- **شواهد:** `JalaliDateTests` (**1**)؛ `npm run smoke:jalali`؛ FE build؛ suite **313 Passed**.

**پرامپت:**
```
فاز: P090
هدف: تاریخ شمسی در UI عملیاتی Staff
Scope: ترم/فاکتور شمسی؛ بدون picker سنگین.
Done criteria: ترم/فاکتور شمسی.
Out of scope: P091+.
Build loop: builds تا سبز.
```

---

### P092 — Backup/restore تمرین‌شده + runbook
- **Status کد:** Done
- **Pri:** P1 · **Dep:** P068
- **Scope:** `pg_dump -Fc` / `pg_restore` از Docker؛ runbook `BACKUP.md`؛ اسکریپت backup/restore/drill؛ تست marker→dump→mutate→restore.
- **Done criteria:** restore تست‌شده.
- **Out of scope:** Parent portal (P091)، rate limit (P093)، PITR/S3، UI بکاپ، soft-delete UX.
- **شواهد:** `BackupRestoreTests` (**4**) شامل pg_restore drill با `P092_BACKUP_RESTORE_OK`؛ suite **317 Passed**.

**پرامپت:**
```
فاز: P092
هدف: Backup/restore تمرین‌شده + runbook
Scope: dump/restore Postgres + drill؛ بدون PITR.
Done criteria: restore تست‌شده.
Out of scope: P091 / P093+.
Build loop: builds تا سبز.
```

---

### P093 — Rate limit auth/chat/upload در edge/API
- **Status کد:** Done
- **Pri:** P1 · **Dep:** P077
- **Scope:** ASP.NET `429` روی login/register/refresh و submission upload؛ nginx zoneهای `identity`/`upload`؛ chat همچنان P077 (۵/۱۰s، بدون `limit_req` روی `/hubs/`).
- **Done criteria:** abuse تست.
- **Out of scope:** Parent portal (P091)، a11y (P094)، WAF/CAPTCHA، rate limit سراسری همهٔ API.
- **شواهد:** `RateLimitTests` (**4**)؛ suite **321 Passed**.

**پرامپت:**
```
فاز: P093
هدف: Rate limit auth/chat/upload در edge/API
Scope: 429 روی auth/upload + nginx؛ chat = P077.
Done criteria: abuse تست.
Out of scope: P091 / P094+.
Build loop: builds تا سبز.
```

---

### P094 — Accessibility پایه (keyboard, labels, contrast)
- **Status کد:** Done
- **Pri:** P1 · **Dep:** P089
- **Scope:** Skip link؛ `:focus-visible`؛ label روی ورود/verify؛ aria روی nav/sidebar/اعلان؛ کنتراست جفت‌های اصلی ≥4.5؛ چک‌لیست `A11Y.md`.
- **Done criteria:** چک‌لیست a11y.
- **Out of scope:** axe روی همهٔ داشبورد، Parent (P091)، flags (P095)، WCAG AAA، بازنویسی classroom.
- **شواهد:** `A11yTests` (**1**)؛ `npm run smoke:a11y` (`P094_A11Y_OK`)؛ FE build؛ suite **322 Passed**.

**پرامپت:**
```
فاز: P094
هدف: Accessibility پایه (keyboard, labels, contrast)
Scope: پوسته‌های اصلی + چک‌لیست؛ بدون ممیزی همه‌صفحه.
Done criteria: چک‌لیست a11y.
Out of scope: P091 / P095+.
Build loop: builds تا سبز.
```

---

### P095 — Feature flags برای سیاست‌های institute
- **Status کد:** Done
- **Pri:** P2 · **Dep:** P057
- **Scope:** تجمیع فلگ‌های موجود از config (`Billing:*`, `Smtp:Enabled`, `RateLimiting:Enabled`, `Certificates:*`) در `GET /api/Features`؛ صفحهٔ فقط‌خواندنی `/dashboard/features` برای Director/Developer؛ بدون persist در DB و بدون LaunchDarkly.
- **Done criteria:** flags در config.
- **Out of scope:** داشبورد Director (P096)، Parent (P091)، UI Developer جدا (P097)، toggle زمان اجرا، waiting-room سراسری، تغییر رفتار P057.
- **شواهد:** `FeatureFlagTests` + `FeatureFlagOnTests` (**6**)؛ FE build؛ suite **328 Passed**.

**پرامپت:**
```
فاز: P095
هدف: Feature flags برای سیاست‌های institute
Scope: خواندن فلگ‌ها از config + API/UI فقط‌خواندنی Director/Developer.
Done criteria: flags در config.
Out of scope: P091 / P096 / P097 / LaunchDarkly / persist در DB.
Build loop: builds تا سبز.
```

---

### P096 — داشبورد Director: ظرفیت، حضور، وصول، churn ساده
- **Status کد:** Done
- **Pri:** P1 · **Dep:** P063 + P025
- **Scope:** یک صفحه `/dashboard/director` + `GET /api/DirectorDashboard?termId=`؛ پرشدن صندلی Active؛ حضور Present+Excused از رکوردهای ثبت‌شده؛ مانده فاکتور غیر Draft/Void؛ churn = Dropped/(Active+Dropped). کلاس در خطر: پر≥۹۰٪ یا حضور<۷۰٪ یا ماندهٔ معوقه.
- **Done criteria:** یک صفحه.
- **Out of scope:** Parent (P091)، جداسازی Developer (P097)، پیش‌بینی churn، کیفیت معلم، بازنویسی گزارش درآمد P063.
- **شواهد:** `DirectorDashboardTests` (**5**)؛ FE build؛ suite **333 Passed**.

**پرامپت:**
```
فاز: P096
هدف: داشبورد Director: ظرفیت، حضور، وصول، churn ساده
Scope: یک صفحه + API تجمیعی ترم؛ بدون پیش‌بینی و بدون گزارش معلم.
Done criteria: یک صفحه.
Out of scope: P091 / P097 / P079 / SFU.
Build loop: builds تا سبز.
```

---

### P097 — پاکسازی نقش Developer از UI آموزشی؛ ابزار جدا
- **Status کد:** Done
- **Pri:** P1 · **Dep:** P085
- **Scope:** `hasStaffAccess`/`hasDirectorAccess` دیگر Developer نیستند؛ سایدبار Developer فقط ابزار (فلگ، کیفیت جلسه)؛ `GET /api/Features` و `quality-samples` فقط Developer؛ داشبورد/حسابرسی/درآمد ترم فقط Director. Staff CRUD API برای break-glass باقی است و در nav نیست.
- **Done criteria:** جداسازی سطح دسترسی.
- **Out of scope:** Parent (P091)، پایلوت (P098)، حذف Developer از همهٔ Staff API، تغییر AdminRoles دامنه.
- **شواهد:** `DeveloperAccessTests` (**1**)؛ `DeveloperUiTests` (**1**)؛ `smoke:developer`؛ FE build؛ suite **336 Passed**.

**پرامپت:**
```
فاز: P097
هدف: پاکسازی نقش Developer از UI آموزشی؛ ابزار جدا
Scope: UI آموزشی بدون Developer + API گزارش Director جدا از ابزار سیستم.
Done criteria: جداسازی سطح دسترسی.
Out of scope: P091 / P098 / P079 / strip همهٔ Staff API.
Build loop: builds تا سبز.
```

---

### P098 — پایلوت ۳ کلاس واقعی end-to-end (۹ قدم PRODUCT)
- **Status کد:** Done (automated proxy)
- **Pri:** P0 · **Dep:** P084 + P068 + P052
- **Scope:** گزارش پایلوت `PILOT_P098.md` + `PilotP098Tests` برای ۳ کلاس روی مسیر ۹ قدمی PRODUCT §8 در TestServer؛ Join = hub `JoinRoom` (نه AV میدانی)؛ گواهی Attendance + داشبورد Director.
- **Done criteria:** گزارش پایلوت.
- **Out of scope:** Gate F / ادعای عمومی (P100)، bugfix freeze (P099)، Parent (P091)، P079، SFU، تیک چک‌لیست ROADMAP Gate F.
- **شواهد:** `PilotP098Tests` (**2**)؛ `scripts/pilot-p098-verify.ps1`؛ suite **338 Passed**. جدول میدانی ۳ کلاس زنده در `PILOT_P098.md` عمداً ☐.

**پرامپت:**
```
فاز: P098
هدف: پایلوت ۳ کلاس واقعی end-to-end (۹ قدم PRODUCT)
Scope: گزارش پایلوت + پروکسی automated سه کلاس؛ Join hub نه AV NAT.
Done criteria: گزارش پایلوت.
Out of scope: P099 / P100 / P091 / P079 / SFU.
Build loop: builds تا سبز.
```

---

### P099 — رفع Sev-1/Sev-2 پایلوت + فریز فیچر
- **Status کد:** Done (automated freeze)
- **Pri:** P0 · **Dep:** P098
- **Scope:** موجودی Sev مسیر ۹ قدمی؛ فیکس Sev-2 ایجاد کاربر Staff بدون رمز + حذف `sampleUsers`؛ فریز فیچر تا P100. Sev-1 کد = هیچ.
- **Done criteria:** فقط bugfix.
- **Out of scope:** Gate F (P100)، Parent (P091)، بستن P079، SFU، تیک ROADMAP Gate F، فیچر جدید.
- **شواهد:** `FreezeP099Tests` (**3**)؛ `smoke:freeze`؛ `PilotP098Tests` رگرسیون؛ FE build؛ suite **341 Passed**.

**پرامپت:**
```
فاز: P099
هدف: رفع Sev-1/Sev-2 پایلوت + فریز فیچر
Scope: موجودی Sev + فیکس ایجاد کاربر Staff؛ بدون فیچر جدید.
Done criteria: فقط bugfix.
Out of scope: P100 / P091 / P079 / SFU.
Build loop: builds تا سبز.
```

---

### P100 — Gate F / Public Ready (چک‌لیست؛ ادعای عمومی withheld)
- **Status کد:** Done (checklist) — **public claim withheld**
- **Pri:** P0 · **Dep:** P099
- **Scope:** `GATE_F.md` برای معیارهای ROADMAP §8 (۹ قدم / Audit / Certificate / Backup / Sev-1)؛ شواهد کد سبز؛ جدول میدانی و تیک ROADMAP §8 عمداً باز؛ توکن `P100_PUBLIC_CLAIM_WITHHELD`.
- **Done criteria:** چک‌لیست ۹ قدمی سبز (کد).
- **Out of scope:** ادعای بازاریابی «سایت کامل»، تیک ROADMAP Gate F، Parent (P091)، بستن P079، SFU، فیچر جدید.
- **شواهد:** `GateFTests` (**3**)؛ `scripts/gate-f-verify.ps1`؛ suite **344 Passed**.

**پرامپت:**
```
فاز: P100
هدف: Gate F / Public Ready
Scope: چک‌لیست Gate F؛ اگر ۳ کلاس زنده تیک نشده ادعای عمومی نکن.
Done criteria: چک‌لیست ۹ قدمی سبز.
Out of scope: P091 / P079 / SFU / تیک دروغین ROADMAP.
Build loop: builds تا سبز.
```

---

## 6) بعد از P050 (یادآوری کوتاه)

- **P051–P052:** due-soon + Gate C — **Done**  
- **P053:** FeePlan — **Done**  
- **P054:** Invoice + LineItems — **Done**  
- **P055:** PaymentRecord دستی — **Done**  
- **P056:** وضعیت Invoice / Overdue job — **Done**  
- **P057:** Activate-on-Pay — **Done**  
- **P058:** UI بدهکاران Staff — **Done**  
- **P059:** Receipt PDF — **Done**  
- **P060:** Invoice PDF — **Done**  
- **P061:** تخفیف خطی روی Invoice با Audit — **Done**  
- **P062:** Credit note / void امن — **Done**  
- **P063:** گزارش درآمد ترم (Director) — **Done**  
- **P064:** درگاه sandbox محلی (اختیاری) — **Done**  
- **P065:** مشاهدهٔ فاکتور دانش‌آموز — **Done**  
- **P066:** یادآوری بدهی (in-app/email) — **Done**  
- **P067:** تست دامنه مالی INV-40..42 — **Done**  
- **P068:** Gate D وصول دستی ترم پایلوت — **Done**  
- **P069:** TURN docker/prod + مستند — **Done**  
- **P070:** ICE restart / reconnect UX — **Done**  
- **P071:** Teacher mute-all / mute one — **Done**  
- **P072:** Teacher kick + LockJoin — **Done**  
- **P073:** Raise hand + Teacher acknowledge — **Done**  
- **P074:** Waiting room ساده — **Done**  
- **P075:** Whiteboard sync پایدار + clear teacher — **Done**  
- **P076:** Media share معلم از Library با state — **Done**  
- **P077:** Chat moderation + rate limit — **Done**  
- **P078:** Session quality telemetry — **Done**
- **P080:** Breakout rooms v1 — **Done**
- **P081:** Recording metadata — **Done**
- **P082:** ظرفیت اتاق UI — **Done**
- **P083:** ۲۰ جلسهٔ داخلی + چک‌لیست شبکه — **Done** (`FIELD_P083.md`)
- **P084:** Gate E — **Done** (`GATE_E.md`)
- **P085:** AuditLog — **Done**
- **P086:** Certificate Attendance — **Done**
- **P087:** Certificate Completion — **Done**
- **P088:** verify page — **Done**
- **P089:** i18n FA/EN — **Done**
- **P090:** تاریخ شمسی Staff — **Done**
- **P092:** Backup/restore — **Done**
- **P093:** Rate limit auth/chat/upload — **Done**
- **P094:** Accessibility پایه — **Done**
- **P095:** Feature flags — **Done**
- **P096:** داشبورد Director — **Done**
- **P097:** جداسازی Developer از UI آموزشی — **Done**
- **P098:** پایلوت ۳ کلاس (گزارش automated) — **Done**
- **P099:** فریز فیچر + Sev پایلوت — **Done**
- **P100:** Gate F چک‌لیست — **Done** (`P100_PUBLIC_CLAIM_WITHHELD`)
- **P079:** occurrence binding — **Done**
- **P091:** Parent portal (P2) ← بعدی اختیاری
- **ops:** امضای میدانی ۳ کلاس + تیک ROADMAP Gate F ← شرط ادعای عمومی

- تا Gate F: SFU/AI/marketplace/native همچنان ممنوع

---

## 7) چک‌لیست واقعیت (نه آرزو)

- [x] تصمیم AV-first لاغر در سند قفل شد  
- [x] گزینه mesh+TURN در سند قفل شد (**کد TURN Done؛ NAT میدانی باز**)  
- [x] سیاست‌های R06 در سند قفل شد (**Staff AV منع شد؛ rejoin کامل نیست**)  
- [x] صف W0 در **کد** اجرا شد (P002–P011 + P009b)  
- [x] حلقه build برای فازهای W0 + P013–P018 + P021–P030 + P019  
- [x] P001 اسناد + لینک README  
- [x] P005 Join امن  
- [x] P013–P018 Term + کاتالوگ + CEFR + Enrollment + Staff UI  
- [x] P021 Occurrence generator  
- [x] P022 تقویم UI + Join روز  
- [x] P023 AttendanceRecord دستی  
- [x] P024 Attendance auto-assist + تأیید معلم  
- [x] P025 گزارش حضور Staff + CSV  
- [x] P026 تداخل زمانی معلم در Schedules  
- [x] P027 PlacementTest MCQ + RecommendedLevel  
- [x] P028 Staff placement → پیشنهاد کلاس  
- [x] P029 Announcement سطح کلاس + student home  
- [x] P030 Notification in-app (زنگوله)  
- [x] P019 Waitlist + offer  
- [x] Gate A ops sign-off (2026-08-14)
- [x] Gate B ops sign-off (2026-08-14)
- [x] Gate C ops sign-off (2026-08-14)

---

## 8) خلاصه یک‌خطی

W0–W5 کد تا P100 چک‌لیست Done. **`P100_PUBLIC_CLAIM_WITHHELD`**. بعدی = ops امضای ۳ کلاس زنده — یا `P091` / `P079`.

---

## 9) وضعیت بیلد پایه (ثبت‌شده)

| هدف | فرمان | نتیجه | تاریخ |
|-----|--------|--------|-------|
| Backend | `dotnet test --filter GateFTests` | **3 Passed** | 2026-08-16 (P100) |
| Backend | `dotnet test` (full suite) | **344 Passed** | 2026-08-16 (P100) |
| Docs | `GATE_F.md` | `P100_PUBLIC_CLAIM_WITHHELD` | 2026-08-16 (P100) |
| Backend | `dotnet test --filter FreezeP099Tests` | **3 Passed** | 2026-08-16 (P099) |
| Backend | `dotnet test` (full suite) | **341 Passed** | 2026-08-16 (P099) |
| Frontend | `npm run smoke:freeze` | **P099_FREEZE_UI_OK** | 2026-08-16 (P099) |
| Frontend | `npm run build` | **Succeeded** (users password, no sampleUsers) | 2026-08-16 (P099) |
| Docs | `FREEZE_P099.md` | فریز + موجودی Sev | 2026-08-16 (P099) |
| Backend | `dotnet test --filter PilotP098Tests` | **2 Passed** (3 کلاس × ۹ قدم) | 2026-08-16 (P098) |
| Backend | `dotnet test` (full suite) | **338 Passed** | 2026-08-16 (P098) |
| Docs | `PILOT_P098.md` | گزارش پایلوت + جدول میدانی ☐ | 2026-08-16 (P098) |
| Backend | `dotnet test --filter DeveloperAccessTests` | **1 Passed** | 2026-08-16 (P097) |
| Backend | `dotnet test --filter DeveloperUiTests` | **1 Passed** | 2026-08-16 (P097) |
| Backend | `dotnet test` (full suite) | **336 Passed** | 2026-08-16 (P097) |
| Frontend | `npm run smoke:developer` | **P097_DEVELOPER_UI_OK** | 2026-08-16 (P097) |
| Frontend | `npm run build` | **Succeeded** (Developer tools nav) | 2026-08-16 (P097) |
| Backend | `dotnet test --filter DirectorDashboardTests` | **5 Passed** | 2026-08-16 (P096) |
| Backend | `dotnet test` (full suite) | **333 Passed** | 2026-08-16 (P096) |
| Frontend | `npm run build` | **Succeeded** (`/dashboard/director`) | 2026-08-16 (P096) |
| Backend | `dotnet test --filter FeatureFlag` | **6 Passed** | 2026-08-16 (P095) |
| Backend | `dotnet test` (full suite) | **328 Passed** | 2026-08-16 (P095) |
| Frontend | `npm run build` | **Succeeded** (`/dashboard/features`) | 2026-08-16 (P095) |
| Backend | `dotnet test --filter A11yTests` | **1 Passed** | 2026-08-16 (P094) |
| Backend | `dotnet test` (full suite) | **322 Passed** | 2026-08-16 (P094) |
| Frontend | `npm run smoke:a11y` | **P094_A11Y_OK** | 2026-08-16 (P094) |
| Frontend | `npm run build` | **Succeeded** (skip link / focus / labels) | 2026-08-16 (P094) |
| Backend | `dotnet test` (full suite) | **321 Passed** | 2026-08-16 (P093) |
| Backend | `dotnet test` (full suite) | **317 Passed** | 2026-08-16 (P092) |
| Backend | `dotnet test --filter JalaliDateTests` | **1 Passed** | 2026-08-15 (P090) |
| Backend | `dotnet test` (full suite) | **313 Passed** | 2026-08-15 (P090) |
| Frontend | `npm run smoke:jalali` | **P090_JALALI_DATE_OK** | 2026-08-15 (P090) |
| Frontend | `npm run build` | **Succeeded** (Jalali Staff UI) | 2026-08-15 (P090) |
| Backend | `dotnet test --filter I18nLocaleTests` | **1 Passed** | 2026-08-15 (P089) |
| Backend | `dotnet test` (full suite) | **312 Passed** | 2026-08-15 (P089) |
| Frontend | `npm run smoke:i18n` | **P089_I18N_LOCALE_OK** | 2026-08-15 (P089) |
| Frontend | `npm run build` | **Succeeded** (i18n shells) | 2026-08-15 (P089) |
| Backend | `dotnet test --filter CertificateVerifyTests` | **2 Passed** | 2026-08-15 (P088) |
| Backend | `dotnet test` (full suite) | **311 Passed** | 2026-08-15 (P088) |
| Frontend | `npm run build` | **Succeeded** (`/verify`) | 2026-08-15 (P088) |
| Backend | `dotnet test --filter CompletionCertificateTests` | **3 Passed** | 2026-08-15 (P087) |
| Backend | `dotnet test` (full suite) | **309 Passed** | 2026-08-15 (P087) |
| Frontend | `npm run build` | **Succeeded** (completion cert UI) | 2026-08-15 (P087) |
| Backend | `dotnet test --filter AttendanceCertificateTests` | **3 Passed** | 2026-08-15 (P086) |
| Backend | `dotnet test` (full suite) | **306 Passed** | 2026-08-15 (P086) |
| Frontend | `npm run build` | **Succeeded** (attendance cert UI) | 2026-08-15 (P086) |
| Backend | `dotnet test --filter AuditLogTests` | **2 Passed** | 2026-08-15 (P085) |
| Backend | `dotnet test` (full suite) | **303 Passed** | 2026-08-15 (P085) |
| Frontend | `npm run build` | **Succeeded** (`/dashboard/audit`) | 2026-08-15 (P085) |
| Backend | `dotnet test --filter GateEIntegrationTests` | **3 Passed** | 2026-08-15 (P084) |
| Backend | `dotnet test` (full suite) | **301 Passed** | 2026-08-15 (P084) |
| Docs | `GATE_E.md` | Gate E امضا + تصمیم mesh | 2026-08-15 (P084) |
| Backend | `dotnet test --filter FieldSessionJoinTests` | **1 Passed** (20/20 Join) | 2026-08-15 (P083) |
| Backend | `dotnet test` (full suite) | **298 Passed** | 2026-08-15 (P083) |
| Docs | `FIELD_P083.md` | گزارش Join + چک‌لیست شبکه | 2026-08-15 (P083) |
| Frontend | `node scripts/room-capacity-ui-smoke.mjs` | **P082_ROOM_CAPACITY_UI_OK** | 2026-08-15 (P082) |
| Backend | `dotnet test --filter RoomCapacityUiTests` | **4 Passed** | 2026-08-15 (P082) |
| Backend | `dotnet test` (full suite) | **297 Passed** | 2026-08-15 (P082) |
| Frontend | `npm run build` | **Succeeded** (occupancy UI) | 2026-08-15 (P082) |
| Backend | `dotnet test --filter RecordingMetadataTests` | **4 Passed** | 2026-08-15 (P081) |
| Backend | `dotnet test` (full suite) | **293 Passed** | 2026-08-15 (P081) |
| Frontend | `npm run build` | **Succeeded** (recording controls) | 2026-08-15 (P081) |
| Backend | `dotnet test --filter BreakoutRoomsTests` | **3 Passed** | 2026-08-15 (P080) |
| Backend | `dotnet test` (full suite) | **289 Passed** | 2026-08-15 (P080) |
| Frontend | `npm run build` | **Succeeded** (breakout controls + syncPeers) | 2026-08-15 (P080) |
| Backend | `dotnet test --filter SessionQualityTests` | **3 Passed** | 2026-08-15 (P078) |
| Backend | `dotnet test` (full suite) | **283 Passed** | 2026-08-15 (P078) |
| Frontend | `node scripts/session-quality-stats-smoke.mjs` | **P078_SESSION_QUALITY_STATS_OK** | 2026-08-15 (P078) |
| Frontend | `npm run build` | **Succeeded** (`/dashboard/session-quality`) | 2026-08-15 (P078) |
| Backend | `dotnet test --filter ChatModerationTests` | **2 Passed** | 2026-08-15 (P077) |
| Backend | `dotnet test` (full suite) | **280 Passed** | 2026-08-15 (P077) |
| Frontend | `npm run build` | **Succeeded** (chat hide/delete + rate limit UX) | 2026-08-15 (P077) |
| Backend | `dotnet test --filter LibraryShareTests` | **3 Passed** | 2026-08-15 (P076) |
| Backend | `dotnet test` (full suite) | **278 Passed** | 2026-08-15 (P076) |
| Frontend | `npm run build` | **Succeeded** (library share state) | 2026-08-15 (P076) |
| Backend | `dotnet test --filter WhiteboardSyncTests` | **3 Passed** | 2026-08-15 (P075) |
| Backend | `dotnet test` (full suite) | **275 Passed** | 2026-08-15 (P075) |
| Frontend | `npm run build` | **Succeeded** (whiteboard queue + clear) | 2026-08-15 (P075) |
| Backend | `dotnet test --filter WaitingRoomTests` | **3 Passed** | 2026-08-15 (P074) |
| Backend | `dotnet test` (full suite) | **272 Passed** | 2026-08-15 (P074) |
| Frontend | `npm run build` | **Succeeded** (waiting room UI) | 2026-08-15 (P074) |
| Backend | `dotnet test --filter RaiseHandTests` | **3 Passed** | 2026-08-15 (P073) |
| Backend | `dotnet test` (full suite) | **269 Passed** | 2026-08-15 (P073) |
| Frontend | `npm run build` | **Succeeded** (raise hand UI) | 2026-08-15 (P073) |
| Backend | `dotnet test --filter KickLockTests` | **3 Passed** | 2026-08-15 (P072) |
| Backend | `dotnet test` (full suite) | **266 Passed** | 2026-08-15 (P072) |
| Frontend | `npm run build` | **Succeeded** (kick + LockJoin UI) | 2026-08-15 (P072) |
| Backend | `dotnet test --filter MuteControlTests` | **4 Passed** | 2026-08-15 (P071) |
| Backend | `dotnet test` (full suite) | **263 Passed** | 2026-08-15 (P071) |
| Frontend | `npm run build` | **Succeeded** (mute-one tiles) | 2026-08-15 (P071) |
| Frontend | `node scripts/ice-restart-policy-smoke.mjs` | **P070_ICE_RESTART_POLICY_OK** | 2026-08-15 (P070) |
| Frontend | `npm run build` | **Succeeded** (ICE reconnect UX) | 2026-08-15 (P070) |
| Backend | `dotnet test --filter TurnConfigTests` | **3 Passed** | 2026-08-15 (P069) |
| Backend | `dotnet test` (full suite) | **259 Passed** | 2026-08-15 (P069) |
| Docs | `TURN.md` + `deploy/coturn` | **Added** | 2026-08-15 (P069) |
| Backend | `dotnet test --filter GateDIntegrationTests` | **1 Passed** | 2026-08-15 (P068) |
| Backend | `dotnet test` (full suite) | **256 Passed** | 2026-08-15 (P068) |
| Docs | `GATE_D.md` + `gate-ops-verify.ps1` | **Signed** (automated) | 2026-08-15 (P068) |
| Backend | `dotnet test --filter MoneyInvariantTests` | **5 Passed** | 2026-08-15 (P067) |
| Backend | `dotnet test` (full suite) | **255 Passed** | 2026-08-15 (P067) |
| Backend | `dotnet test --filter InvoiceDebtReminderTests` | **2 Passed** | 2026-08-15 (P066) |
| Backend | `dotnet test` (full suite) | **250 Passed** | 2026-08-15 (P066) |
| Frontend | `npm run build` | **Succeeded** (bell → invoices) | 2026-08-15 (P066) |
| Backend | `dotnet test --filter StudentInvoiceTests` | **3 Passed** | 2026-08-15 (P065) |
| Backend | `dotnet test` (full suite) | **248 Passed** | 2026-08-15 (P065) |
| Frontend | `npm run build` | **Succeeded** (`/dashboard/invoices`) | 2026-08-15 (P065) |
| Backend | `dotnet test --filter OnlineGateway` | **4 Passed** | 2026-08-15 (P064) |
| Backend | `dotnet test` (full suite) | **245 Passed** | 2026-08-15 (P064) |
| Frontend | `npm run build` | **Succeeded** (`/dashboard/payments/sandbox`) | 2026-08-15 (P064) |
| Backend | `dotnet test --filter TermRevenueTests` | **4 Passed** | 2026-08-15 (P063) |
| Backend | `dotnet test` (full suite) | **241 Passed** | 2026-08-15 (P063) |
| Frontend | `npm run build` | **Succeeded** (`/dashboard/revenue`) | 2026-08-15 (P063) |
| Backend | `dotnet test --filter "InvoiceVoidTests|InvoiceDomainTests"` | **21 Passed** | 2026-08-15 (P062) |
| Backend | `dotnet test` (full suite) | **237 Passed** | 2026-08-15 (P062) |
| Frontend | `npm run build` | **Succeeded** (ابطال فاکتور در enrollments) | 2026-08-15 (P062) |
| Backend | `dotnet test --filter "InvoiceDiscountTests|InvoiceDomainTests"` | **18 Passed** | 2026-08-15 (P061) |
| Backend | `dotnet test` (full suite) | **230 Passed** | 2026-08-15 (P061) |
| Frontend | `npm run build` | **Succeeded** (ثبت تخفیف در enrollments) | 2026-08-15 (P061) |
| Backend | `dotnet test --filter InvoicePdfTests` | **2 Passed** | 2026-08-14 (P060) |
| Backend | `dotnet test` (full suite) | **222 Passed** | 2026-08-14 (P060) |
| Frontend | `npm run build` | **Succeeded** (دانلود فاکتور در enrollments/بدهکاران) | 2026-08-14 (P060) |
| Backend | `dotnet test --filter ReceiptPdfTests` | **2 Passed** | 2026-08-14 (P059) |
| Backend | `dotnet test` (full suite) | **220 Passed** | 2026-08-14 (P059) |
| Frontend | `npm run build` | **Succeeded** (دانلود رسید در enrollments) | 2026-08-14 (P059) |
| Backend | `dotnet test --filter DebtorTests` | **3 Passed** | 2026-08-14 (P058) |
| Backend | `dotnet test` (full suite) | **218 Passed** | 2026-08-14 (P058) |
| Frontend | `npm run build` | **Succeeded** (`/dashboard/debtors`) | 2026-08-14 (P058) |
| Backend | `dotnet test --filter ActivateOnPay` | **3 Passed** | 2026-08-14 (P057) |
| Backend | `dotnet test` (full suite) | **215 Passed** | 2026-08-14 (P057) |
| Frontend | `npm run build` | **Succeeded** (PendingPayment تا پرداخت در enrollments) | 2026-08-14 (P057) |
| Backend | `dotnet test --filter "InvoiceDomainTests|InvoiceOverdueTests|InvoiceTests|PaymentTests"` | **21 Passed** | 2026-08-14 (P056) |
| Backend | `dotnet test` (full suite) | **212 Passed** | 2026-08-14 (P056) |
| Frontend | `npm run build` | **Succeeded** (ثبت رسید روی Overdue) | 2026-08-14 (P056) |
| Backend | `dotnet test --filter "InvoiceDomainTests|InvoiceTests|PaymentTests"` | **15 Passed** | 2026-08-14 (P055) |
| Backend | `dotnet test` (full suite) | **206 Passed** | 2026-08-14 (P055) |
| Frontend | `npm run build` | **Succeeded** (ثبت رسید در enrollments) | 2026-08-14 (P055) |
| Backend | `dotnet test --filter Invoice` | **8 Passed** | 2026-08-14 (P054) |
| Backend | `dotnet test` (full suite) | **199 Passed** | 2026-08-14 (P054) |
| Frontend | `npm run build` | **Succeeded** (صدور فاکتور در enrollments) | 2026-08-14 (P054) |
| Backend | `dotnet test --filter FeePlan` | **10 Passed** | 2026-08-14 (P053) |
| Backend | `dotnet test` (full suite) | **191 Passed** | 2026-08-14 (P053) |
| Frontend | `npm run build` | **Succeeded** (`/dashboard/fees`) | 2026-08-14 (P053) |
| Backend | `dotnet test --filter GateCIntegrationTests` | **1 Passed** | 2026-08-14 (P052) |
| Backend | `dotnet test` (full suite) | **181 Passed** | 2026-08-14 (P052) |
| Frontend | `npm run build` | **Succeeded** (بدون UI جدید) | 2026-08-14 (P052) |
| Backend | `dotnet test --filter AssignmentDueSoonTests` | **2 Passed** | 2026-08-14 (P051) |
| Backend | `dotnet test` (full suite) | **180 Passed** | 2026-08-14 (P051) |
| Frontend | `npm run build` | **Succeeded** (bell → homework) | 2026-08-14 (P051) |
| Backend | `dotnet test --filter HomeworkInboxTests` | **2 Passed** | 2026-08-14 (P050) |
| Backend | `dotnet test` (full suite) | **178 Passed** | 2026-08-14 (P050) |
| Frontend | `npm run build` | **Succeeded** (`/dashboard/homework`) | 2026-08-14 (P050) |
| Backend | `dotnet test --filter "ExternalLinkTests|ModuleContentTests"` | **7 Passed** | 2026-08-14 (P049) |
| Backend | `dotnet test` (full suite) | **176 Passed** | 2026-08-14 (P049) |
| Frontend | `npm run build` | **Succeeded** (module external link UI) | 2026-08-14 (P049) |
| Backend | `dotnet test --filter ContentAclTests` | **3 Passed** | 2026-08-14 (P048) |
| Backend | `dotnet test` (full suite) | **173 Passed** | 2026-08-14 (P048) |
| Frontend | `npm run build` | **Succeeded** (no FE ACL change) | 2026-08-14 (P048) |
| Backend | `dotnet test --filter "GrammarAuthoring|ModuleContentTests"` | **7 Passed** | 2026-08-14 (P047) |
| Backend | `dotnet test` (full suite) | **170 Passed** | 2026-08-14 (P047) |
| Frontend | `npm run build` | **Succeeded** (grammar MD preview + publish) | 2026-08-14 (P047) |
| Backend | `dotnet test --filter ProgressSnapshot` | **3 Passed** | 2026-08-14 (P046) |
| Backend | `dotnet test` (full suite) | **167 Passed** | 2026-08-14 (P046) |
| Frontend | `npm run build` | **Succeeded** (student home progress) | 2026-08-14 (P046) |
| Backend | `dotnet test --filter "GradingTests|WritingRubricTests"` | **11 Passed** | 2026-08-14 (P045) |
| Backend | `dotnet test` (full suite) | **164 Passed** | 2026-08-14 (P045) |
| Frontend | `npm run build` | **Succeeded** (writing rubric on text grade UI) | 2026-08-14 (P045) |
| Backend | `dotnet test --filter Gradebook` | **20 Passed** | 2026-08-14 (P044) |
| Backend | `dotnet test` (full suite) | **160 Passed** | 2026-08-14 (P044) |
| Frontend | `npm run build` | **Succeeded** (Staff gradebook CSV) | 2026-08-14 (P044) |
| Backend | `dotnet test --filter Gradebook` | **17 Passed** | 2026-08-14 (P043) |
| Backend | `dotnet test` (full suite) | **157 Passed** | 2026-08-14 (P043) |
| Frontend | `npm run build` | **Succeeded** (class gradebook weights form) | 2026-08-14 (P043) |
| Backend | `dotnet test --filter Gradebook` | **10 Passed** | 2026-08-14 (P042) |
| Backend | `dotnet test` (full suite) | **150 Passed** | 2026-08-14 (P042) |
| Frontend | `npm run build` | **Succeeded** (class gradebook UI) | 2026-08-14 (P042) |
| Backend | `dotnet test --filter QuestionBank` | **6 Passed** | 2026-08-14 (P041) |
| Backend | `dotnet test` (full suite) | **140 Passed** | 2026-08-14 (P041) |
| Frontend | `npm run build` | **Succeeded** (question-bank UI) | 2026-08-14 (P041) |
| Backend | `dotnet test --filter Quiz` | **11 Passed** | 2026-08-14 (P040) |
| Backend | `dotnet test` (full suite) | **134 Passed** | 2026-08-14 (P040) |
| Frontend | `npm run build` | **Succeeded** (class quizzes UI) | 2026-08-14 (P040) |
| Backend | `dotnet test --filter SubmissionFile` | **7 Passed** | 2026-08-14 (P039) |
| Backend | `dotnet test` (full suite) | **123 Passed** | 2026-08-14 (P039) |
| Frontend | `npm run build` | **Succeeded** (file accept/size hint) | 2026-08-14 (P039) |
| Backend | `dotnet test --filter LateSubmissionTests` | **4 Passed** | 2026-08-14 (P038) |
| Backend | `dotnet test` (full suite) | **116 Passed** | 2026-08-14 (P038) |
| Frontend | `npm run build` | **Succeeded** (late submit UX) | 2026-08-14 (P038) |
| Backend | `dotnet test --filter GradingTests` | **7 Passed** | 2026-08-14 (P037) |
| Backend | `dotnet test` (full suite) | **112 Passed** | 2026-08-14 (P037) |
| Frontend | `npm run build` | **Succeeded** (grading queue UI) | 2026-08-14 (P037) |
| Backend | `dotnet test --filter SubmissionTests` | **7 Passed** | 2026-08-14 (P036) |
| Backend | `dotnet test` (full suite) | **105 Passed** | 2026-08-14 (P036) |
| Frontend | `npm run build` | **Succeeded** (student submit UI) | 2026-08-14 (P036) |
| Gate ops | `./scripts/gate-ops-verify.ps1` | **OK** (GateA+GateB+98 tests+FE) | 2026-08-14 |
| Backend | `dotnet test --filter GateAOpsTests` | **2 Passed** | 2026-08-14 (P012 ops) |
| Backend | `dotnet test` (full suite) | **98 Passed** | 2026-08-14 (P012 ops) |
| Backend | `dotnet test --filter AssignmentTests` | **5 Passed** | 2026-08-14 (P035) |
| Frontend | `npm run build` | **Succeeded** (assignments UI) | 2026-08-14 (P035) |
| Backend | `dotnet test --filter ModuleContentTests` | **4 Passed** | 2026-08-14 (P034) |
| Backend | `dotnet test` (full suite) | **91 Passed** | 2026-08-14 (P034) |
| Frontend | `npm run build` | **Succeeded** (learn path UI) | 2026-08-14 (P034) |
| Backend | `dotnet test --filter ClassModuleTests` | **4 Passed** | 2026-08-14 (P033) |
| Backend | `dotnet test` (full suite) | **87 Passed** | 2026-08-14 (P033) |
| Frontend | `npm run build` | **Succeeded** (modules UI) | 2026-08-14 (P033) |
| Backend | `dotnet test` (full suite) | **83 Passed** | 2026-08-14 (P032) |
| Backend | `dotnet test --filter GateBIntegrationTests` | **1 Passed** | 2026-08-14 (P032) |
| Frontend | `npm run build` | **Succeeded** | 2026-08-14 (P032) |
| Backend | `dotnet test --filter EmailSessionReminderTests` | **1 Passed** | 2026-08-14 (P031) |
| Backend | `dotnet test --filter EnrollmentTransferTests` | **5 Passed** | 2026-08-14 (P020) |
| Frontend | `npm run build` در `FrontEnd` | **Succeeded** (transfer UI enrollments) | 2026-08-14 (P020) |
| Tests | transfer + audit + waitlist offer | **5 Passed** | 2026-08-14 (P020) |
| Backend | `dotnet test --filter WaitlistTests` | **4 Passed** | 2026-08-14 (P019) |
| Frontend | `npm run build` در `FrontEnd` | **Succeeded** (صف enrollments + student accept) | 2026-08-14 (P019) |
| Tests | waitlist → offer → accept | **4 Passed** | 2026-08-14 (P019) |

**تفسیر درست:** compile سبز ≠ محصول سالم و ≠ ریسک‌ها اصلاح‌شده.  
فقط یعنی می‌توانید فاز بعدی را روی شاخهٔ سالمِ کامپایل شروع کنید.

**قدم بعدی:** ops امضای `PILOT_P098.md` (۳ کلاس واقعی) → تیک ROADMAP §8 Gate F — یا کد **P091** / **P079**. بدون تیک میدانی ادعای عمومی نکن.

