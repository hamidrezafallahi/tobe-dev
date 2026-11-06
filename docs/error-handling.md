# مدیریت سراسری خطا

این سند دو بخش دارد: فهرست وضعیت پیش از تغییر، و طرح و نتیجهٔ پیاده‌سازی.

## ۱. فهرست ممیزی (پیش از تغییر)

### بک‌اند

| محل | وضعیت پیدا‌شده | مشکل |
|---|---|---|
| `Common/ServiceResult.cs` | فقط `isSuccess`، `error` و `statusCode` | کد پایدار و شناسهٔ پیگیری ندارد |
| `Api/Extensions/ActionResultExtensions.cs` | پاسخ `ServiceResult` را با همان کد HTTP برمی‌گرداند | متن انگلیسی مستقیم به فرانت می‌رسد |
| `Api/Program.cs` | `UseExceptionHandler`، میان‌افزار خطا و ProblemDetails وجود ندارد | خطای پیش‌بینی‌نشده پاسخ ۵۰۰ بدون قالب می‌دهد و ثبت متمرکز ندارد |
| کنترلرها (۳۷ فایل) | حدود ۱۷۰ بار `Unauthorized()`، چند `NotFound()`، و ۲۰ پاسخ ناشناس `new { isSuccess, error }` | چهار قالب پاسخ متفاوت؛ `Unauthorized()` و `NotFound()` به ProblemDetails پیش‌فرض تبدیل می‌شوند و فرانت متنی از آن‌ها نمی‌خواند |
| خطای اتصال مدل (`[ApiController]`) | ValidationProblemDetails انگلیسی با `status: 400` | فرانت فقط «انجام نشد» نشان می‌دهد و علت معلوم نیست |
| ۴۰۱ و ۴۰۳ مسیرهای `[Authorize]`، ۴۰۴ مسیر ناموجود، ۴۰۵، ۴۱۵ | پاسخ بدون بدنه | قالب مشترک ندارد |
| `Api/Extensions/GuestAccess.cs` | JSON دستی با متن انگلیسی | کد پایدار ندارد |
| `Api/Extensions/RateLimitingSetup.cs` | JSON دستی؛ `Retry-After` همیشه بیشترین پنجره است، نه زمان واقعی | برای فرم عمومی با پنجرهٔ ۱۰ دقیقه‌ای عدد نادرست می‌دهد |
| `Api/Hubs/ClassroomHub*.cs` | ۵۸ نقطهٔ `HubException` با متن انگلیسی؛ بیشتر پیام‌ها از `result.Error` | خطای غیر Hub فقط «An unexpected error occurred invoking…» به کلاینت می‌رساند و ثبت متمرکز ندارد |
| `Api/Hubs/NotificationsHub.cs` | بدون متد قابل فراخوانی پرخطر | نیازی به تغییر رفتار ندارد |
| سرویس‌های پس‌زمینه | همه `try/catch` و ثبت در لاگ دارند | در `NotificationDeliveryHostedService` و `SessionStartReminderHostedService` هر `OperationCanceledException` از حلقه بیرون می‌زند، حتی اگر از خاموش‌شدن برنامه نباشد؛ این کار کل API را متوقف می‌کند |
| `DomainException` (۳۸۰ نقطهٔ throw) | حدود ۱۰۰ `catch` در هندلرها | هر هندلری که catch ندارد پاسخ ۵۰۰ می‌دهد، در حالی که این خطا قانون کسب‌وکار است |
| `DbUpdateException` | شش `catch` که هر خطای پایگاه داده را «تکراری» می‌نامند | قطع پایگاه داده یا خطای کلید خارجی هم «قبلاً ثبت شده» نشان داده می‌شود؛ بقیهٔ مسیرها ۵۰۰ می‌دهند |
| کلیدهای یکتا (۳۸ ایندکس) | بسیاری فقط پیش‌بررسی دارند | در رقابت هم‌زمان خطای خام ۵۰۰ می‌دهند |
| کلیدهای خارجی `Restrict` (۴۰ مورد) | پیام مشخصی ندارند | حذف رکورد وابسته خطای خام ۵۰۰ می‌دهد |
| هم‌زمانی | توکن هم‌زمانی تعریف نشده، ولی `DbUpdateConcurrencyException` با تغییر ردیف حذف‌شده رخ می‌دهد | پاسخی برایش تعریف نشده |
| طول رشته روی PostgreSQL | فقط بخشی از ورودی‌ها در دامنه محدود شده‌اند | خطای `22001` روی PostgreSQL می‌دهد و روی SQLite تست‌ها دیده نمی‌شود |
| آپلود و فایل | چند `catch` برای `IOException`؛ `BadHttpRequestException` و `InvalidDataException` پوشش ندارند | حجم بیش از حد در سطح سرور پاسخ بی‌قالب می‌دهد |
| `BackupController` و `BackupCommandHandlers` | `Failed(ex.Message)` روی هر `Exception` | خروجی خام `pg_dump` و مسیرهای سرور به کاربر می‌رسد |
| `PostgresBackupService.LastAutoError` | متن خام خطا در تنظیمات ذخیره و در پنل نمایش داده می‌شود | نشت متن فنی به مدیر |
| `KavenegarSmsSender` و `SmsError` | متن خام شبکه و ارائه‌دهنده در پنل درخواست‌ها نمایش داده می‌شود | نشت متن فنی به کارمند |
| ولیدیتورهای FluentValidation (۳۴ کلاس) | ثبت شده‌اند ولی رفتار MediatR برایشان نیست | همه کد مرده‌اند |
| پیام‌های هندلر و دامنه | حدود ۶۲۰ پیام یکتا، ۶۰ مورد فارسی و ۴۷ مورد با مقدار پویا | فرانت کلید پایدار برای ترجمه ندارد |

