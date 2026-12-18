using LanguageInstitute.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LanguageInstitute.Infrastructure.Persistence;

/// <summary>
/// Starting content for the site settings screens. Each table is seeded only while it is empty, so anything the
/// director edits or deletes stays that way. The default theme uses TOBE International Blue,
/// the announcement bar starts hidden, and in Production
/// the FAQ answers start as drafts until someone publishes them from /dashboard/faqs.
/// </summary>
internal static class SiteContentSeed
{
    private static readonly (string Question, string Answer)[] Faqs =
    [
        ("کلاس‌ها حضوری است یا آنلاین؟",
            "همهٔ کلاس‌ها آنلاین و زنده‌اند: استاد و هم‌کلاسی‌ها را می‌بینید، با هم حرف می‌زنید و روی وایت‌برد کار می‌کنید. با کامپیوتر، تبلت یا گوشی می‌توانید وارد کلاس شوید."),
        ("هر کلاس چند نفر است؟",
            "حداکثر ۱۰ نفر. کلاس‌ها را کوچک نگه می‌داریم تا هر زبان‌آموز در هر جلسه فرصت صحبت کردن داشته باشد."),
        ("سطح زبانم را نمی‌دانم؛ از کجا شروع کنم؟",
            "درخواست تعیین سطح رایگان بدهید. همکاران ما تماس می‌گیرند و یک آزمون کوتاه شفاهی و کتبی هماهنگ می‌کنند؛ بعد کلاس هم‌سطح با ساعت مناسب شما پیشنهاد می‌شود."),
        ("گواهی پایان دوره می‌دهید؟",
            "بله. هر گواهی کد سریال دارد و هر کسی، مثلاً کارفرمای شما، می‌تواند آن را در صفحهٔ «استعلام گواهی» بررسی کند."),
        ("برای کلاس آنلاین چه چیزهایی لازم است؟",
            "اینترنت پایدار، یک مرورگر به‌روز (Chrome، Edge، Firefox یا Safari)، میکروفون و ترجیحاً هدفون. نصب برنامهٔ جداگانه لازم نیست."),
        ("شهریه را چطور پرداخت کنم؟",
            "پس از ثبت‌نام، فاکتور در پنل زبان‌آموز صادر می‌شود و همکاران پذیرش راه‌های پرداخت را اعلام می‌کنند."),
        ("چه زبان‌هایی آموزش داده می‌شود؟",
            "فهرست به‌روز دوره‌ها و سطح‌ها در صفحهٔ «دوره‌ها» است؛ کلاس‌های باز این ترم را هم در «برنامهٔ کلاس‌ها» ببینید."),
    ];

    public static async Task SeedAsync(AppDbContext db, IHostEnvironment env, ILogger logger)
    {
        if (!await db.ThemeSettings.IgnoreQueryFilters().AnyAsync())
        {
            db.ThemeSettings.Add(ThemeSetting.Create("اصلی", ThemeSetting.DefaultPalette, currentUserId: null,
                typography: new ThemeTypography(ThemeTextSizes.Custom, 16, ThemeTextSizes.Custom, 34, 400, 700)));
            await db.SaveChangesAsync();
            logger.LogInformation("Seeded default site theme");
        }

        if (!await db.AnnouncementBars.IgnoreQueryFilters().AnyAsync())
        {
            var bar = AnnouncementBar.Create(
                "تعیین سطح رایگان است؛ کمتر از دو دقیقه درخواست بدهید",
                "Free placement test — request it in under two minutes",
                "/placement-request",
                AnnouncementBar.DefaultBackgroundColor,
                AnnouncementBar.DefaultTextColor,
                heightPx: 40,
                startsAt: null,
                endsAt: null,
                displayOrder: 0,
                currentUserId: null);
            bar.SetActive(false);
            db.AnnouncementBars.Add(bar);
            await db.SaveChangesAsync();
            logger.LogInformation("Seeded a hidden announcement bar");
        }

        if (!await db.Faqs.IgnoreQueryFilters().AnyAsync())
        {
            var publish = !env.IsProduction();
            for (var i = 0; i < Faqs.Length; i++)
            {
                var faq = Faq.Create(Faqs[i].Question, Faqs[i].Answer, i + 1, currentUserId: null);
                if (!publish)
                    faq.SetActive(false);
                db.Faqs.Add(faq);
            }
            await db.SaveChangesAsync();
            logger.LogInformation("Seeded {Count} FAQs ({State})", Faqs.Length, publish ? "published" : "drafts");
        }

        // Sample inbox rows only for local development; real requests come from the public form.
        if (env.IsDevelopment() && !await db.ContactRequests.IgnoreQueryFilters().AnyAsync())
        {
            db.ContactRequests.Add(ContactRequest.Create(
                "نیلوفر", "رحیمی", "09120000001", null, "تهران", "عصرها بعد از ۱۷",
                "برای دخترم که ۱۲ سال دارد دنبال کلاس مکالمهٔ انگلیسی هستم. کلاس کودکان آنلاین هم دارید؟", null));
            db.ContactRequests.Add(ContactRequest.Create(
                "محمد", "کاظمی", "09120000002", "m.kazemi@example.com", "شیراز", "صبح‌ها",
                "تا سه ماه دیگر آزمون آیلتس دارم؛ کلاس فشرده یا خصوصی دارید؟", null));
            var reviewed = ContactRequest.Create(
                "الناز", "شجاعی", "09120000003", null, "کرج", "شب‌ها", "ترم بعد کی شروع می‌شود؟", null);
            reviewed.SetReview(true, "تماس گرفتم؛ لینک برنامهٔ کلاس‌ها را فرستادم.", currentUserId: null);
            db.ContactRequests.Add(reviewed);
            await db.SaveChangesAsync();
            logger.LogInformation("Seeded sample contact requests (Development)");
        }
    }
}
