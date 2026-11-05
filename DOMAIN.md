# DOMAIN.md — Language Institute Domain Model

> **وضعیت سند:** Source of truth دامنه (موجود + هدف)  
> **هم‌تراز با:** کد فعلی `BackEnd/Domain` + اهداف `PRODUCT.md`  
> **تاریخ پایه:** 2026-08-12  
> **سبک:** DDD pragmatic — Aggregateها واقعی، نه ceremony الکی

---

## 0) حکم دامنه (رک)

دامنهٔ فعلی ریپو یک **برش نازک** است:

`User/Role → CourseClass → Enrollment/Schedule/Material → LiveSession → Participant/Chat`  
+ `LibraryItem` + `GrammarLesson`

این برای دموی کلاس زنده کافی است. برای آموزشگاه واقعی **ناقص** است، چون این مفاهیم حیاتی غایب‌اند:

- Term (ترم)
- Program/Course catalog (جدا از Class اجرایی)
- Enrollment lifecycle
- Attendance
- Assignment/Submission/Grade
- Invoice/Payment
- Session Occurrence (نمونهٔ تقویمی واقعی)
- Placement

اگر همین الان همه را به کد اضافه کنی بدون invariant، فقط یک CRUD جنگل می‌سازی.  
اول قوانین را قفل کن، بعد entity.

---

## 1) Bounded Contexts

| Context | مسئولیت | Owner تقریبی |
|---------|----------|--------------|
| **Identity & Access** | کاربر، نقش، توکن، نشست امنیتی | Developer/Director |
| **Academic Structure** | Program, Course, Term, Class, Schedule | Staff/Director |
| **Enrollment & Placement** | سطح‌سنجی، ثبت‌نام، waitlist، transfer | Staff |
| **Live Classroom** | LiveSession, signaling, presence, chat, board | Teacher/Student |
| **Content Library** | LibraryItem, ClassMaterial, Grammar | Teacher/Staff |
| **Assessment** | Assignment, Quiz, Submission, Gradebook | Teacher |
| **Attendance & Progress** | حضور، پیشرفت، گواهی | Teacher/Staff |
| **Billing** | FeePlan, Invoice, Payment | Staff/Director |
| **Notifications** | Outbox پیام‌ها | System |
| **Audit** | ردپای تغییرات حساس | System |

> فعلاً همه در یک Monolith/DbContext هستند — درست است. Contextها منطقی‌اند، نه microservices اجباری.

---

## 2) نقش‌ها و قابلیت‌ها (RBAC)

### 2.1 نقش‌های فعلی (seed)
`Developer`, `Director`, `Staff`, `Teacher`, `Student`

### 2.2 ماتریس قابلیت (هدف عملیاتی)

| قابلیت | Dev | Director | Staff | Teacher | Student |
|--------|-----|----------|-------|---------|---------|
| Manage roles / feature flags | ✓ | — | — | — | — |
| Manage all users | ✓ | ✓ | ✓ | — | — |
| Change user role | ✓ | ✓ | محدود* | — | — |
| Manage terms/programs/courses | — | ✓ | ✓ | — | — |
| Create/edit classes | — | ✓ | ✓ | — | — |
| Assign teacher to class | — | ✓ | ✓ | — | — |
| Enroll / transfer / drop | — | ✓ | ✓ | — | — |
| View finance / record payment | — | ✓ | ✓ | — | — |
| Start/close live session | — | ✓ | — | ✓ (کلاس خود) | — |
| Join live session | — | ✓ | مشاهده؟** | ✓ | ✓ (enrolled) |
| Mute/kick in session | — | — | — | ✓ | — |
| Upload library | — | ✓ | ✓ | ✓ | — |
| Publish grammar | — | ✓ | ✓ | ✓؟*** | — |
| Create assignment / grade | — | — | — | ✓ | — |
| Submit homework | — | — | — | — | ✓ |
| Take attendance | — | ✓ | ✓ | ✓ | — |
| View own grades/invoices | — | — | — | — | ✓ |