### فرانت‌اند

| محل | وضعیت پیدا‌شده | مشکل |
|---|---|---|
| `lib/useApi.ts` (`humanError`) | برای ۴۰۳، ۴۰۴ و ۴۲۹ پیام عمومی؛ بقیه را همان‌طور نشان می‌دهد | متن انگلیسی مانند `Class not found.` به کاربر فارسی‌زبان می‌رسد |
| `useApi().error` | برای هر خطای HTTP مقدار ثابت `"network"` | علت واقعی گم می‌شود |
| `lib/publicSite.ts` (`apiErrorOf`) | فقط `error` و `status` | خطای شبکه و تجزیه از هم جدا نیستند |
| `services/customBaseQuery.ts` | `data` پایان نشست یک رشتهٔ انگلیسی است | در لایهٔ نمایش خطر نشت دارد |
| `lib/session.ts`، `lib/tokenRefresh.ts` | درست؛ وضعیت را از روی ۴۰۱ و `WWW-Authenticate` می‌شناسند | باید هنگام تغییر قالب پاسخ حفظ شوند |
| `lib/fetchJson.ts`، `lib/serverApi.ts`، `lib/siteSettings.ts` | هر خطا را `null` می‌کنند و لاگ ندارند | در صفحات جزئیات، قطع API به ۴۰۴ تبدیل می‌شود |
| `lib/uploadWithProgress.ts` | متن فارسی ثابت با عدد وضعیت («خطای ۴۱۳») و چسباندن پیام سرور | عدد HTTP و متن خام نمایش داده می‌شود |
| `app/auth/**` | متن‌های `BFF proxy failed`، `Login proxy failed`، `Guest join failed` و ناسازگاری `message` و `error` | متن فنی انگلیسی و بدون لاگ |
| `app/auth/login/route.ts` | بدنهٔ پاسخ بک‌اند را همان‌طور برمی‌گرداند | فرم ورود هر خطایی را «رمز اشتباه است» نشان می‌دهد، حتی قطع سرور |
| `fetch` مستقیم | ۲۰ نقطهٔ سمت مرورگر، از جمله `app/account/password`، `LoginForm`، `JoinClient`، `VerifyClient`، `useClassRecorder`، `PreJoin`، `SyncedMedia` | هرکدام منطق خودشان را دارند؛ `VerifyClient` خطای سرور را «پیدا نشد» نشان می‌دهد |
| `app/dashboard/backup/page.tsx` | XHR جدا، عددهای وضعیت در منطق، نمایش `json.error` و `lastAutoError` | متن خام نمایش داده می‌شود |
| `components/classroom/SyncedMedia.tsx` | «خطای ${status}» | عدد HTTP نمایش داده می‌شود |
| `hooks/useClassroomHub.ts`، `lib/roomCapacity.ts` | تطبیق regex روی متن انگلیسی و نمایش مستقیم `err.message` | متن‌هایی مانند «An unexpected error occurred invoking…» یا پیام انگلیسی هاب به کاربر می‌رسد |
| `components/classroom/ClassroomRoom.tsx` (`hubError`) | حذف پیشوند و نمایش بقیهٔ متن | متن انگلیسی به کاربر می‌رسد |
| `lib/liveSession.ts` | نمایش `res.error` و `err.data.error` | متن انگلیسی به کاربر می‌رسد |
| `hooks/useClassRecorder.ts`، `lib/media/classroomMedia.ts` | منطق جدا روی عدد وضعیت؛ پیام‌های سخت‌کد | مسیر مشترک ندارند |
| فرم‌ها (`ContactClient`، `PlacementRequestClient`، `password`، `quizzes`، `SubmissionDrawer`) | `err.message` یا `data.error` را نمایش می‌دهند؛ تطبیق متن `Current password is incorrect.` | متن انگلیسی و وابستگی به جمله |
| `ErrorNote` (۵۷ کاربرد) | فقط متن ثابت «بارگذاری نشد» | علت واقعی معلوم نمی‌شود |
| مرز خطا | `error.tsx`، `global-error.tsx` و `not-found.tsx` وجود ندارد | صفحهٔ پیش‌فرض Next با متن انگلیسی و عدد ۴۰۴ یا ۵۰۰ نمایش داده می‌شود |

