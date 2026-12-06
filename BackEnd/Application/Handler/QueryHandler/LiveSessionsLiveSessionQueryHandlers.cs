using System.Collections.Concurrent;
using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.LiveSessions;

public class ListActiveLiveSessionsQueryHandler(IUnitOfWork db)
    : IRequestHandler<ListActiveLiveSessionsQuery, ServiceResult<List<LiveSessionDto>>>
{
    public async Task<ServiceResult<List<LiveSessionDto>>> Handle(ListActiveLiveSessionsQuery request, CancellationToken cancellationToken)
    {
        var sessions = await db.LiveSessions
            .Include(s => s.Class)
            .Include(s => s.Teacher)
            .Include(s => s.Participants)
            .Where(s => s.Status == LiveSessionStatus.Open)
            .OrderByDescending(s => s.StartedAt).ThenByDescending(s => s.Id)
            .ToListAsync(cancellationToken);

        return ServiceResult<List<LiveSessionDto>>.Ok(sessions.Select(s => LiveSessionMaps.ToDto(s)).ToList());
    }
}

public class GetPublicLinkQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetPublicLinkQuery, ServiceResult<PublicLinkDto>>
{
    public async Task<ServiceResult<PublicLinkDto>> Handle(GetPublicLinkQuery request, CancellationToken cancellationToken)
    {
        var session = await db.LiveSessions
            .Include(s => s.Class)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<PublicLinkDto>.NotFound("Session not found.");
        if (!await PublicLinkAccess.CanManageAsync(db, session, request.ActorUserId, cancellationToken))
            return ServiceResult<PublicLinkDto>.Forbidden("Only the session teacher can see the public link.");
        return ServiceResult<PublicLinkDto>.Ok(new PublicLinkDto(session.Id, session.PublicJoinToken));
    }
}