\* Staff نباید خودش را Director کند.  
\*\* Staff معمولاً وارد AV نمی‌شود مگر «مشاهده‌گر»؛ پیش‌فرض: نه.  
\*\*\* سیاست آموزشگاه: یا فقط Staff/Director publish می‌کنند، یا Teacher هم؛ در PRODUCT یک گزینه را قفل کنید.

### 2.3 قوانین هویت
- Email یکتا (case-insensitive)
- یک User دقیقاً یک Role فعال دارد (مدل فعلی)
- Soft-delete کاربر ⇒ جلوگیری از login؛ حفظ تاریخچهٔ enrollment/payment
- Developer نقش عملیاتی آموزشگاه نیست؛ ابزار سیستمی است
- تغییر Role فقط با Audit

---

## 3) موجودیت‌های فعلی (As-Is در کد)

### 3.1 BaseEntity
فیلدها: `Id`, `CreatedAt`, `UpdatedAt`, `DeletedAt`, `IsDeleted`, `IsActive`, `CreatedBy`, `UpdatedBy`, `DeletedBy`  
رویداد: `EntityDeletedEvent`

**قوانین:**
- حذف = soft-delete
- Query filter پیش‌فرض: `!IsDeleted`
- `Delete` دوباره روی entity حذف‌شده ⇒ DomainException

### 3.2 Role
- `Name` یکتا (max 50)

### 3.3 User
- `Email`, `PasswordHash`, `FullName`, `Phone?`, `RoleId`
- Factory: `Create`, `UpdateProfile`, `SetPasswordHash`, `ChangeRole`

### 3.4 RefreshToken
- متعلق به User؛ cascade delete

### 3.5 CourseClass
- `Title`, `Level`, `Capacity` (1..10), `TeacherUserId?`
- Collections: Enrollments, Schedules, Materials, LiveSessions

**Invariant فعلی:** `Capacity ∈ [1,10]` — این محدودیت محصولی mesh است، نه سلیقه.

### 3.6 ClassEnrollment
- `(ClassId, StudentUserId)`
- Index هست؛ **باید Unique فعال** روی جفت برای جلوگیری از duplicate (هدف)

### 3.7 ClassSchedule
- `DayOfWeek`, `StartTime`, `EndTime`, `RoomOrOnlineNote?`, `RecurringDescription?`
- `EndTime > StartTime`

### 3.8 LiveSession
- `ClassId`, `TeacherUserId`, `Status(Open|Closed)`, `StartedAt`, `EndedAt?`, `MaxParticipants=10`, `RoomCode`
- `Close()` فقط یک‌بار

### 3.9 LiveSessionParticipant
- `HasAudio`, `HasVideo`, `JoinedAt`, `LeftAt?`
- `IsPresent => LeftAt is null`

### 3.10 LibraryItem
- `Title`, `Description?`, `MediaType(Pdf|Audio|Video|Document|Worksheet)`, `FilePath`, `MimeType`, `UploadedByUserId`

### 3.11 ClassMaterial
- پیوند Class ↔ LibraryItem (unique pair)

### 3.12 GrammarLesson
- `Title`, `Slug` unique, `Summary`, `ContentHtml?`, `ContentMd?`, `PdfPath?`, `Level`, `IsPublished`

### 3.13 ChatMessage
- `Body` 1..2000، `SentAt`

---

## 4) مدل هدف (To-Be) — موجودیت‌ها با جزئیات

علامت‌ها:  
🟢 موجود در کد 🟡 باید گسترش یابد 🔴 جدید

---

### 4.1 Identity

#### Role 🟢
#### User 🟡
افزودنی‌های پیشنهادی:
- `PreferredLocale` (`fa`/`en`)
- `TimeZone`
- `AvatarPath?`
- `MustChangePassword`
- `LastLoginAt?`
- `NationalId?` / `StudentCode?` (بر اساس نیاز آموزشگاه؛ حساس)
- `DateOfBirth?` (برای minor + parent link)

