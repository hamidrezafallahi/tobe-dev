# PRODUCT.md — Language Institute Platform

> **وضعیت سند:** Source of truth برای scope محصول  
> **مخاطب:** Product Owner، Tech Lead، Agentهای Cursor، تیم ops  
> **تاریخ پایه:** 2026-08-12  
> **محصول:** سامانهٔ عملیاتی یک آموزشگاه زبان با کلاس زندهٔ کوچک (نه marketplace، نه MOOC عمومی)

---

## 0) حکم صریح (بدون تعارف)

این پروژه **سایت آموزشگاهی عملیاتی** است، نه «Coursera ایرانی»، نه «italki»، نه «Zoom جایگزین جهانی».

آنچه امروز در ریپو هست (auth، کلاس، enrollment، schedule، library، grammar، live classroom با SignalR + WebRTC mesh با سقف ۱۰ نفر) یک **هستهٔ قابل رشد** است — نه محصول کامل.

اگر همه‌چیز را «کامل» تعریف کنی (پرداخت + CRM + SFU صدنفره + اپ موبایل + AI tutor + LMS دانشگاهی + مارکت‌پلیس مدرس)، پروژه می‌میرد.  
اگر scope را مثل یک **آموزشگاه واقعی** ببری جلو (ثبت‌نام → سطح‌سنجی → کلاس گروهی → حضور → تکلیف → نمره → مالی ساده → گزارش مدیر)، محصول زنده می‌ماند.

**قانون محصول:** هر فیچری که مستقیم به یکی از این سه جریان وصل نباشد، پیش‌فرضش **Out** است مگر با تصمیم کتبی:

1. **عملیات آموزشگاه** (کاربر، کلاس، ترم، ثبت‌نام، تقویم، مالی)
2. **کلاس زندهٔ کوچک** (≤۱۰، AV پایدار، چت، وایت‌بورد، اشتراک محتوا)
3. **یادگیری هدایت‌شده** (مواد کلاس، گرامر، تکلیف، آزمون، پیشرفت CEFR)

---

## 1) مشکل واقعی که حل می‌کنیم

### 1.1 مشتری کیست؟
یک **آموزشگاه زبان** (تک‌شعبه یا چندشعبهٔ محدود) که:

- کلاس‌های گروهی کوچک برگزار می‌کند (آنلاین / حضوری / ترکیبی)
- معلم‌ها را استخدام می‌کند (نه marketplace آزاد)
- دانش‌آموز را ثبت‌نام، سطح‌بندی، ترم‌بندی و پیگیری می‌کند
- مدیر نیاز به گزارش حضور، درآمد، ظرفیت کلاس و عملکرد معلم دارد

### 1.2 درد امروز بدون این سامانه
- ثبت‌نام در اکسل / واتساپ
- لینک کلاس در Zoom/Meet جدا از سیستم آموزشی
- حضور و تکلیف پراکنده
- کتابخانهٔ فایل روی گوگل‌درایو بدون کنترل دسترسی
- مدیر نمی‌داند کدام کلاس نیمه‌پر است، کدام دانش‌آموز غایب مزمن است، کدام ترم پول‌نداده

### 1.3 ارزش پیشنهادی (یک جمله)
**«از ثبت‌نام تا پایان ترم، عملیات آموزشگاه + کلاس زندهٔ گروهی در یک سامانهٔ کنترل‌شده.»**

---

## 2) الگوبرداری از محصولات معتبر (چه را کپی می‌کنیم / چه را نه)

