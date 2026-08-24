using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Schedules;

public class GetSchedulesQueryHandler(IUnitOfWork db) : IRequestHandler<GetSchedulesQuery, ServiceResult<List<ClassScheduleDto>>>
{
    public async Task<ServiceResult<List<ClassScheduleDto>>> Handle(GetSchedulesQuery request, CancellationToken cancellationToken)
    {
        var query = db.ClassSchedules.AsQueryable();
        if (request.ClassId is int classId)
            query = query.Where(s => s.ClassId == classId);

        var items = await query
            .OrderBy(s => s.ClassId).ThenBy(s => s.DayOfWeek).ThenBy(s => s.StartTime)
            .Select(s => new ClassScheduleDto(
                s.Id, s.ClassId, s.DayOfWeek, s.StartTime, s.EndTime, s.RoomOrOnlineNote, s.RecurringDescription))
            .ToListAsync(cancellationToken);

        return ServiceResult<List<ClassScheduleDto>>.Ok(items);
    }
}