#### UserProfile (اختیاری جدا) 🔴
اگر PII زیاد شد، از User جدا کن.

#### GuardianLink 🔴
- `StudentUserId`, `GuardianUserId`, `RelationType`
- قانون: Guardian فقط read روی حضور/نمره/فاکتور فرزند

#### RefreshToken 🟢

---

### 4.2 Academic Structure

#### Program 🔴
مسیر آموزشی سطح‌بالا (General English, IELTS, Kids, Business)

| فیلد | نوع | قانون |
|------|-----|-------|
| Name | string | required, unique |
| Code | string | unique (مثل `GE`, `IELTS`) |
| Description | string? | |
| IsActive | bool | |

#### Course 🔴
قالب دوره در یک سطح داخل Program

| فیلد | نوع | قانون |
|------|-----|-------|
| ProgramId | FK | required |
| Name | string | required |
| LevelCode | string | CEFR یا کد داخلی (`A1`..`C2`, `Pre-A1`) |
| DefaultCapacity | int | 1..10 |
| DefaultSessionCount | int? | مثلاً 20 جلسه |
| DefaultDurationMinutes | int | مثلاً 90 |
| SyllabusSummary | string? | |

**رابطه:** Program 1—* Course

#### AcademicTerm 🔴
| فیلد | نوع | قانون |
|------|-----|-------|
| Name | string | مثلاً `1405-Summer` |
| Code | string | unique |
| StartDate | date | |
| EndDate | date | End > Start |
| EnrollmentOpenAt/Until | datetime? | پنجرهٔ ثبت‌نام |
| Status | enum | Draft/Open/InProgress/Closed |

#### CourseClass 🟡 (اجرایی)
افزودنی‌ها نسبت به کد فعلی:

| فیلد جدید | قانون |
|-----------|--------|
| TermId | required بعد از مهاجرت |
| CourseId? | اگر از کاتالوگ ساخته شود |
| LanguageOfInstruction | default `en` یا سیاست آموزشگاه |
| DeliveryMode | Online (پیش‌فرض) / InPerson؛ کلاس حضوری اتاق آنلاین ندارد و حضور دستی ثبت می‌شود |
| Format | Group (پیش‌فرض، ۱ تا ۱۰ نفر) / SemiPrivate (۲ تا ۴ نفر) / Private (۱ نفر) |
| Status | Draft/Scheduled/Running/Completed/Cancelled |
| محل کلاس حضوری | در `ClassSchedule.RoomOrOnlineNote` هر زمان هفتگی |
| MeetingNotes? | |

**Invariantهای کلاس:**
1. `Capacity` در بازهٔ `Format` (گروهی ۱ تا ۱۰، نیمه‌خصوصی ۲ تا ۴، خصوصی ۱)
2. تعداد Enrollmentهای Active ≤ Capacity
3. Teacher اگر set شده باید Role=Teacher و IsActive
4. Class در Term بسته‌شده قابل enroll جدید نیست
5. Cancel کلاس فقط اگر سیاست مالی/انتقال رعایت شود

#### ClassSchedule 🟡
الگوی تکرار. کافی نیست برای حضور دقیق.

افزودنی:
- `Timezone`
- `EffectiveFrom` / `EffectiveTo`
- `IsCancelled` برای الگوی خاص؟ (بهتر در Occurrence)

#### ClassSessionOccurrence 🔴 (خیلی مهم)
نمونهٔ واقعی یک جلسه در تاریخ مشخص (materialized از schedule + استثناها)

| فیلد | قانون |
|------|--------|
| ClassId | FK |
| StartsAtUtc / EndsAtUtc | Ends > Starts |
| SequenceNo | 1..N در ترم |
| SourceScheduleId? | |
| Status | Scheduled/Live/Completed/Cancelled |
| LiveSessionId? | اگر آنلاین شروع شد |
| TitleOverride? | |
| IsMakeup | bool |

**قانون طلایی:** Attendance و Homework due و گزارش ترم روی **Occurrence** حساب می‌شوند، نه فقط روی DayOfWeek.

