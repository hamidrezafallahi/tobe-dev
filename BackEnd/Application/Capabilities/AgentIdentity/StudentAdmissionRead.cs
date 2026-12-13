using LanguageInstitute.Application.Capabilities.PublicContent;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Capabilities.AgentIdentity;

// Internal owner-specific projections. UserId is derived from validated delegation by the transport;
// never bind these requests to an MCP argument. No answers, contact fields, notes or roster data.
public sealed record PlacementOption(int Id, string Title, string LevelScale);
public sealed record OwnPlacementAttempt(int Id, int TestId, string TestTitle, DateTime StartedAt,
    DateTime? CompletedAt, int? RawScore, int? TotalQuestions, string? RecommendedLevel);
public sealed record OwnEnrollment(int Id, int ClassId, string ClassTitle, string Status, DateTime EnrolledAt);
public sealed record OwnWaitlistEntry(int Id, int ClassId, string ClassTitle, string StoredStatus,
    int Position, DateTime QueuedAt, DateTime? ExpiresAt, bool OfferExpired);

public sealed record ListAgentPlacementOptions(int AfterId, int Limit)
    : IRequest<DiscoveryResult<DiscoveryPage<PlacementOption>>>;
public sealed record ListOwnAgentPlacementAttempts(int UserId, int AfterId, int Limit)
    : IRequest<DiscoveryResult<DiscoveryPage<OwnPlacementAttempt>>>;
public sealed record ListOwnAgentEnrollments(int UserId, int AfterId, int Limit)
    : IRequest<DiscoveryResult<DiscoveryPage<OwnEnrollment>>>;
public sealed record ListOwnAgentWaitlist(int UserId, int AfterId, int Limit)
    : IRequest<DiscoveryResult<DiscoveryPage<OwnWaitlistEntry>>>;

public sealed class ListAgentPlacementOptionsHandler(IUnitOfWork db)
    : IRequestHandler<ListAgentPlacementOptions, DiscoveryResult<DiscoveryPage<PlacementOption>>>
{
    public async Task<DiscoveryResult<DiscoveryPage<PlacementOption>>> Handle(ListAgentPlacementOptions request, CancellationToken ct)
    {
        if (!DiscoveryRules.Page(request.AfterId, request.Limit))
            return DiscoveryRules.Invalid<DiscoveryPage<PlacementOption>>();
        var rows = await db.PlacementTests.AsNoTracking()
            .Where(t => t.IsPublished && !t.IsDeleted && t.Id > request.AfterId)
            .OrderBy(t => t.Id).Take(request.Limit + 1)
            .Select(t => new PlacementOption(t.Id, t.Title, t.LevelScale)).ToListAsync(ct);
        return DiscoveryRules.PageOf(rows, request.Limit, t => t.Id);
    }
}

public sealed class ListOwnAgentPlacementAttemptsHandler(IUnitOfWork db)
    : IRequestHandler<ListOwnAgentPlacementAttempts, DiscoveryResult<DiscoveryPage<OwnPlacementAttempt>>>
{
    public async Task<DiscoveryResult<DiscoveryPage<OwnPlacementAttempt>>> Handle(ListOwnAgentPlacementAttempts request, CancellationToken ct)
    {
        if (request.UserId <= 0 || !DiscoveryRules.Page(request.AfterId, request.Limit))
            return DiscoveryRules.Invalid<DiscoveryPage<OwnPlacementAttempt>>();
        var rows = await db.PlacementAttempts.AsNoTracking()
            .Where(a => !a.IsDeleted && a.UserId == request.UserId && a.Id > request.AfterId)
            .OrderBy(a => a.Id).Take(request.Limit + 1)
            .Select(a => new OwnPlacementAttempt(a.Id, a.TestId, a.Test.Title, a.StartedAt,
                a.CompletedAt, a.RawScore, a.TotalQuestions, a.RecommendedLevel)).ToListAsync(ct);
        return DiscoveryRules.PageOf(rows, request.Limit, a => a.Id);
    }
}

public sealed class ListOwnAgentEnrollmentsHandler(IUnitOfWork db)
    : IRequestHandler<ListOwnAgentEnrollments, DiscoveryResult<DiscoveryPage<OwnEnrollment>>>
{
    public async Task<DiscoveryResult<DiscoveryPage<OwnEnrollment>>> Handle(ListOwnAgentEnrollments request, CancellationToken ct)
    {
        if (request.UserId <= 0 || !DiscoveryRules.Page(request.AfterId, request.Limit))
            return DiscoveryRules.Invalid<DiscoveryPage<OwnEnrollment>>();
        var rows = await db.ClassEnrollments.AsNoTracking()
            .Where(e => !e.IsDeleted && e.StudentUserId == request.UserId && e.Id > request.AfterId)
            .OrderBy(e => e.Id).Take(request.Limit + 1)
            .Select(e => new { e.Id, e.ClassId, Title = e.Class.Title, e.Status, e.EnrolledAt }).ToListAsync(ct);
        return DiscoveryRules.PageOf(rows.Select(e => new OwnEnrollment(e.Id, e.ClassId,
            DiscoveryRules.Clip(e.Title, 200), e.Status.ToString(), e.EnrolledAt)).ToList(), request.Limit, e => e.Id);
    }
}

public sealed class ListOwnAgentWaitlistHandler(IUnitOfWork db)
    : IRequestHandler<ListOwnAgentWaitlist, DiscoveryResult<DiscoveryPage<OwnWaitlistEntry>>>
{
    public async Task<DiscoveryResult<DiscoveryPage<OwnWaitlistEntry>>> Handle(ListOwnAgentWaitlist request, CancellationToken ct)
    {
        if (request.UserId <= 0 || !DiscoveryRules.Page(request.AfterId, request.Limit))
            return DiscoveryRules.Invalid<DiscoveryPage<OwnWaitlistEntry>>();
        var now = DateTime.UtcNow;
        // Unlike the existing REST query, this snapshot never calls ExpireOffersAsync,
        // which may update other queue entries and enqueue notifications.
        var rows = await db.WaitlistEntries.AsNoTracking()
            .Where(w => !w.IsDeleted && w.StudentUserId == request.UserId && w.Id > request.AfterId)
            .OrderBy(w => w.Id).Take(request.Limit + 1)
            .Select(w => new { w.Id, w.ClassId, Title = w.Class.Title, w.Status, w.Position, w.QueuedAt, w.ExpiresAt })
            .ToListAsync(ct);
        return DiscoveryRules.PageOf(rows.Select(w => new OwnWaitlistEntry(w.Id, w.ClassId,
            DiscoveryRules.Clip(w.Title, 200), w.Status.ToString(), w.Position, w.QueuedAt, w.ExpiresAt,
            w.Status == WaitlistStatus.Offered && w.ExpiresAt is DateTime expires && expires <= now)).ToList(), request.Limit, w => w.Id);
    }
}
