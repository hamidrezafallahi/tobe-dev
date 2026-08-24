# برنامهٔ اجرایی SEO فرانت

> وضعیت: برنامهٔ کنترل‌شده برای ارتقای SEO، بدون تغییر در منطق دامنه و جریان‌های احراز هویت
> تاریخ تدوین: 2026-08-24
> منبع محصول: `PRODUCT.md` · `DOMAIN.md` · `ROADMAP.md`
> گزارش اجرا: `SEO_WORKLOG.md`

## 0) اصل راهبردی

این پروژه یک سامانهٔ عملیاتی آموزشگاه زبان است، نه وبلاگ یا marketplace. SEO باید برای جذب مخاطب مناسب آموزشگاه، اعتمادسازی و کشف محتوای آموزشی عمومی کار کند؛ نه اینکه صفحات خصوصی، کلاس زنده، دادهٔ دانش‌آموز یا داشبورد را ایندکس کند.

قیدهای همهٔ فازها:

- هیچ تغییر در API، مدل دامنه، AuthZ، SignalR، WebRTC، پرداخت یا جریان ثبت‌نام داخلی.
- صفحات پشت login، داشبورد، کلاس زنده، preflight، ابزارهای developer و محتوای کلاسی خصوصی: `noindex` و خارج از sitemap.
- canonical، hreflang و URL عمومی فقط بر مبنای origin رسمی production؛ localhost و staging هرگز canonical تولیدی نشوند.
- هر فاز باید با build فرانت، تست route و یک گزارش شواهدی بسته شود.
- متن فارسی طبیعی و مفید؛ keyword stuffing، صفحات مشابه انبوه، محتوای ساختگی و لینک‌سازی غیرواقعی ممنوع.

## 1) وضعیت پایه و شکاف‌های کشف‌شده

| حوزه | وضعیت فعلی | پیامد |
|------|------------|-------|
| Metadata | فقط metadata عمومی در `app/layout.tsx` | title/description صفحات با intentهای مختلف تفکیک نشده‌اند |
| Sitemap | فایل یا route اختصاصی پیدا نشد | کشف URLهای عمومی به موتور جستجو وابسته به crawl است |
| Robots | فایل یا route اختصاصی پیدا نشد | کنترل صریح crawl و ارجاع sitemap وجود ندارد |
| Canonical | پیدا نشد | ریسک duplicate URL و ابهام origin |
| hreflang | locale در client ذخیره می‌شود، URL locale وجود ندارد | نباید فعلاً hreflang جعلی تولید شود |
| Structured data | JSON-LD یا schema.org پیدا نشد | فرصت `EducationalOrganization`, `Course`, `Article`, `BreadcrumbList` استفاده نشده |
| محتوای عمومی | خانه، schedule، grammar، library، verify | هستهٔ مناسب برای SEO وجود دارد اما معماری محتوا نیازمند قرارداد است |
| صفحات خصوصی | dashboard و classroom | باید از index و sitemap خارج بمانند |
| سنجش | Search Console/Analytics در repo ثبت نشده | baseline و attribution قابل اثبات نیست |
| رسانه | وجود تصاویر/assetهای عمومی باید route‌به‌route بررسی شود | فرصت image SEO و performance هنوز اندازه‌گیری نشده |

## 2) معماری هدف SEO

### خوشه‌های URL عمومی

- `/` — برند، وعدهٔ اصلی و CTA ثبت‌نام/مشاوره
- `/schedule` — برنامه و زمان‌بندی قابل مشاهدهٔ عمومی
- `/grammar` و `/grammar/[slug]` — محتوای آموزشی منتشرشده
- `/library` — کتابخانهٔ عمومی فقط در حد محتوای مجاز
- `/verify` — تأیید عمومی گواهی و اعتماد
- صفحات عمومی آینده، فقط با owner محتوا، intent، canonical و معیار موفقیت مشخص

### URLهای غیرقابل ایندکس

- `/dashboard/**`
- `/classroom/**`
- `/account/**`
- `/auth/**`
- `/api/**` و BFF routeها
- previewها و ابزارهای داخلی
- صفحات خطا، query stateهای غیرضروری و نتایج خصوصی

## 3) فازها

### SEO-00 — قرارداد، baseline و کنترل scope

**وضعیت:** Open

**خروجی:** inventory مسیرها، مالکیت محتوا، origin رسمی، robots policy، تعریف conversionها.

**کارها:**

- تعیین `PUBLIC_SITE_ORIGIN` برای production و روش امن تزریق آن.
- فهرست routeهای public/private با status مورد انتظار.
- تعریف intent هر صفحه: برند، برنامه، آموزش، اعتماد.
- ثبت conversionهای قابل اندازه‌گیری: کلیک ورود، تماس/ثبت‌نام، مشاهده برنامه، باز شدن محتوای گرامر، verify certificate.
- baseline از Search Console، Core Web Vitals و crawl قبل از تغییر.