#### HolidayCalendar / ScheduleException 🔴
لغو یا جابه‌جایی یک Occurrence (تعطیلات رسمی، معلم بیمار، و غیره)

---

### 4.3 Placement & Enrollment

#### PlacementTest 🔴
| فیلد | قانون |
|------|--------|
| Title | |
| LevelScale | CEFR |
| IsPublished | |

#### PlacementQuestion / PlacementChoice 🔴
حداقل MCQ

#### PlacementAttempt 🔴
| فیلد | قانون |
|------|--------|
| UserId | |
| TestId | |
| StartedAt/CompletedAt | |
| RawScore | |
| RecommendedLevel | derived |
| ReviewedByStaffUserId? | override انسانی مجاز |

**قوانین:**
- Attempt تکمیل‌شده immutable (جز override سطح با Audit)
- RecommendedLevel فقط پیشنهاد است؛ Staff تصمیم نهایی enroll را می‌گیرد

#### ClassEnrollment 🟡
وضعیت فعلی فقط «هست». باید lifecycle داشته باشد:

| فیلد | قانون |
|------|--------|
| ClassId, StudentUserId | unique active pair |
| Status | PendingPayment / Active / Suspended / Dropped / Completed / TransferredOut |
| EnrolledAt | |
| ActivatedAt? | |
| DroppedAt? | |
| CompletionStatus? | Passed/Failed/Incomplete |
| PlacementAttemptId? | |
| Notes? | |

**Invariantها:**
1. نمی‌توان دو Active برای یک دانش‌آموز در دو کلاس هم‌زمانِ هم‌Program با تداخل زمانی داشت مگر سیاست اجازه دهد (پیشنهاد پیش‌فرض: منع تداخل)
2. Active count در کلاس ≤ Capacity
3. انتقال = TransferredOut در مبدأ + Active/Pending در مقصد + Audit
4. دانش‌آموز فقط اگر Active (یا سیاست PendingPayment اجازهٔ محتوا بدهد) به LiveSession دسترسی دارد
5. Completed فقط در پایان Term یا با تأیید Staff/Teacher

#### WaitlistEntry 🔴
| فیلد | قانون |
|------|--------|
| ClassId, StudentUserId | unique |
| Position | queue order |
| CreatedAt | |
| Status | Waiting/Offered/Accepted/Expired/Cancelled |

**قوانین:**
- وقتی Capacity آزاد شد، Offered به نفر اول
- Offer TTL (مثلاً ۴۸ ساعت) وگرنه Expired و نفر بعد

---

### 4.4 Live Classroom

#### LiveSession 🟡
افزودنی‌ها:
- `OccurrenceId?` (ترجیحاً required بعد از معرفی Occurrence)
- `ClosedByUserId?`
- `LockJoin` bool
- `RecordingStatus` None/Pending/Available/Failed (metadata)
- `SignalServerVersion?` برای debug

**قوانین Join:**
1. Session باید Open باشد
2. User باید Teacher جلسه باشد یا Enrollment Active در Class
3. تعداد Present < MaxParticipants
4. اگر LockJoin=true فقط Teacher/Director
5. Rejoin: اگر LeftAt set شده، می‌توان دوباره Present شد (record جدید یا reopen همان ردیف — یک سیاست را انتخاب و ثابت کن؛ پیشنهاد: reopen همان ردیف اگر سیاست ساده می‌خواهی، یا row جدید برای تاریخچهٔ دقیق‌تر)

#### LiveSessionParticipant 🟡
افزودنی:
- `RoleInSession` Teacher/Student/Observer
- `IsHandRaised`
- `ConnectionId?` (فنی؛ می‌تواند در infra بماند نه domain خالص)
- `TotalSecondsPresent` computed از join/leave intervals

#### ChatMessage 🟡
افزودنی اختیاری:
- `IsDeletedForModeration`
- `ReplyToMessageId?`
- ممنوع: پیام بعد از Close (یا فقط read-only history)

