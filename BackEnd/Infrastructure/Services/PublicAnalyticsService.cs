using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Infrastructure.Services;

public sealed class PublicAnalyticsService(AppDbContext db) : IPublicAnalyticsService
{
    private static readonly string[] Pages = ["home", "courses", "course", "teachers", "teacher", "articles", "article", "grammar", "lesson", "vocabulary", "schedule", "placement-request", "about", "faq", "contact", "library", "developers"];
    public async Task RecordAsync(string pageKind, string eventName, CancellationToken ct)
    {
        if (!Pages.Contains(pageKind, StringComparer.Ordinal) || eventName is not ("page_view" or "placement_request_completed" or "contact_request_completed" or "course_enquiry") ||
            eventName == "contact_request_completed" && pageKind != "contact" ||
            eventName == "placement_request_completed" && pageKind != "placement-request" || eventName == "course_enquiry" && pageKind != "course")
            throw new ArgumentException("Unknown public analytics event.");
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        var query = db.Set<PublicAnalyticsCounter>().Where(x => x.Day == day && x.PageKind == pageKind && x.Event == eventName);
        if (await query.ExecuteUpdateAsync(s => s.SetProperty(x => x.Count, x => x.Count + 1), ct) != 0) return;
        var row = new PublicAnalyticsCounter { Day = day, PageKind = pageKind, Event = eventName, Count = 1 };
        db.Add(row);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            db.Entry(row).State = EntityState.Detached;
            if (await query.ExecuteUpdateAsync(s => s.SetProperty(x => x.Count, x => x.Count + 1), ct) == 0) throw;
        }
    }

    public async Task<object> SummaryAsync(int days, CancellationToken ct)
    {
        if (days is < 1 or > 90) throw new ArgumentException("Days must be 1–90.");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var from = today.AddDays(1 - days);
        var previous = from.AddDays(-days);
        var rows = await db.Set<PublicAnalyticsCounter>().AsNoTracking().Where(x => x.Day >= previous && x.Day <= today).ToListAsync(ct);
        return new { from, toExclusive = today.AddDays(1), timeZone = "UTC",
            totals = rows.Where(x => x.Day >= from).GroupBy(x => x.Event).Select(x => new { eventName = x.Key, count = x.Sum(v => v.Count) }),
            previousTotals = rows.Where(x => x.Day < from).GroupBy(x => x.Event).Select(x => new { eventName = x.Key, count = x.Sum(v => v.Count) }),
            daily = rows.Where(x => x.Day >= from).GroupBy(x => x.Day).OrderBy(x => x.Key).Select(x => new { day = x.Key, views = x.Where(v => v.Event == "page_view").Sum(v => v.Count), conversions = x.Where(v => v.Event != "page_view").Sum(v => v.Count) }) };
    }
}