| مرجع | الگو می‌گیریم | عمداً کپی نمی‌کنیم |
|------|----------------|---------------------|
| **British Council English Online** | Placement، سطح CEFR، تم/واحد درسی، گواهی بر اساس حضور و سطح، مسیر ثبت‌نام مشاوره‌محور | برند بین‌المللی، محتوای آمادهٔ عظیم، AI speaking test کامل در فاز اول |
| **Lingoda** | کلاس گروهی زمان‌بندی‌شده، معلم certified، حضور اجباری، مسیر سطح‌دار | مدل subscription سخت‌گیرانهٔ جهانی، مقیاس هزاران کلاس همزمان |
| **Canvas LMS** | Modules، Assignment، Gradebook، Rubric، Outcomes، نقش‌های سازمانی | پیچیدگی دانشگاهی کامل، LTI marketplace عظیم از روز اول |
| **Google Classroom** | جریان سبک تکلیف/بازخورد، سادگی معلم، اعلان‌های کم‌اصطکاک | وابستگی به Google Drive/Docs به‌عنوان هسته |
| **Moodle** | کنترل دسترسی محتوا، quiz engine، گزارش فعالیت | پلاگین‌هلی و customization بی‌پایان |
| **Preply Classroom** | درس زنده + خلاصهٔ پس از جلسه + پیگیری واژگان (فازهای دیرتر) | مدل tutor marketplace و اشتراک هفتگی |
| **italki** | تجربهٔ درس ۱:۱ روان (فقط برای «کلاس خصوصی اختیاری» دیرتر) | مارکت مدرس آزاد، credit wallet، ۱۵۰ زبان |
| **Zoom Education** | Waiting room، mute-all، raise hand، breakout (فاز متوسط) | وابستگی کامل به وندور خارجی برای هستهٔ محصول |
| **Teachable / Thinkific** | صفحهٔ فروش دورهٔ خودخوان (فاز اختیاری دیر) | قیف مارکتینگ creator-economy به‌عنوان هویت اصلی |

**نتیجهٔ استراتژیک:** نزدیک‌ترین هویت محصول = **British Council (عملیات آموزشگاه) + Lingoda (کلاس گروهی زنده) + Canvas/Classroom (تکلیف و نمره)** روی استک فعلی شما.

---

## 3) Personas و Jobs-to-be-Done

### 3.1 Director (مدیر آموزشگاه)
- JTBD: ببینم پول، ظرفیت، کیفیت تدریس و ریسک churn کجاست.
- موفقیت: داشبورد روزانهٔ enrollment، حضور، معوقه مالی، کلاس‌های در خطر.

### 3.2 Staff (پذیرش / امورآموزشی)
- JTBD: ثبت‌نام، جابه‌جایی کلاس، پیگیری پرداخت، پاسخ به «کلاس کی شروع می‌شه؟»
- موفقیت: بدون اکسل و بدون واتساپ‌گروهِ هرج‌ومرج.

### 3.3 Teacher
- JTBD: کلاس را شروع کنم، مواد را باز کنم، حضور بزنم، تکلیف بدهم، نمره بدهم.
- موفقیت: کمتر از ۳ کلیک تا «Start Session».

### 3.4 Student / Parent (والد برای نوجوانان)
- JTBD: ببینم کی کلاس دارم، وارد شوم، تکلیف را تحویل دهم، پیشرفتم را بفهمم.
- موفقیت: یک تقویم واضح + یک دکمهٔ Join + وضعیت تکالیف.

### 3.5 Developer (نقش سیستمی فعلی ریپو)
- JTBD: seed، debug، دسترسی اضطراری، نه عملیات آموزشی روزمره.
- موفقیت: نقش جدا از Director؛ بدون قاطی شدن با داده‌های آموزشی در UI عادی.

---

## 4) چه می‌سازیم (In Scope) — به تفکیک موج محصول

وضعیت فعلی کد با برچسب مشخص شده است.