#### WhiteboardState 🔴 (اگر persist می‌خواهید)
- Snapshot JSON یا event-sourced strokes
- فقط Teacher می‌تواند Clear All
- Student stroke اگر مجاز؛ در غیر این صورت view-only

#### MediaShareState 🔴
- چه LibraryItem الان برای کلاس share شده
- کنترل: Teacher

**هشدار دامنه:** Signaling SDP/ICE داخل Domain Entity نرود؛ در Application/Infrastructure بماند.

---

### 4.5 Content

#### LibraryItem 🟡
افزودنی:
- `ByteSize`
- `Checksum`
- `Visibility` Private/Institute/ClassOnly
- `Tags[]` یا entity Tag
- `LicenseNote?` (اجباری برای فایل‌های ناشر)

#### ClassMaterial 🟡
افزودنی:
- `SortOrder`
- `ModuleId?`
- `AvailableFrom?` / `AvailableUntil?`

#### ClassModule 🔴
ترتیب یادگیری داخل کلاس (الگوی Canvas Modules)

| فیلد | قانون |
|------|--------|
| ClassId | |
| Title | |
| SortOrder | unique per class |
| IsPublished | |

Items داخل ماژول می‌توانند: LibraryItem, GrammarLesson, Assignment, Quiz, ExternalLink

#### GrammarLesson 🟡
افزودنی:
- `SortOrder` در سطح
- `EstimatedMinutes`
- `CEFR Level` نرمال‌شده
- `AttachedQuizId?`

**قانون انتشار:** Student فقط `IsPublished && IsActive && !IsDeleted`

---

### 4.6 Assessment

#### Assignment 🔴
| فیلد | قانون |
|------|--------|
| ClassId | required |
| ModuleId? | |
| Title | required |
| Instructions | |
| DueAt | |
| MaxScore | > 0 |
| AllowLate | bool |
| LatePenaltyPercent? | |
| SubmissionType | File/Text/Link/Mixed |
| CreatedByTeacherUserId | |

#### Submission 🔴
| فیلد | قانون |
|------|--------|
| AssignmentId, StudentUserId | unique |
| SubmittedAt | |
| BodyText? / FilePath? / LinkUrl? | حداقل یکی بر اساس نوع |
| Status | Draft/Submitted/Returned/Resubmitted |
| IsLate | derived |
| Score? | ≤ MaxScore |
| Feedback? | |
| GradedByUserId? | |
| GradedAt? | |

**قوانین:**
- فقط Enrollment Active می‌تواند submit کند
- بعد از DueAt اگر AllowLate=false ⇒ reject
- Grade فقط Teacher کلاس یا Director
- تغییر نمره بعد از publish نیازمند Audit

#### Quiz / QuizQuestion / QuizChoice 🔴
انواع اولیه: MultipleChoice, TrueFalse (بعداً FillBlank)

#### QuizAttempt 🔴
- یک یا چند Attempt بر اساس سیاست
- Score محاسبهٔ سیستمی + امکان review معلم

#### Rubric (اختیاری فاز دیر) 🔴
برای نمرهٔ کیفی Speaking/Writing

#### GradebookEntry 🔴 (خواندنی/materialized)
یا view محاسبه‌ای از Assignment+Quiz+Attendance weights

**Weight policy مثال:**
- Attendance 20%
- Homework 40%
- Quizzes 40%
قابل تنظیم per Course/Class

---

### 4.7 Attendance & Progress

#### AttendanceRecord 🔴
| فیلد | قانون |
|------|--------|
| OccurrenceId | required |
| StudentUserId | required |
| Status | Present / Late / Absent / Excused |
| Source | Manual / LiveSessionAuto |
| MarkedByUserId | |
| MarkedAt | |
| Note? | |

**قوانین:**
1. Unique (OccurrenceId, StudentUserId)
2. فقط برای Enrollment Active در آن Class
3. Auto از LiveSession: اگر PresentSeconds ≥ threshold ⇒ Present؛ else Late/Absent بر اساس سیاست
4. اصلاح دستی Teacher/Staff با Audit
5. گواهی حضور بر اساس درصد Present+Excused

