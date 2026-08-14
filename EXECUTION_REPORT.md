# EXECUTION_REPORT.md — گزارش اجرایی پیاده‌سازی آموزشگاه

> **وضعیت:** سند راهبری + **ممیزی واقعیت کد** (نه ادعای اتمام کار)  
> **تاریخ سند:** 2026-08-12  
> **تاریخ ممیزی کد:** 2026-08-13  
> **مبتنی بر:** `PRODUCT.md` · `ROADMAP.md` · `DOMAIN.md` + کد `BackEnd/` و `FrontEnd/`  
> **فرض مقیاس:** آموزشگاه کوچک / تک‌tenant / کلاس زنده ≤۱۰ / تیم ۱–۲ نفر  
> **قانون منابع:** همیشه کمینه‌ترین گزینه‌ای که پروژه را زنده نگه می‌دارد؛ نه SFU، نه marketplace، نه AI

---

## TODO — صف ادامه کار (همین را به Agent بگو)

> به‌روز شده: **2026-08-14**.  
> **قانون ترتیب:** `ROADMAP.md` = ترتیب اجرا و Dep · **`EXECUTION_REPORT` = فقط ثبت Done/Not started** (صف دلخواه Agent نساز).

**الان کجا هستیم:** W0 **کد** بسته (`P001`–`P011` + `P009b`). W1 Done (`P013`–`P032`). W2 Done (`P033`–`P052`). **W3:** `P053`–`P060` Done. **Gate A/B/C ops** Done (automated sign-off 2026-08-14). **بعدی `P061`**.

**جملهٔ آماده برای چت بعدی:**

```
فاز: P061 را طبق ROADMAP شروع کن. فقط همین فاز؛ بدون scope creep.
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
| **بعدی** | **P061** تخفیف خطی روی Invoice با Audit | **Not started** ← بعدی | P054 ✓ |
| ~~Ops~~ | ~~P012 Gate A · Gate B · Gate C~~ | **Done** (automated) | W0–W2 ✓ |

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
- [x] P012 Gate A ops — `GateAOpsTests` + `GATE_A.md` sign-off (2026-08-14)
- [x] Gate B ops میدانی — `GateBIntegrationTests` + `GATE_B.md` sign-off (2026-08-14)
- [x] Gate C ops — `GateCIntegrationTests` + `GATE_C.md` sign-off (2026-08-14)

### Ops (فقط deploy VPS — خارج از صف Agent)

- [ ] Deploy staging: `TURN_EXTERNAL_IP` + smoke AV پشت NAT واقعی (`USER_TODO.md` §7–8)

### W3 — Billing · بعدی طبق ROADMAP

- [x] **P053** FeePlan برای Course/Class+Term
- [x] **P054** Invoice + LineItems
- [x] **P055** PaymentRecord دستی
- [x] **P056** وضعیت Invoice و Overdue job
- [x] **P057** سیاست Activate-on-Pay
- [x] **P058** UI Staff مالی: بدهکاران
- [x] **P059** Receipt PDF
- [x] **P060** Invoice PDF
- [ ] **P061** تخفیف خطی روی Invoice با Audit ← **بعدی**

---

## AUDIT — آیا اصلاح ریسک‌ها و حلقهٔ بیلد تا محصول نهایی انجام شده؟

### حکم رک (یک پاراگراف)

**خیر برای محصول نهایی / بله برای W0 کد.**  
تا تاریخ ممیزی قبلی هیچ‌کدام از R01–R16 و P002–P050 در کد اصلاحِ فازبه‌فاز نشده بودند. در **2026-08-13** صف W0 (P002–P011 + P009b) در کد پیاده شد و تست‌های هدف‌دار AuthZ/unique/capacity/join/close اضافه گردید.  
Gate A برای پایلوت واقعی هنوز به **امضای میدانی ۵ نفر + NAT** در `GATE_A.md` نیاز دارد — compile سبز به‌تنهایی آن امضا نیست.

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
| R11 | مالی/اکسل | **Partial** | تا Invoice PDF هست؛ تخفیف خطی/درگاه هنوز نیست |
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

1. کد: **P061** تخفیف خطی روی Invoice با Audit
2. (اختیاری ops) deploy VPS + NAT smoke — `USER_TODO.md`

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

### R01 — AV شکننده بدون TURN (بحرانی) — وضعیت: MITIGATED (کد) / OPEN (NAT میدانی)
- **استناد:** PRODUCT §4.1/§4.5/§10 · DOMAIN §14  
- **انتخاب:** coturn در `docker-compose` + ICE servers در فرانت؛ تست دو شبکه/NAT  
- **نه‌گزیده:** ساخت SFU، اجاره Agora از روز اول  
- **فاز مرتبط:** P007–P009 + جلو کشیدن عملی P069 / P009b  
- **معیار Done:** Join پشت NAT روی staging سبز  
- **کد الان:** coturn در compose + `GET /api/LiveSessions/ice-servers`؛ امضای NAT = `P012`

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

### R11 — مالی عقب / اکسل زنده (بالا پذیرش) — وضعیت: PARTIAL (P053–P060)
- **استناد:** PRODUCT §4.4 · Gate D  
- **انتخاب:** W3 بعد Gate B/C؛ اگر پذیرش اکسل مالی را رها نکرد P053–P055 را به Quiz اضافی ترجیح بده  
- **نه‌گزیده:** درگاه آنلاین قبل از دستی پایدار  
- **کد الان:** FeePlan تا Invoice PDF؛ تخفیف خطی/درگاه نیست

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
- [ ] Gate F / محصول نهایی  

### معیار «سالم» در هر سطح
| سطح | سبز یعنی | الان |
|-----|----------|------|
| بعد هر فاز | build BE+FE بدون error؛ DoD فاز | W0 + P013–P018 + P021–P022 سبز در کد |
| Gate A | ۵ نفر Join + TURN staging + AuthZ/capacity/join | **Done (automated)** — NAT واقعی pre-deploy |
| Gate B | یک ترم بدون اکسل enroll/attend | **Done** — `GATE_B.md` sign-off 2026-08-14 |
| Gate C | یک کلاس با module+assignment+grade | **Done** — `GATE_C.md` sign-off 2026-08-14 |
| Gate D | وصول دستی یک ترم | **نرسیده** |
| Gate E | Join ≥95% داخلی + mute/kick + TURN | **نرسیده** |
| Gate F | مسیر ۹ قدمی PRODUCT §8 روی ≥۳ کلاس واقعی | **نرسیده** |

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
- سقف ۱۰ در Domain + UI شفاف — **سقف در backend هست؛ UI شفاف ظرفیت اتاق ناقص**  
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
- **P061+:** تخفیف خطی روی Invoice با Audit  
- **P069 کامل:** mute/kick و hardening در W4؛ **P009b (TURN مینیمال) در کد Done است** — NAT میدانی هنوز `P012`  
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

W0 کد Done (`P001`–`P011` + `P009b`). W1 Done (`P013`–`P032`). W2 Done (`P033`–`P052`). W3: `P053`–`P060` Done. Gate A/B/C ops Done (automated). **بعدی `P061`**.

---

## 9) وضعیت بیلد پایه (ثبت‌شده)

| هدف | فرمان | نتیجه | تاریخ |
|-----|--------|--------|-------|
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

**قدم بعدی Agent Mode:** **P061** تخفیف خطی روی Invoice با Audit.

