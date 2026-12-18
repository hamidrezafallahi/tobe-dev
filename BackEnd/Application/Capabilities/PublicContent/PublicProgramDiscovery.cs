using LanguageInstitute.Application.Features.Billing;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Capabilities.PublicContent;

public sealed record CourseCatalogCard(int Id, string Name, string? Description, string Path);
public sealed record CourseOfferingCard(int Id, int CourseId, string Title, string Level, int SessionCount,
    int DurationMinutes, string DeliveryMode, string Format, int SeatsLeft, decimal? FeeAmount, string? FeeCurrency, string Path);

public sealed record ListPublishedPrograms(string? Language, int AfterId, int Limit)
    : IRequest<DiscoveryResult<DiscoveryPage<CourseCatalogCard>>>;
public sealed record ListPublishedProgramClasses(int CourseId, string? Level, int AfterId, int Limit)
    : IRequest<DiscoveryResult<DiscoveryPage<CourseOfferingCard>>>;

public sealed class ListPublishedProgramsHandler(IUnitOfWork db) : IRequestHandler<ListPublishedPrograms, DiscoveryResult<DiscoveryPage<CourseCatalogCard>>>
{
    public async Task<DiscoveryResult<DiscoveryPage<CourseCatalogCard>>> Handle(ListPublishedPrograms request, CancellationToken ct)
    {
        if (!DiscoveryRules.Page(request.AfterId, request.Limit) || !DiscoveryRules.Text(request.Language, 60))
            return DiscoveryRules.Invalid<DiscoveryPage<CourseCatalogCard>>();

        var rows = await db.Courses.AsNoTracking()
            .Where(c => c.IsActive && !c.IsDeleted && c.Id > request.AfterId)
            .OrderBy(c => c.Id)
            .Take(request.Limit + 1)
            .Select(c => new { c.Id, c.Name, c.Description })
            .ToListAsync(ct);

        return DiscoveryRules.PageOf(rows.Select(c => new CourseCatalogCard(
            c.Id,
            DiscoveryRules.Clip(c.Name, 200),
            c.Description,
            $"/courses/{c.Id}")).ToList(), request.Limit, c => c.Id);
    }
}

public sealed class ListPublishedProgramClassesHandler(IUnitOfWork db) : IRequestHandler<ListPublishedProgramClasses, DiscoveryResult<DiscoveryPage<CourseOfferingCard>>>
{
    public async Task<DiscoveryResult<DiscoveryPage<CourseOfferingCard>>> Handle(ListPublishedProgramClasses request, CancellationToken ct)
    {
        if (request.CourseId <= 0 || !DiscoveryRules.Page(request.AfterId, request.Limit) || !DiscoveryRules.Text(request.Level, 32))
            return DiscoveryRules.Invalid<DiscoveryPage<CourseOfferingCard>>();

        string? level = null;
        if (request.Level is not null)
        {
            if (!CefrLevels.TryNormalize(request.Level, out var canonical))
                return DiscoveryRules.Invalid<DiscoveryPage<CourseOfferingCard>>();
            level = canonical;
        }

        if (!await db.Courses.AsNoTracking().AnyAsync(c => c.Id == request.CourseId && c.IsActive && !c.IsDeleted, ct))
            return new(false, "not_found", null);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var query = db.Classes.AsNoTracking()
            .Include(c => c.Term)
            .Include(c => c.Teacher)
            .Include(c => c.Enrollments)
            .Where(c => c.CourseId == request.CourseId && c.Id > request.AfterId && c.IsActive && !c.IsDeleted
                && c.Term.Status != AcademicTermStatus.Closed && c.Term.EndDate >= today);

        if (level is not null)
            query = query.Where(c => c.Level == level);

        var rows = await query.OrderBy(c => c.Id).Take(request.Limit + 1).ToListAsync(ct);
        var cards = new List<CourseOfferingCard>();
        foreach (var row in rows.Take(request.Limit))
        {
            var active = row.Enrollments.Count(e => !e.IsDeleted && e.Status == EnrollmentStatus.Active);
            var seatsLeft = Math.Max(0, row.Capacity - active);
            if (seatsLeft <= 0) continue;
            var fee = await FeePlanResolver.ResolveAsync(db, row, ct);
            cards.Add(new(row.Id, request.CourseId, DiscoveryRules.Clip(row.Title, 200), row.Level, row.PlannedSessionCount,
                row.SessionDurationMinutes, row.DeliveryMode.ToString(), row.Format.ToString(), seatsLeft,
                fee.Amount, fee.Currency, $"/courses/{request.CourseId}#class-{row.Id}"));
        }

        return new(true, null, new(cards, rows.Count > request.Limit ? rows[request.Limit - 1].Id : null));
    }
}