#### ProgressSnapshot 🔴
- per Enrollment: درصد حضور، تکالیف انجام‌شده، میانگین نمرات، CEFR marker فعلی
- می‌تواند nightly job باشد نه realtime اجباری

#### Certificate 🔴
| فیلد | قانون |
|------|--------|
| EnrollmentId | |
| Type | Attendance / Completion / Achievement |
| IssuedAt | |
| SerialNumber | unique |
| PayloadHash | ضد جعل ساده |
| PdfPath | |

**قوانین صدور:**
- Attendance cert: حداقل X% حضور
- Completion: حضور + نمرهٔ حداقل + وضعیت Completed
- باطل‌سازی فقط Director + Audit

---

### 4.8 Billing

#### FeePlan 🔴
| فیلد | قانون |
|------|--------|
| CourseId یا ClassId | یکی |
| TermId? | |
| Amount | ≥ 0 |
| Currency | `IRR` پیش‌فرض |
| Title | |

#### Invoice 🔴
| فیلد | قانون |
|------|--------|
| StudentUserId | |
| EnrollmentId? | |
| IssueDate | |
| DueDate | |
| Status | Draft/Issued/PartiallyPaid/Paid/Void/Overdue |
| TotalAmount | |
| DiscountAmount | ≥ 0 و ≤ Total |
| NetAmount | computed |
| LineItems | |

#### PaymentRecord 🔴
| فیلد | قانون |
|------|--------|
| InvoiceId | |
| Amount | > 0 |
| PaidAt | |
| Method | Cash/Card/Transfer/OnlineGateway |
| ReferenceCode? | |
| ReceivedByUserId | |
| GatewayAuthority? | برای آنلاین |

**Invariantهای مالی:**
1. Sum(Payments) ≤ Invoice.NetAmount (مگر overpay سیاست‌مند با Credit)
2. Paid وقتی sum == net
3. Void invoice فقط اگر payment نداشته باشد یا با credit note
4. فعال‌سازی Enrollment می‌تواند به Paid یا حداقل پیش‌پرداخت وابسته باشد (Feature policy)
5. هیچ حذف hard برای Payment؛ فقط اصلاح با compensating entry

#### Discount / Scholarship (فاز دیر) 🔴

---

### 4.9 Comms & Audit

#### Notification 🔴
- UserId, Channel(InApp/Email/Sms), TemplateKey, Payload, Status, SentAt

#### Announcement 🔴
- ClassId یا Institute-wide، Author، Body، PublishedAt

#### AuditLog 🔴
- ActorUserId, Action, EntityType, EntityId, Before/After JSON, At
- حداقل برای: RoleChange, Enrollment*, Payment*, SessionKick, GradeChange, CertificateIssue

---

## 5) نقشهٔ روابط (Relationship Map)

```
Program
  └── Course
        └── FeePlan
        └── CourseClass ────── AcademicTerm
              ├── Teacher (User)
              ├── ClassSchedule
              │     └── ClassSessionOccurrence
              │           ├── AttendanceRecord
              │           └── LiveSession
              │                 ├── LiveSessionParticipant
              │                 └── ChatMessage
              ├── ClassEnrollment ── Student (User)
              │     ├── PlacementAttempt
              │     ├── Invoice ── PaymentRecord
              │     ├── Submission
              │     ├── ProgressSnapshot
              │     └── Certificate
              ├── WaitlistEntry
              ├── ClassModule
              │     ├── ClassMaterial ── LibraryItem
              │     ├── Assignment ── Submission
              │     └── Quiz ── QuizAttempt
              └── Announcement

GrammarLesson (catalog institute-level; قابل لینک به Module)

User ── Role
User ── RefreshToken
User ── GuardianLink (Student↔Guardian)
```

---

## 6) Aggregate پیشنهادها (برای جلوگیری از God-Object)