**معیار پذیرش:** سند inventory و owner هر URL موجود؛ هیچ URL خصوصی در public list نباشد.

**عدم انجام:** keyword list بدون هدف کسب‌وکار، خرید backlink، تغییر منطق ثبت‌نام.

### SEO-01 — Technical foundation

**وابستگی:** SEO-00
**وضعیت:** Open

**خروجی:** `sitemap.xml`، `robots.txt`، canonical و metadata پایه با رفتار محیطی مشخص.

**کارها:**

- ساخت sitemap فقط از URLهای public و پایدار؛ حذف routeهای خصوصی، queryهای تکراری و draftها.
- ساخت robots با allow عمومی، disallow مسیرهای خصوصی و ارجاع به sitemap رسمی.
- canonical مطلق و پایدار برای هر صفحهٔ public.
- تعیین title، description، Open Graph و Twitter metadata برای routeهای اصلی.
- مدیریت status/redirect/canonical برای slugهای grammar.
- بررسی trailing slash، حروف فارسی/انگلیسی، URL encoding و duplicate query.

**معیار پذیرش:** همهٔ routeهای public یک canonical درست دارند؛ sitemap فقط URLهای 200 و قابل ایندکس دارد؛ private routeها noindex و خارج sitemap هستند.

### SEO-02 — معماری اطلاعات، internal linking و crawl budget

**وابستگی:** SEO-01
**وضعیت:** Open

**خروجی:** گراف لینک داخلی قابل خزیدن و breadcrumb منطقی.

**کارها:**

- لینک‌سازی معنادار بین خانه، schedule، grammar، library و verify.
- nav و footer با anchor text طبیعی و پایدار.
- breadcrumb برای grammar detail و صفحات سلسله‌مراتبی.
- جلوگیری از orphan page و لینک به draft/محتوای خصوصی.
- کنترل pagination، filter و query state تا صفحات کم‌ارزش index نشوند.
- تست keyboard/focus و mobile tap target هم‌زمان با لینک‌سازی.

**معیار پذیرش:** هر public page از حداقل یک مسیر داخلی قابل رسیدن است؛ هیچ لینک عمومی به 404/redirect زنجیره‌ای/صفحهٔ private ندارد.

### SEO-03 — محتوای قابل رتبه‌گیری و E-E-A-T

**وابستگی:** SEO-02
**وضعیت:** Open

**خروجی:** brief و template محتوا، نه تولید انبوه متن.

**کارها:**

- برای هر صفحه یک search intent، مخاطب، promise، CTA و owner ثبت شود.
- grammar detail دارای عنوان دقیق، خلاصه، سطح CEFR، مثال معتبر، تاریخ به‌روزرسانی و لینک به محتوای مرتبط باشد.
- schedule دارای اطلاعات واقعی و قابل فهم باشد؛ اطلاعات ساختگی یا وعدهٔ ظرفیت غیرواقعی ممنوع.
- صفحات اعتماد: معرفی مؤسسه، روش آموزشی، سطح‌بندی، کلاس زنده و verify فقط در حد ادعای قابل اثبات.
- صفحهٔ تماس/مکان/ساعات کاری فقط با دادهٔ واقعی و تصمیم محصول اضافه شود.
- canonical و noindex برای draft، محتوای تکراری و صفحات شخصی.

**معیار پذیرش:** هر صفحهٔ محتوایی reviewer، تاریخ بازبینی و CTA مشخص دارد؛ محتوای کم‌ارزش یا duplicate منتشر نمی‌شود.

### SEO-04 — Structured data و rich result hygiene

**وابستگی:** SEO-03
**وضعیت:** Open

**خروجی:** JSON-LD محدود و منطبق با محتوای قابل مشاهده.

**اولویت schema:**

- `EducationalOrganization` یا `Organization` در خانه، فقط با اطلاعات واقعی.
- `BreadcrumbList` برای مسیرهای سلسله‌مراتبی.
- `Article` برای grammar content، فقط وقتی نویسنده/تاریخ/محتوا واقعاً وجود دارد.
- `Course` فقط برای دورهٔ عمومی قابل مشاهده، نه کلاس خصوصی یا دادهٔ عملیاتی.
- `WebSite` و `SearchAction` فقط اگر جستجوی عمومی واقعی وجود داشته باشد.

**قواعد:** schema را برای رتبه‌گیری مصنوعی اضافه نکن؛ محتوای JSON-LD باید با متن و UI یکی باشد؛ `FAQPage`، review و rating بدون دادهٔ واقعی ممنوع.

**معیار پذیرش:** validation بدون error؛ هیچ schema ادعای تأییدنشده ندارد؛ structured data در private routeها خروجی نمی‌دهد.

### SEO-05 — Performance، image و mobile search experience