### 4.1 Wave A — Foundation (بخشاً Done)
| قابلیت | وضعیت | معیار پذیرش |
|--------|--------|-------------|
| Auth JWT + Refresh + BFF cookie | Done (نیاز به سخت‌سازی) | Login/Logout/Refresh پایدار پشت nginx |
| نقش‌ها: Developer, Director, Staff, Teacher, Student | Done | Authorization روی همهٔ endpointها |
| CRUD کاربران توسط Staff/Director | Partial | فیلتر نقش، فعال/غیرفعال، reset password |
| CourseClass (عنوان، سطح، ظرفیت ≤۱۰، معلم) | Done | ظرفیت دامنه ۱–۱۰ اجباری |
| Enrollment دانش‌آموز در کلاس | Done | جلوگیری از double-enroll + سقف ظرفیت |
| ClassSchedule هفتگی | Done | تداخل زمانی معلم/اتاق قابل تشخیص |
| Library + اتصال به کلاس (ClassMaterial) | Done | آپلود امن + ACL نقش |
| Grammar lessons (slug, publish) | Done | فقط published برای دانش‌آموز |
| LiveSession REST + SignalR hub | Done | Join فقط enrolled یا teacher |
| WebRTC mesh AV | Done (شکننده در مقیاس) | ≤۱۰ peer پایدار روی شبکهٔ واقعی |
| Chat داخل session | Done | persist + moderation پایه |
| Whiteboard | Partial UI | sync پایدار + clear permission برای معلم |
| Shared library media در کلاس | Partial | play sync یا at-least teacher-driven |

### 4.2 Wave B — Institute Operations (Must Build)
| قابلیت | چرا اجباری | الگوی مرجع |
|--------|-------------|------------|
| Academic Term / Semester | بدون ترم، گزارش و مالی دروغ می‌گویند | British Council course cycle |
| Program / Course Catalog (نه کلاس اجرایی) | جدا کردن «محصول آموزشی» از «کلاس جاری» | Canvas Course vs Section |
| Placement Test + Level Recommendation | بدون سطح‌سنجی، کلاس‌ها پر از mismatch می‌شوند | British Council placement |
| Enrollment Status (Pending/Active/Dropped/Completed) | واقعیت آموزشگاه | SIS + Canvas |
| Attendance (per session + per schedule occurrence) | هستهٔ کیفیت و گواهی | Lingoda / BC |
| Waitlist وقتی کلاس پر است | جلوگیری از ازدست‌دادن پول | مؤسسات حضوری |
| Transfer بین کلاس‌ها با audit | Staff هر روز این کار را می‌کند | عملیات واقعی |
| Notifications (in-app + email حداقل) | بدون اعلان، حضور می‌ریزد | Classroom |
| Student/Teacher dashboards واقعی | صفحات فعلی اسکلت‌اند | همه |

### 4.3 Wave C — Learning Loop (Must Build برای «سایت آموزشگاهی کامل»)
| قابلیت | حداقل قابل قبول |
|--------|------------------|
| Assignment (تکلیف) با due date | upload فایل / متن / لینک |
| Submission + Teacher feedback | یک نمره عددی یا Pass/Fail در v1 |
| Quiz (MCQ + True/False) | بانک سؤال سادهٔ سطح‌دار |
| Gradebook per class | خروجی CSV برای Staff |
| Learning modules داخل کلاس | ترتیب مواد + grammar + assignment |
| Progress / CEFR markers | حداقل progress bar بر اساس حضور+تکلیف+آزمون |
| Certificate of Attendance / Completion | PDF با قالب آموزشگاه |

### 4.4 Wave D — Money (Must برای آموزشگاه واقعی؛ نه برای دموی فنی)
| قابلیت | حداقل |
|--------|--------|
| FeePlan / Tuition per term-class | مبلغ + تخفیف + بدهکار |
| Invoice + PaymentRecord | نقد/کارت/واریز دستی |
| Receipt PDF | چاپ پذیرش |
| Debt report | لیست معوقه‌ها |
| Gateway آنلاین (اختیاری محلی) | فقط بعد از دستی پایدار |

> رک باش: اگر مالی را نسازی، Staff همچنان اکسل نگه می‌دارد و سامانه «ویترین» می‌شود.