| Aggregate Root | داخل مرز | یادداشت |
|----------------|----------|---------|
| User | Profile fields, role ref | Password hash تغییر با method مشخص |
| CourseClass | Schedules, Materials links, capacity rules | Enrollment جدا نگه داشته شود اگر contention بالا است |
| ClassEnrollment | Status transitions | Transfer به‌صورت domain service |
| LiveSession | Participants, Chat, close/lock | Signaling خارج است |
| Assignment | Submissions? یا Submission جدا | برای concurrency، Submission جدا بهتر است |
| Invoice | PaymentRecords | مالی باید transactional سخت باشد |
| ClassSessionOccurrence | AttendanceRecords | |

**Domain Services لازم:**
- `EnrollmentService` (capacity, waitlist offer, transfer)
- `AttendanceService` (auto from live + manual override)
- `GradingService` (weights → final)
- `BillingService` (activate-on-pay policy)
- `CertificateService` (eligibility)

---

## 7) State Machines

### 7.1 EnrollmentStatus
```
PendingPayment → Active → Completed
PendingPayment → Dropped
Active → Suspended → Active
Active → Dropped
Active → TransferredOut
```
ممنوع: Completed → Active بدون تصمیم Director

### 7.2 LiveSessionStatus
```
Open → Closed
```
Closed نهایی است (جلسهٔ جدید = LiveSession جدید روی همان Occurrence فقط اگر سیاست makeup بگوید)

### 7.3 InvoiceStatus
```
Draft → Issued → PartiallyPaid → Paid
Issued/PartiallyPaid → Overdue
* → Void (با قیود)
```

### 7.4 OccurrenceStatus
```
Scheduled → Live → Completed
Scheduled → Cancelled
Live → Completed
```

### 7.5 SubmissionStatus
```
Draft → Submitted → Returned → Resubmitted → Submitted ...
Submitted → Graded(Returned)
```

---

## 8) Invariants فهرست‌شده (قابل تست)

### Capacity & Presence
- INV-01: Capacity class ∈ [1,10] تا وقتی transport=mesh
- INV-02: Active enrollments ≤ Capacity
- INV-03: Present participants in Open session ≤ MaxParticipants
- INV-04: Joinrequires Active enrollment یا Teacher کلاس

### Time
- INV-10: Schedule EndTime > StartTime
- INV-11: Occurrence EndsAt > StartsAt
- INV-12: Term EndDate > StartDate
- INV-13: Assignment DueAt منطقی نسبت به Term (هشدار اگر بیرون ترم)

### Identity
- INV-20: Email unique
- INV-21: Role name unique
- INV-22: Grammar slug unique

### Learning
- INV-30: یک Submission فعال per (Assignment, Student)
- INV-31: Score ∈ [0, MaxScore]
- INV-32: Student فقط محتوا/تکلیف کلاس‌های خودش را می‌بیند

### Money
- INV-40: Payment amount > 0
- INV-41: Σ payments ≤ net (بدون overpay سیاست)
- INV-42: Invoice void بدون payment باز یا با سند جبرانی

### Attendance
- INV-50: یک AttendanceRecord per (Occurrence, Student)
- INV-51: Status فقط از enum مجاز

---

## 9) قوانین دسترسی محتوا (ACL دامنه)

| منبع | Student | Teacher کلاس | Staff/Director |
|------|---------|--------------|----------------|
| Grammar published | خواندن | خواندن/ویرایش* | کامل |
| Grammar draft | — | اگر مالک/مجاز | کامل |
| Library institute | اگر assigned به کلاسش یا visibility اجازه دهد | upload/استفاده | کامل |
| Assignment | کلاس خودش | کلاس خودش | کامل |
| Invoice | مال خودش | — | کامل |
| Live chat history | اگر participant بوده | کلاس خودش | کامل |
| Audit log | — | — | Director (+Dev) |

\* بسته به سیاست publish

---

## 10) رویدادهای دامنهٔ پیشنهادی (برای integration داخلی)

