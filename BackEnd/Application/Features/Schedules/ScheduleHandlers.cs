using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Schedules;

public record GetSchedulesQuery(int? ClassId = null) : IRequest<ServiceResult<List<ClassScheduleDto>>>;

public class GetSchedulesQueryHandler(IAppDbContext db) : IRequestHandler<GetSchedulesQuery, ServiceResult<List<ClassScheduleDto>>>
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

public record CreateScheduleCommand(
    int ClassId,
    DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    string? RoomOrOnlineNote,
    string? RecurringDescription,
    int? CurrentUserId) : IRequest<ServiceResult<ClassScheduleDto>>;

public class CreateScheduleCommandValidator : AbstractValidator<CreateScheduleCommand>
{
    public CreateScheduleCommandValidator()
    {
        RuleFor(x => x.ClassId).GreaterThan(0);
        RuleFor(x => x.EndTime).GreaterThan(x => x.StartTime);
    }
}

public class CreateScheduleCommandHandler(IAppDbContext db) : IRequestHandler<CreateScheduleCommand, ServiceResult<ClassScheduleDto>>
{
    public async Task<ServiceResult<ClassScheduleDto>> Handle(CreateScheduleCommand request, CancellationToken cancellationToken)
    {
        var courseClass = await db.CourseClasses.FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<ClassScheduleDto>.Failed("Class not found.");

        var conflict = await TeacherScheduleConflictLookup.FindAsync(
            db, courseClass.TeacherUserId, request.DayOfWeek, request.StartTime, request.EndTime,
            excludeScheduleId: null, cancellationToken);
        if (conflict is not null)
            return ServiceResult<ClassScheduleDto>.Conflict(conflict);

        var schedule = ClassSchedule.Create(
            request.ClassId, request.DayOfWeek, request.StartTime, request.EndTime,
            request.RoomOrOnlineNote, request.RecurringDescription, request.CurrentUserId);
        db.ClassSchedules.Add(schedule);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<ClassScheduleDto>.Ok(new ClassScheduleDto(
            schedule.Id, schedule.ClassId, schedule.DayOfWeek, schedule.StartTime, schedule.EndTime,
            schedule.RoomOrOnlineNote, schedule.RecurringDescription));
    }
}

public record UpdateScheduleCommand(
    int Id,
    DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    string? RoomOrOnlineNote,
    string? RecurringDescription,
    int? CurrentUserId) : IRequest<ServiceResult<ClassScheduleDto>>;

public class UpdateScheduleCommandHandler(IAppDbContext db) : IRequestHandler<UpdateScheduleCommand, ServiceResult<ClassScheduleDto>>
{
    public async Task<ServiceResult<ClassScheduleDto>> Handle(UpdateScheduleCommand request, CancellationToken cancellationToken)
    {
        var schedule = await db.ClassSchedules.FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken);
        if (schedule is null)
            return ServiceResult<ClassScheduleDto>.Failed("Schedule not found.");

        var courseClass = await db.CourseClasses.FirstOrDefaultAsync(c => c.Id == schedule.ClassId, cancellationToken);
        var conflict = await TeacherScheduleConflictLookup.FindAsync(
            db, courseClass?.TeacherUserId, request.DayOfWeek, request.StartTime, request.EndTime,
            excludeScheduleId: schedule.Id, cancellationToken);
        if (conflict is not null)
            return ServiceResult<ClassScheduleDto>.Conflict(conflict);

        schedule.Update(request.DayOfWeek, request.StartTime, request.EndTime,
            request.RoomOrOnlineNote, request.RecurringDescription, request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<ClassScheduleDto>.Ok(new ClassScheduleDto(
            schedule.Id, schedule.ClassId, schedule.DayOfWeek, schedule.StartTime, schedule.EndTime,
            schedule.RoomOrOnlineNote, schedule.RecurringDescription));
    }
}

public record DeleteScheduleCommand(int Id, int? CurrentUserId) : IRequest<ServiceResult<object>>;

public class DeleteScheduleCommandHandler(IAppDbContext db) : IRequestHandler<DeleteScheduleCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(DeleteScheduleCommand request, CancellationToken cancellationToken)
    {
        var schedule = await db.ClassSchedules.FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken);
        if (schedule is null)
            return ServiceResult<object>.Failed("Schedule not found.");

        schedule.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { deleted = true });
    }
}

internal static class TeacherScheduleConflictLookup
{
    public static async Task<string?> FindAsync(
        IAppDbContext db,
        int? teacherUserId,
        DayOfWeek dayOfWeek,
        TimeOnly startTime,
        TimeOnly endTime,
        int? excludeScheduleId,
        CancellationToken cancellationToken)
    {
        if (teacherUserId is null or <= 0)
            return null;

        var others = await db.ClassSchedules
            .Where(s => s.DayOfWeek == dayOfWeek
                        && (excludeScheduleId == null || s.Id != excludeScheduleId)
                        && db.CourseClasses.Any(c => c.Id == s.ClassId && c.TeacherUserId == teacherUserId))
            .Select(s => new
            {
                s.Id,
                s.ClassId,
                s.StartTime,
                s.EndTime,
                ClassTitle = db.CourseClasses
                    .Where(c => c.Id == s.ClassId)
                    .Select(c => c.Title)
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        var hit = others.FirstOrDefault(s =>
            TeacherScheduleConflict.Overlaps(dayOfWeek, startTime, endTime, dayOfWeek, s.StartTime, s.EndTime));
        if (hit is null)
            return null;

        return
            $"Teacher already has an overlapping schedule: {hit.ClassTitle} ({dayOfWeek} {hit.StartTime.ToString("HH:mm")}–{hit.EndTime.ToString("HH:mm")}).";
    }
}