### 4.5 Wave E — Classroom Hardening (Must قبل از ادعا «کلاس آنلاین آمادهٔ تولید»)
| قابلیت | دلیل |
|--------|------|
| Device/permission preflight | نصف تیکت‌های AV از اینجا می‌آید |
| Reconnect + ICE restart | اینترنت ایران/موبایل |
| Teacher controls: mute all, kick, lock room | مثل Zoom حداقلی |
| Raise hand | مدیریت صحبت |
| Session recording metadata (نه لزوماً ضبط کامل v1) | اختلافات بعدی |
| TURN server اجباری در prod | بدون TURN، mesh در NAT می‌میرد |
| Capacity policy شفاف در UI | کاربر نباید با خطای مبهم ۱۰ نفره روبه‌رو شود |
| Breakout rooms | بعد از پایداری AV؛ نه قبل |

### 4.6 Wave F — Trust, Compliance, Ops
| قابلیت | حداقل |
|--------|--------|
| Audit log اقدامات حساس | enroll, pay, role change, kick |
| Soft-delete + restore سیاست‌مند | الان soft-delete هست؛ UX نیست |
| Backup/restore DB | ops واقعی |
| Rate limit / abuse controls | auth + chat + upload |
| Accessibility پایه | کنتراست، keyboard، labels |
| i18n FA/EN | UI دو زبانهٔ واقعی (نه نصفه) |
| Parent portal (read-only) | برای نوجوانان؛ فاز متوسط |

---

## 5) چه نمی‌سازیم (Out of Scope) — لیست ممنوعه

این‌ها را **عمداً نمی‌سازیم** مگر تصمیم استراتژیک جدید با تاریخ و بودجه:

### 5.1 Out — هویت محصول غلط
- مارکت‌پلیس مدرس آزاد (italki/Preply)
- فروش دورهٔ UGC به عموم اینترنت به‌عنوان هسته
- شبکهٔ اجتماعی زبانی / language exchange
- اپ «یادگیری گیمیفای مثل Duolingo» به‌عنوان محصول اصلی

### 5.2 Out — ویدیو در مقیاس اشتباه
- کلاس ۱۰۰ نفره با mesh WebRTC (از نظر فیزیک شبکه دروغ است)
- ساخت SFU/MCU از صفر در تیم کوچک (LiveKit/Mediasoup/Agora را بعداً به‌عنوان تصمیم معماری جدا بررسی کن)
- جایگزینی کامل Zoom برای وبینار سازمانی

### 5.3 Out — LMS دانشگاهی کامل از روز اول
- LTI 1.3 marketplace وسیع
- Outcomes framework پیچیدهٔ accreditation
- SIS یکپارچه با دانشگاه‌های دولتی
- Proctoring پیشرفتهٔ آزمون‌های رسمی

### 5.4 Out — پیچیدگی مالی/حقوقی زودرس
- حسابداری دوبل کامل / انبار / حقوق پرسنل
- کیف‌پول اعتباری چندارزی
- NFT گواهی / بلاکچین
- CRM سنگین مثل Salesforce

### 5.5 Out — موبایل و AI زودرس
- Native iOS/Android قبل از پایدار شدن PWA وب
- AI tutor سخنگو به‌عنوان MVP
- تصحیح خودکار essay با LLM بدون نظارت معلم در فاز اول

### 5.6 Out — محتوا به‌عنوان محصول شما
- تولید هزار درس گرامر آماده مثل ناشر بین‌المللی
- حق نشر کتاب‌های Cambridge/Oxford داخل سیستم بدون لایسنس

---

## 6) اصول طراحی محصول (Product Principles)