- `UserRegistered`
- `EnrollmentActivated`
- `EnrollmentDropped`
- `WaitlistOffered`
- `LiveSessionStarted` / `LiveSessionClosed`
- `ParticipantJoined` / `ParticipantLeft`
- `AttendanceMarked`
- `AssignmentSubmitted` / `SubmissionGraded`
- `InvoiceIssued` / `PaymentRecorded` / `InvoicePaid`
- `CertificateIssued`

مصرف‌کننده‌ها: Notification, Progress recompute, Billing activation, Audit

---

## 11) مهاجرت مفهومی از As-Is → To-Be (بدون ازدست‌دادن داده)

1. `CourseClass.Level` فعلی را به `Course.LevelCode` نگاشت کن؛ فعلاً string آزاد بماند تا CEFR نرمال شود
2. برای هر Class موجود یک `AcademicTerm` پیش‌فرض `Legacy-Term` بساز
3. از هر `ClassSchedule` برای بازهٔ ترم، `ClassSessionOccurrence`ها را generate کن
4. `ClassEnrollment`های موجود ⇒ Status=Active
5. `LiveSession`های موجود را در صورت امکان به نزدیک‌ترین Occurrence بچسبان؛ وگرنه `OccurrenceId` null با فلگ Legacy
6. مالی و Assessment را از صفر با جدول‌های جدید اضافه کن (دادهٔ قدیمی نداری)

---

## 12) ضدالگوهای دامنه (انجام نده)

- ذخیرهٔ SDP/ICE در PostgreSQL به‌عنوان source of truth
- `IsAdmin` بولین کنار Role (دو منبع حقیقت)
- نمره را فقط در Frontend حساب کردن
- Attendance را فقط از Chat message فهمیدن
- Currency چندگانه بدون Money value object
- Soft-delete بدون سیاست restore و بدون فیلتر در گزارش‌های مالی
- Capacity را در UI 50 گذاشتن در حالی که Domain 10 است

---

## 13) CEFR و سطح — قرارداد حداقلی

سطح‌های مجاز پیشنهادی:

`Pre-A1, A1, A1+, A2, A2+, B1, B1+, B2, B2+, C1, C2`

قوانین:
- Placement خروجی‌اش باید از این مجموعه باشد
- Class/Course Level باید از همین enum/code list باشد (به‌جای string آزاد بلندمدت)
- ارتقا سطح دانش‌آموز فقط با Completion یا Placement جدید + تأیید Staff

---

## 14) ظرفیت ۱۰ نفر — قانون محصولی داخل دامنه

این عدد تصادفی نیست؛ با معماری AV فعلی گره خورده.

- Domain باید enforce کند
- اگر روزی SFU آمد، `MaxPolicy` از تنظیمات مؤسسه خوانده می‌شود نه hardcode پراکنده
- تا آن روز: **هر مسیر API که capacity>10 بپذیرد باگ است**

---

## 15) معیار آمادگی دامنه برای کدنویسی هر ماژول

قبل از پیاده‌سازی یک entity جدید، این‌ها باید در PR/طراحی مشخص باشند:

1. Aggregate root کیست؟
2. Invariantها چیست؟
3. State transitions چیست؟
4. چه نقش‌هایی مجازند؟
5. Soft-delete چه معنایی دارد؟
6. رویداد دامنه لازم است؟
7. گزارش/مالی را خراب نمی‌کند؟

اگر جواب نداری، هنوز آمادهٔ کد نیستی.

---

## 16) خلاصه برای Agentها

- کد فعلی = هستهٔ Identity + Class + Live + Library + Grammar  
- برای آموزشگاه کامل باید Term/Occurrence/Enrollment lifecycle/Attendance/Assessment/Billing اضافه شود  
- روابط را حول `CourseClass` و `ClassEnrollment` و `ClassSessionOccurrence` طراحی کن  
- قوانین ظرفیت، دسترسی Join، و یکتایی enrollment/attendance/payment را در Domain سخت بگیر؛ در UI فقط نشان بده
