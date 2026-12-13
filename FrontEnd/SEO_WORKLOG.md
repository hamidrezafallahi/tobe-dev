# گزارش کار SEO فرانت

> این فایل فقط شواهد اجرای فازهای SEO را ثبت می‌کند.
> برنامه و معیارهای کامل: `SEO_PHASES.md`

## وضعیت فعلی — 2026-08-24

| فاز | وضعیت | خلاصه |
|-----|--------|-------|
| SEO-00 قرارداد و baseline | **Done — audit** | inventory اولیه و مرزبندی public/private ثبت شد |
| SEO-01 Technical foundation | **Not started** | sitemap، robots، canonical و metadata route-level هنوز پیاده نشده‌اند |
| SEO-02 معماری لینک و crawl | **Not started** | نیازمند نقشهٔ لینک داخلی و کنترل query/pagination |
| SEO-03 محتوای قابل رتبه‌گیری | **Not started** | نیازمند brief، owner و lifecycle محتوای Grammar |
| SEO-04 Structured data | **Not started** | JSON-LD در repo پیدا نشد |
| SEO-05 Performance/mobile | **Partial baseline** | responsive smoke موجود است؛ benchmark معتبر Core Web Vitals هنوز ثبت نشده |
| SEO-06 Measurement | **Not started** | Search Console و event policy ثبت نشده |
| SEO-07 Governance | **Not started** | checklist release SEO هنوز ساخته نشده |

### ممیزی اولیه

- `app/layout.tsx` فقط title template و description عمومی دارد.
- فایل یا route اختصاصی `sitemap.xml` و `robots.txt` پیدا نشد.
- canonical، hreflang و JSON-LD در کد public پیدا نشد.
- routeهای public شناسایی‌شده: `/`, `/schedule`, `/grammar`, `/grammar/[slug]`, `/library`, `/verify`.
- routeهای private شامل `/dashboard/**`, `/classroom/**`, `/account/**`, `/auth/**` و API/BFF هستند و نباید index شوند.
- زبان فعلی در `html` با `fa`/`rtl` شروع می‌شود و locale در client storage مدیریت می‌شود؛ تا زمان URL locale واقعی، hreflang نباید اضافه شود.
- برنامه بر پایهٔ هویت واقعی محصول نوشته شد: آموزشگاه زبان عملیاتی با محتوای آموزشی عمومی محدود، نه marketplace یا وبلاگ انبوه.

### تصمیم‌ها

- SEO فازبه‌فاز و evidence-based اجرا می‌شود.
- ابتدا Technical foundation، سپس IA/content/schema، سپس performance و measurement.
- هیچ دادهٔ حساس دانش‌آموز، roster، کلاس زنده یا dashboard در telemetry یا index عمومی وارد نمی‌شود.
- هر فاز با build و تست route/metadata بسته می‌شود.

### Blockerهای فعلی

1. origin رسمی production در repo به‌صورت قطعی مشخص نشده است؛ قبل از canonical/sitemap باید تعیین شود.
2. Search Console و دادهٔ واقعی Core Web Vitals در محیط فعلی در دسترس نیست.
3. responsive smoke فعلی در login به `/fa/login` با 404 می‌رسد؛ قبل از استفاده به‌عنوان SEO/mobile gate باید harness یا قرارداد locale اصلاح شود.

### گام بعدی تاییدشده

اجرای `SEO-01`: تعیین origin امن و اضافه‌کردن sitemap/robots/canonical/metadata برای routeهای public، همراه با تست‌های route و جلوگیری از index شدن صفحات private.

---

## قالب ثبت هر فاز

```text
### YYYY-MM-DD — SEO-XX عنوان
- انجام‌شده:
- شواهد/تست:
- تصمیم یا trade-off:
- blocker:
- بعدی:
```

### PC-04D — Program catalog SEO
- Primary /programs navigation and detail canonical; dynamic sitemap and program JSON-LD.
- Reviewed runtime temporary redirect map, default empty. Retain source if target unavailable, mismatched ownership/language/level, or old open class remains. No irreversible redirect until reviewed PC-05/06 migration.
- Real isolated HTTP checks for 307, retained 200, sitemap exclusion, publication rollback and robots; schema and mobile browser regression. CI pending. Production crawl/indexing and Search Console not verified.