1. **Institute-first, not content-marketplace.** محتوا در خدمت کلاس است.
2. **Small-group live is the crown jewel.** اگر AV بشکند، بقیهٔ UI بی‌معنی است.
3. **Capacity is a product feature, not a bug.** سقف ۱۰ را مخفی نکن؛ طراحی کن.
4. **Staff time is the scarce resource.** هر صفحه باید کار پذیرش را کم کند.
5. **One source of truth.** کلاس، حضور، پول، تکلیف نباید در سه ابزار باشند.
6. **Boring reliability > shiny demos.** دکمهٔ Join پایدار > وایت‌بورد سه‌بعدی.
7. **Permissions are domain rules.** نه فقط `[Authorize]` تزئینی.
8. **Persian operational UX.** تاریخ شمسی، مبلغ ریال، پیامک/ایمیل محلی در موج‌های میانی.
9. **Measure before expanding.** بدون متریک حضور/پرداخت/Join-success، فیچر جدید ممنوع.
10. **Cut ruthlessly.** اگر فیچر به Wave B/C/D/E نچسبد، صف انتظار.

---

## 7) مرزهای فنی که محصول را محدود می‌کنند (باید در PRODUCT ثبت شوند)

| محدودیت | پیامد محصول |
|---------|-------------|
| WebRTC **mesh** | حداکثر منطقی ≈ ۱۰ شرکت‌کنندهٔ AV؛ قول وبینار نده |
| فایل روی دیسک/volume ساده | بدون object storage سیاست‌مند، مقیاس و بکاپ دردناک است |
| نقش تخت (Role name) | فعلاً RBAC ساده؛ ABAC پیچیده نساز مگر نیاز واقعی |
| تک‌tenant فعلی | چندآموزشگاهی (SaaS multi-tenant) در scope اولیه نیست |
| تقویم weekly recurrence ساده | occurrence واقعی + استثنا (تعطیلات) باید مدل شود |

---

## 8) تعریف «کامل» برای این محصول (Definition of Done محصولی)

محصول وقتی «سایت آموزشگاهی کامل» حساب می‌شود که این مسیر end-to-end بدون اکسل کار کند:

1. Staff کاربر می‌سازد / دانش‌آموز ثبت‌نام می‌کند  
2. Placement سطح را پیشنهاد می‌دهد  
3. Staff در Term + Class ثبت‌نام می‌کند و Invoice می‌سازد  
4. پرداخت ثبت می‌شود (دستی یا درگاه)  
5. دانش‌آموز تقویم و مواد را می‌بیند  
6. معلم Session را شروع می‌کند؛ همه Join می‌شوند (AV + chat + board)  
7. حضور ثبت می‌شود  
8. تکلیف داده و تحویل و نمره می‌شود  
9. در پایان ترم Certificate و گزارش مدیر آماده است  

اگر یکی از ۹ قدم بالا هنوز به اکسل وابسته است، محصول کامل نیست — حتی اگر وایت‌بورد قشنگ باشد.

---

## 9) Non-Goals متریک‌محور (عمداً بهینه‌سازی نمی‌کنیم)

- حداکثر MAU جهانی
- SEO دورهٔ عمومی مثل Udemy
- زمان تماشای ویدیوی VOD به‌عنوان North Star
- تعداد پلاگین‌های third-party

**North Star پیشنهادی:**  
`Weekly Successful Live Seat-Minutes` × `Homework Completion Rate` × `Tuition Collected On-Time %`

---

## 10) ریسک‌های محصول (رک)

| ریسک | شدت | توضیح بی‌تعارف |
|------|------|----------------|
| Scope fantasy | بحرانی | «کامل مثل همه» = هیچ‌وقت ship نمی‌شود |
| Mesh AV در شبکهٔ واقعی | بحرانی | بدون TURN و تست میدانی، کلاس آنلاین نمایشی است |
| مالی عقب‌افتاده | بالا | پذیرش سامانه را دور می‌زند |
| محتوای حقوقی | بالا | آپلود PDF کتاب بدون لایسنس = ریسک |
| نقش Developer در prod | متوسط | باید محدود و audit شود |
| چندزبانهٔ نصفه | متوسط | UX فارسی ناقص بدتر از انگلیسی کامل است |
| ساخت SFU خودمان | بالا | قبر تیم‌های کوچک |