## ۲. تصمیم‌ها

- **قالب پاسخ حفظ شد.** همهٔ فرانت با `isSuccess`، `error` و `statusCode` کار می‌کند، پس همین قالب با فیلدهای `code`، `args`، `fieldErrors` و `traceId` گسترش یافت و ProblemDetails به کاربر نمی‌رسد.
- **کلید پایدار از روی جملهٔ انگلیسی ساخته می‌شود.** ۱۱۰۰ نقطهٔ پیام مستقیماً بازنویسی نشد؛ این روش مانند `msgid` در gettext است: جملهٔ انگلیسی با حذف عددها به کلید تبدیل و عددها در `args` فرستاده می‌شوند. پیامی که ترجمه نداشته باشد پیام عمومی نشان می‌دهد.
- **پیام‌های بک‌اند انگلیسی‌اند.** ترجمهٔ فارسی و انگلیسی فقط در `FrontEnd/lib/i18n/dict/errors.ts` است.
- **فرانت متن خام سرور را نمایش نمی‌دهد.** اگر کلید پیدا نشود، پیام عمومی متناسب با نوع خطا نشان داده می‌شود.

## ۳. پیاده‌سازی

### بک‌اند

- **قالب مشترک:** `Common/ServiceResult.cs` فیلدهای `code`، `args`، `fieldErrors` و `traceId` را دارد و `Common/ErrorCatalog.cs` کلید را از روی جملهٔ انگلیسی می‌سازد.
- **خطای پیش‌بینی‌نشده:** `Api/Errors/ApiExceptionHandler.cs` همهٔ exceptionها را می‌گیرد، با `TraceId` در لاگ ثبت می‌کند و پاسخ امن می‌دهد. نگاشت exception به پاسخ در `Api/Errors/ExceptionMapper.cs` است و HTTP و SignalR از همین یک نگاشت استفاده می‌کنند.
- **پاسخ‌های بی‌بدنه و ProblemDetails:** `Api/Errors/ApiErrorResponses.cs` برای ۴۰۱، ۴۰۳، ۴۰۴، ۴۰۵، `Unauthorized()`، `NotFound()` و خطای اتصال مدل همان قالب را برمی‌گرداند.
- **پایگاه داده:** `Infrastructure/Persistence/DatabaseErrorMapper.cs` تنها محل خواندن خطای پایگاه داده است: کلید یکتا، کلید خارجی، هم‌زمانی، طول رشته، بن‌بست و قطع اتصال. شش `catch` قبلی فقط برای کلید یکتا فعال می‌مانند و بقیهٔ خطاها به نگاشت مرکزی می‌روند.
- **SignalR:** `Api/Hubs/HubErrorFilter.cs` قالب پاسخ را به‌صورت JSON داخل `HubException` می‌فرستد.
- **ولیدیتورها روشن شدند:** `Application/Common/ValidationBehavior.cs` آن‌ها را پیش از هندلر اجرا می‌کند. قواعد ظرفیت، گزینه‌های پرسش، تاریخ ترم و طول گذرواژه با قواعد دامنه مقایسه شدند و تناقضی پیدا نشد. فقط این چهار مورد بررسی شدند؛ مقایسهٔ کامل هر ولیدیتور با ورودی واقعی فرانت انجام نشده است.
- **متن فنی حذف شد:** پیام‌های بک‌آپ و پیامک جملهٔ ثابت شدند و خروجی ابزارها فقط در لاگ می‌ماند. فیلد `smsError` در پاسخ API به `smsErrorCode` تغییر کرد و `lastAutoErrorCode` اضافه شد.
- **پیام‌های فارسی بک‌اند** به انگلیسی تبدیل شدند و ترجمه‌شان در فرهنگ لغت فرانت است.
- **سرویس‌های پس‌زمینه:** در `NotificationDeliveryHostedService` لغو عملیات فقط هنگام خاموش‌شدن برنامه حلقه را متوقف می‌کند.

