using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Audit;

public record SearchAuditLogsQuery(
    string? Action,
    string? EntityType,
    int? EntityId,
    int? ActorUserId,
    string? Q,
    DateTime? FromUtc,
    DateTime? ToUtc,
    int Take = 100)
    : IRequest<ServiceResult<AuditLogSearchResultDto>>;

public class SearchAuditLogsQueryHandler(IAppDbContext db)
    : IRequestHandler<SearchAuditLogsQuery, ServiceResult<AuditLogSearchResultDto>>
{
    public async Task<ServiceResult<AuditLogSearchResultDto>> Handle(
        SearchAuditLogsQuery request,
        CancellationToken cancellationToken)
    {
        var take = Math.Clamp(request.Take <= 0 ? 100 : request.Take, 1, 500);
        var query = db.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.Action))
        {
            var action = request.Action.Trim();
            query = query.Where(a => a.Action == action);
        }

        if (!string.IsNullOrWhiteSpace(request.EntityType))
        {
            var entityType = request.EntityType.Trim();
            query = query.Where(a => a.EntityType == entityType);
        }

        if (request.EntityId is > 0)
            query = query.Where(a => a.EntityId == request.EntityId.Value);

        if (request.ActorUserId is > 0)
            query = query.Where(a => a.ActorUserId == request.ActorUserId.Value);

        if (request.FromUtc is DateTime from)
            query = query.Where(a => a.At >= from.ToUniversalTime());

        if (request.ToUtc is DateTime to)
            query = query.Where(a => a.At <= to.ToUniversalTime());

        if (!string.IsNullOrWhiteSpace(request.Q))
        {
            var q = request.Q.Trim().ToLowerInvariant();
            query = query.Where(a =>
                a.Action.ToLower().Contains(q)
                || a.EntityType.ToLower().Contains(q)
                || (a.BeforeJson != null && a.BeforeJson.ToLower().Contains(q))
                || (a.AfterJson != null && a.AfterJson.ToLower().Contains(q)));
        }

        var rows = await query
            .OrderByDescending(a => a.At)
            .Take(take)
            .Select(a => new AuditLogDto(
                a.Id,
                a.ActorUserId,
                a.Actor != null ? a.Actor.FullName : null,
                a.Action,
                a.EntityType,
                a.EntityId,
                a.BeforeJson,
                a.AfterJson,
                a.At))
            .ToListAsync(cancellationToken);

        return ServiceResult<AuditLogSearchResultDto>.Ok(new AuditLogSearchResultDto(rows));
    }
}
