using LanguageInstitute.Application.Features.PublicSite;
using LanguageInstitute.Application.Features.Billing;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Capabilities.PublicContent;

public sealed record ProgramCatalogCard(int Id, string Name, string Language, string? Summary, string Path);
public sealed record ProgramOfferingCard(int Id, int ProgramId, string Title, string Level, int? SessionCount,
    int? DurationMinutes, string DeliveryMode, string Format, int SeatsLeft, decimal? FeeAmount, string? FeeCurrency, string Path);

public sealed record ListPublishedPrograms(string? Language, int AfterId, int Limit)
    : IRequest<DiscoveryResult<DiscoveryPage<ProgramCatalogCard>>>;
public sealed record ListPublishedProgramClasses(int ProgramId, string? Level, int AfterId, int Limit)
    : IRequest<DiscoveryResult<DiscoveryPage<ProgramOfferingCard>>>;

public sealed class ListPublishedProgramsHandler(IUnitOfWork db) : IRequestHandler<ListPublishedPrograms, DiscoveryResult<DiscoveryPage<ProgramCatalogCard>>>
{
    public async Task<DiscoveryResult<DiscoveryPage<ProgramCatalogCard>>> Handle(ListPublishedPrograms request, CancellationToken ct)
    {
        if (!DiscoveryRules.Page(request.AfterId, request.Limit) || !DiscoveryRules.Text(request.Language, 60))
            return DiscoveryRules.Invalid<DiscoveryPage<ProgramCatalogCard>>();
        var q = PublicProgramCatalog.Published(db).Where(p => p.Id > request.AfterId);
        var language = request.Language?.Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(language)) q = q.Where(p => p.PublicLanguage!.ToLower() == language);
        var rows = await q.OrderBy(p => p.Id).Take(request.Limit + 1)
            .Select(p => new { p.Id, p.Name, p.PublicLanguage, p.PublicShortDescription }).ToListAsync(ct);
        return DiscoveryRules.PageOf(rows.Select(p => new ProgramCatalogCard(p.Id, DiscoveryRules.Clip(p.Name, 200),
            p.PublicLanguage!, p.PublicShortDescription, $"/programs/{p.Id}")).ToList(), request.Limit, p => p.Id);
    }
}

public sealed class ListPublishedProgramClassesHandler(IUnitOfWork db) : IRequestHandler<ListPublishedProgramClasses, DiscoveryResult<DiscoveryPage<ProgramOfferingCard>>>
{
    public async Task<DiscoveryResult<DiscoveryPage<ProgramOfferingCard>>> Handle(ListPublishedProgramClasses request, CancellationToken ct)
    {
        if (request.ProgramId <= 0 || !DiscoveryRules.Page(request.AfterId, request.Limit) || !DiscoveryRules.Text(request.Level, 32))
            return DiscoveryRules.Invalid<DiscoveryPage<ProgramOfferingCard>>();
        string? level = null;
        if (request.Level is not null)
        {
            if (!CefrLevels.TryNormalize(request.Level, out var canonical))
                return DiscoveryRules.Invalid<DiscoveryPage<ProgramOfferingCard>>();
            level = canonical;
        }
        if (!await PublicProgramCatalog.Published(db).AnyAsync(p => p.Id == request.ProgramId, ct))
            return new(false, "not_found", null);
        var query = PublicProgramCatalog.OpenClasses(db, DateOnly.FromDateTime(DateTime.UtcNow))
            .Where(c => c.ProgramId == request.ProgramId && c.Id > request.AfterId);
        if (level is not null) query = query.Where(c => c.Level == level);
        var rows = await query.OrderBy(c => c.Id).Take(request.Limit + 1)
            .Select(c => new { Class = c, Active = c.Enrollments.Count(e => !e.IsDeleted && e.Status == EnrollmentStatus.Active) }).ToListAsync(ct);
        var cards = new List<ProgramOfferingCard>();
        foreach (var row in rows.Take(request.Limit))
        {
            var c = row.Class;
            var fee = await FeePlanResolver.ResolveAsync(db, c, ct);
            cards.Add(new(c.Id, request.ProgramId, DiscoveryRules.Clip(c.Title, 200), c.Level, c.PlannedSessionCount,
                c.SessionDurationMinutes, c.DeliveryMode.ToString(), c.Format.ToString(), Math.Max(0, c.Capacity - row.Active),
                fee.Amount, fee.Currency, $"/programs/{request.ProgramId}#class-{c.Id}"));
        }
        return new(true, null, new(cards, rows.Count > request.Limit ? cards[^1].Id : null));
    }
}