---

## 11) اولویت تصمیم‌گیری وقتی تعارض پیش می‌آید

1. پایداری Join/AV کلاس زنده  
2. صحت enrollment/capacity/permissions  
3. جریان Staff (ثبت‌نام/ترم/حضور/پول)  
4. تکلیف و نمره  
5. زیبایی UI و فیچرهای «باحال»  
6. AI / موبایل native / marketplace  

اگر بین «وایت‌بورد پیشرفته» و «حضور + فاکتور» باید یکی را انتخاب کنی: **حضور + فاکتور**.

---

## 12) Surface Map — صفحات/ماژول‌هایی که باید وجود داشته باشند

### Public
- Landing آموزشگاه (برند + CTA ثبت‌نام/مشاوره)
- Login
- Grammar catalog (published only)
- (اختیاری دیرتر) صفحهٔ برنامه‌ها/شهریه

### Authenticated — Student
- Home (کلاس‌های من، جلسهٔ بعدی، تکالیف باز)
- Class detail (مواد، ماژول‌ها، نمرات)
- Schedule
- Live classroom
- Homework inbox
- Grades / certificates
- Profile + invoices (خواندنی)

### Authenticated — Teacher
- My classes
- Start/Join session
- Attendance
- Assignments grading queue
- Library picker
- Class announcements

### Authenticated — Staff / Director
- Users
- Terms & catalog
- Classes & enrollments & waitlist
- Schedules & calendar conflicts
- Finance (invoices/payments/debts)
- Reports (attendance, capacity, revenue)
- Content moderation (grammar/library)

### Developer
- System health / feature flags / seed tools (نه UI آموزشی)

---

## 13) Acceptance Gates بین موج‌ها

- **Gate A→B:** Auth+Class+Live روی staging با ۵ کاربر همزمان پایدار
- **Gate B→C:** Term+Enrollment status+Attendance بدون اکسل برای یک ترم آزمایشی
- **Gate C→D:** حداقل یک کلاس کامل با تکلیف و نمره
- **Gate D→E:** مالی دستی برای یک ترم واقعی آموزشگاه پایلوت
- **Gate E→F:** AV با TURN و mute/kick؛ success rate Join ≥ ۹۵٪ در تست داخلی
- **Gate F→Public claim:** مسیر ۹ قدمی بخش ۸ روی پایلوت واقعی سبز است

---

## 14) واژه‌نامهٔ محصول (برای جلوگیری از قاطی‌شدن مفاهیم)

| واژه | معنی در این محصول |
|------|-------------------|
| Program | رشته/مسیر آموزشی (مثلاً General English) |
| Course | قالب دوره در یک سطح (مثلاً GE B1) |
| Term | بازهٔ زمانی ترم |
| Class (`CourseClass`) | نمونهٔ اجرایی یک Course در یک Term با معلم و ظرفیت |
| Enrollment | عضویت دانش‌آموز در Class |
| Schedule | الگوی هفتگی |
| Session Occurrence | یک جلسهٔ تقویمی مشخص |
| LiveSession | اتاق زندهٔ آنلاین مرتبط با class/occurrence |
| LibraryItem | فایل رسانهٔ مرکزی |
| Assignment | تکلیف |
| Invoice | بدهی/شهریه |

---

## 15) خلاصهٔ یک‌خطی برای Agentها

بساز: **عملیات آموزشگاه زبان + کلاس گروهی زنده ≤۱۰ + حلقهٔ یادگیری/نمره/مالی ساده**.  
نساز: **مارکت‌پلیس، MOOC جهانی، SFU از صفر، CRM/ERP کامل، Duolingo، AI نمایشی قبل از پایداری هسته**.