**وابستگی:** SEO-01 و UI-03
**وضعیت:** Open

**خروجی:** baseline و بهبود قابل اندازه‌گیری Core Web Vitals.

**کارها:**

- اندازه‌گیری LCP، INP، CLS در mobile و desktop برای routeهای public.
- بهینه‌سازی تصویر hero و تصاویر library با ابعاد ثابت، فرمت مناسب و alt توصیفی.
- حذف JS غیرضروری از صفحات public؛ حفظ lazy loading برای media پایین fold.
- بررسی font loading، contrast، tap target، viewport و overflow.
- بودجهٔ عملکردی پیشنهادی: بدون layout shift محسوس؛ LCP خوب در دادهٔ واقعی CrUX/field هدف‌گذاری شود، نه صرفاً Lighthouse آزمایشگاهی.

**معیار پذیرش:** گزارش قبل/بعد با URL، دستگاه، تاریخ و ابزار؛ هیچ بهبود ظاهری باعث regression در accessibility یا responsive نشود.

### SEO-06 — اندازه‌گیری، انتشار و یادگیری

**وابستگی:** SEO-01 تا SEO-05
**وضعیت:** Open

**خروجی:** داشبورد/گزارش ماهانهٔ قابل تکرار.

**کارها:**

- اتصال Search Console به origin رسمی و ثبت sitemap submission.
- ثبت query، page، impression، click، CTR و average position با بازهٔ ثابت.
- تعریف eventهای محدود برای CTAهای public، بدون جمع‌آوری دادهٔ حساس دانش‌آموز.
- پایش 404، redirect، index coverage، canonical conflict و security/manual action.
- مقایسهٔ قبل/بعد با پنجرهٔ زمانی کافی؛ تغییر titleها با تست کنترل‌شده.
- ثبت تصمیم‌ها، فرضیه‌ها و نتیجه در `SEO_WORKLOG.md`.

**معیار پذیرش:** گزارش ماهانه شامل دادهٔ خام/منبع، تغییرات، نتیجه و تصمیم بعدی باشد؛ تصمیم بر اساس حدس یا رتبهٔ یک روزه گرفته نشود.

### SEO-07 — نگهداری و حاکمیت

**وابستگی:** SEO-06
**وضعیت:** Open

**خروجی:** SEO به بخشی از release checklist تبدیل شود.

**کارها:**

- route جدید بدون metadata/canonical/index policy merge نشود.
- محتوای Grammar با lifecycle draft→publish و تاریخ بازبینی کنترل شود.
- تغییر origin، دامنه، locale یا redirect با checklist انجام شود.
- crawl smoke در CI یا pre-release برای sitemap/robots/metadata/links.
- بازبینی فصلی content decay، صفحات بدون کلیک و intentهای جدید.

**معیار پذیرش:** PR checklist SEO برای route و content؛ گزارش خطا و owner مشخص؛ صفحات stale یا orphan تصمیم‌گیری می‌شوند.

## 4) ترتیب اجرا و حلقهٔ بیلد

`SEO-00 → SEO-01 → SEO-02 → SEO-03 → SEO-04 → SEO-05 → SEO-06 → SEO-07`

برای هر فاز:

1. یک deliverable مشخص انتخاب شود.
2. تغییر فقط در scope همان فاز انجام شود.
3. `npm run build` در `FrontEnd` اجرا شود.
4. route/metadata/sitemap با تست هدف‌دار بررسی شود.
5. در صورت ارتباط، `npm run smoke:responsive` و `npm run smoke:a11y` اجرا شود.
6. شواهد و blockerها در `SEO_WORKLOG.md` ثبت شود.

## 5) شاخص‌های موفقیت

- **Technical:** sitemap سالم، robots درست، canonical conflict صفر، private URL indexed صفر.
- **Discovery:** رشد impression و indexed public pages با حفظ کیفیت.
- **Engagement:** CTR و کلیک CTA بر اساس intent هر صفحه، نه عدد کلی بی‌معنا.
- **Content:** grammar pages با update owner، CEFR واضح و لینک داخلی.
- **Performance:** بهبود field data و نبود regression در mobile/a11y.
- **Business:** افزایش ورودی باکیفیت به schedule، ثبت‌نام یا تماس؛ SEO به‌تنهایی معیار محصول نیست.

## 6) فهرست کارهای ممنوع یا خارج از scope

- ایندکس کردن dashboard، classroom، roster، invoice یا محتوای خصوصی.
- تولید صدها صفحه با تغییر نام شهر/سطح بدون ارزش مستقل.
- review/rating/FAQ جعلی.
- backlink خریداری‌شده یا شبکهٔ لینک.
- پنهان‌کردن متن برای موتور جستجو.
- تغییر API یا منطق احراز هویت به بهانهٔ SEO.
- ادعای «رتبهٔ اول» یا «کامل بودن سایت» بدون داده و تأیید محصول.
