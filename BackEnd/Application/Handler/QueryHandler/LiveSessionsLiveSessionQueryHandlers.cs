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
            .OrderByDescending(s => s.StartedAt)
            .ToListAsync(cancellationToken);

        return ServiceResult<List<LiveSessionDto>>.Ok(sessions.Select(s => LiveSessionMaps.ToDto(s)).ToList());
    }
}


