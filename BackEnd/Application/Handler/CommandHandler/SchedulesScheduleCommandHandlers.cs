using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Schedules;

public class CreateScheduleCommandValidator : AbstractValidator<CreateScheduleCommand>
{
    public CreateScheduleCommandValidator()
    {
        RuleFor(x => x.ClassId).GreaterThan(0);
        RuleFor(x => x.EndTime).GreaterThan(x => x.StartTime);
    }
}

public class CreateScheduleCommandHandler(IUnitOfWork db, IClassPlanningWriteScope writes) : IRequestHandler<CreateScheduleCommand, ServiceResult<ClassScheduleDto>>
{
    public async Task<ServiceResult<ClassScheduleDto>> Handle(CreateScheduleCommand request, CancellationToken cancellationToken)
    {
        await using var tx = await writes.BeginAsync(cancellationToken);
        var courseClass = await db.CourseClasses.FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<ClassScheduleDto>.Failed("Class not found.");

        if (!await ScheduleWriteAccess.CanManageAsync(db, courseClass, request.CurrentUserId, cancellationToken))
            return ServiceResult<ClassScheduleDto>.Forbidden("Only the assigned teacher or staff can manage weekly schedules.");

        if (courseClass.PlannedSessionCount.HasValue && courseClass.SessionDurationMinutes is int minutes
            && request.EndTime - request.StartTime != TimeSpan.FromMinutes(minutes))
            return ServiceResult<ClassScheduleDto>.Conflict("Weekly schedule duration must match the class session duration.");
        if (courseClass.PlannedSessionCount.HasValue && await db.ClassSchedules.AnyAsync(s => s.ClassId == request.ClassId
            && s.DayOfWeek == request.DayOfWeek && s.StartTime < request.EndTime && request.StartTime < s.EndTime, cancellationToken))
            return ServiceResult<ClassScheduleDto>.Conflict("Weekly schedules in the same class cannot overlap.");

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
        await tx.CommitAsync(cancellationToken);

        return ServiceResult<ClassScheduleDto>.Ok(new ClassScheduleDto(
            schedule.Id, schedule.ClassId, schedule.DayOfWeek, schedule.StartTime, schedule.EndTime,
            schedule.RoomOrOnlineNote, schedule.RecurringDescription));
    }
}

public class UpdateScheduleCommandHandler(IUnitOfWork db, IClassPlanningWriteScope writes) : IRequestHandler<UpdateScheduleCommand, ServiceResult<ClassScheduleDto>>
{
    public async Task<ServiceResult<ClassScheduleDto>> Handle(UpdateScheduleCommand request, CancellationToken cancellationToken)
    {
        await using var tx = await writes.BeginAsync(cancellationToken);
        var schedule = await db.ClassSchedules.FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken);
        if (schedule is null)
            return ServiceResult<ClassScheduleDto>.Failed("Schedule not found.");

        var courseClass = await db.CourseClasses.FirstOrDefaultAsync(c => c.Id == schedule.ClassId, cancellationToken);
        if (!await ScheduleWriteAccess.CanManageAsync(db, courseClass, request.CurrentUserId, cancellationToken))
            return ServiceResult<ClassScheduleDto>.Forbidden("Only the assigned teacher or staff can manage weekly schedules.");
        if (request.EndTime <= request.StartTime)
            return ServiceResult<ClassScheduleDto>.Failed("End time must be after start time.");
        if (courseClass?.PlannedSessionCount.HasValue == true && courseClass.SessionDurationMinutes is int minutes
            && request.EndTime - request.StartTime != TimeSpan.FromMinutes(minutes))
            return ServiceResult<ClassScheduleDto>.Conflict("Weekly schedule duration must match the class session duration.");
        if (courseClass?.PlannedSessionCount.HasValue == true && await db.ClassSchedules.AnyAsync(s => s.ClassId == schedule.ClassId
            && s.Id != schedule.Id && s.DayOfWeek == request.DayOfWeek && s.StartTime < request.EndTime && request.StartTime < s.EndTime, cancellationToken))
            return ServiceResult<ClassScheduleDto>.Conflict("Weekly schedules in the same class cannot overlap.");
        var conflict = await TeacherScheduleConflictLookup.FindAsync(
            db, courseClass?.TeacherUserId, request.DayOfWeek, request.StartTime, request.EndTime,
            excludeScheduleId: schedule.Id, cancellationToken);
        if (conflict is not null)
            return ServiceResult<ClassScheduleDto>.Conflict(conflict);

        schedule.Update(request.DayOfWeek, request.StartTime, request.EndTime,
            request.RoomOrOnlineNote, request.RecurringDescription, request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return ServiceResult<ClassScheduleDto>.Ok(new ClassScheduleDto(
            schedule.Id, schedule.ClassId, schedule.DayOfWeek, schedule.StartTime, schedule.EndTime,
            schedule.RoomOrOnlineNote, schedule.RecurringDescription));
    }
}

public class DeleteScheduleCommandHandler(IUnitOfWork db, IClassPlanningWriteScope writes) : IRequestHandler<DeleteScheduleCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(DeleteScheduleCommand request, CancellationToken cancellationToken)
    {
        await using var tx = await writes.BeginAsync(cancellationToken);
        var schedule = await db.ClassSchedules.FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken);
        if (schedule is null)
            return ServiceResult<object>.Failed("Schedule not found.");

        var courseClass = await db.CourseClasses.FirstOrDefaultAsync(c => c.Id == schedule.ClassId, cancellationToken);
        if (!await ScheduleWriteAccess.CanManageAsync(db, courseClass, request.CurrentUserId, cancellationToken))
            return ServiceResult<object>.Forbidden("Only the assigned teacher or staff can manage weekly schedules.");
        schedule.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { deleted = true });
    }
}



internal static class ScheduleWriteAccess
{
    internal static async Task<bool> CanManageAsync(IUnitOfWork db, CourseClass? cls, int? actorId, CancellationToken ct)
    {
        if (cls is null || actorId is null) return false;
        var actor = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == actorId && u.IsActive && !u.IsDeleted, ct);
        return actor is not null && (RoleNames.HasStaffAccess(actor.Role.Name)
            || (actor.Role.Name == RoleNames.Teacher && cls.TeacherUserId == actor.Id));
    }
}