### فرانت‌اند

- **مسیر مشترک:** `lib/errors.ts` هر خطا را به یک `ApiFailure` تبدیل می‌کند و `errorText()` جملهٔ قابل نمایش را می‌سازد. این نوع داده متن سرور را نگه نمی‌دارد.
- **ترجمه‌ها:** `lib/i18n/dict/errors.ts` فارسی و انگلیسی همهٔ کلیدها، نام فیلدها و قواعد اعتبارسنجی را دارد.
- **کلاینت‌ها:** `useApi`، `useAction`، آپلود، دانلود، `liveSession`، هاب کلاس، فرم‌های ورود، گذرواژه، تماس، تعیین سطح و پیوستن مهمان، صفحهٔ بک‌آپ و استعلام گواهی به این مسیر وصل شدند.
- **`ErrorNote`** در ۵۳ محل علت واقعی خطا را نشان می‌دهد.
- **مرز خطا:** `app/error.tsx`، `app/dashboard/error.tsx`، `app/global-error.tsx` و `app/not-found.tsx` اضافه شدند.
- **مسیرهای `/auth`:** خطای BFF، ورود و پیوستن مهمان با `lib/routeFailure.ts` و شناسهٔ پیگیری ثبت می‌شوند.
- **صفحات جزئیات عمومی:** `serverGetRecord` فقط برای پاسخ «پیدا نشد» صفحهٔ ۴۰۴ می‌دهد و قطع API به مرز خطا می‌رود.

## ۴. وضعیت راستی‌آزمایی

کاربر در میانهٔ کار خواست تست و بیلد متوقف شود. بنابراین وضعیت نهایی این است:

- **بیلد بک‌اند:** آخرین کد بک‌اند هنگام شروع اجرای تست‌ها کامپایل شد. پس از آن فقط انتظارات دو فایل تست تغییر کرد.
- **تست‌های بک‌اند:** تنها اجرا، پیش از پایان، در دقیقهٔ ۱۰ با سقف زمانی خود من قطع شد و شش خطا نشان داد. هیچ‌کدام پس از اصلاح دوباره اجرا نشده‌اند:
  - `Placement_request_is_kept_when_sms_fails`، `Restore_needs_the_confirmation_word_and_a_real_full_backup` و `Restore_unpacks_a_valid_backup_and_refuses_tampered_or_escaping_ones`: انتظار تست با رفتار تازه به‌روز شد.
  - `P089_Frontend_i18n_smoke_script_exists_and_passes`: احتمالاً به این دلیل شکست که هنگام اجرا فرهنگ لغت تازه ساخته شده ولی هنوز به `messages.ts` وصل نشده بود.
  - `P021_Generate_mine_skips_classes_without_schedule`: علت قطعی پیدا نشد. احتمال می‌رود تداخل زمان برنامهٔ استاد در خود تست باشد، ولی ثابت نشده است.
  - `P092_Throwaway_postgres_pg_restore_drill_recovers_marker`: علت معلوم نیست. این تست اسکریپت Docker را اجرا می‌کند و در همان لحظهٔ قطع اجرا شکست.
- **بیلد و نوع‌سنجی فرانت:** انجام نشده است.
- **آزمایش در مرورگر:** انجام نشده است.
- **تست‌های تازه:** تست اجباری برای exception پیش‌بینی‌نشده، نقض قید پایگاه داده و کنترل ترجمهٔ پیام‌های تازه نوشته نشده است.
- **PostgreSQL:** نگاشت خطاهای PostgreSQL اجرا نشده و فقط از روی کد نوشته شده است.
- **خطاهای رندر سمت مرورگر:** فقط در کنسول مرورگر ثبت می‌شوند و به لاگ سرور نمی‌رسند.
