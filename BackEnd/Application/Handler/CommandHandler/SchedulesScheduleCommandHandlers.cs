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

public class CreateScheduleCommandHandler(IUnitOfWork db) : IRequestHandler<CreateScheduleCommand, ServiceResult<ClassScheduleDto>>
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

public class UpdateScheduleCommandHandler(IUnitOfWork db) : IRequestHandler<UpdateScheduleCommand, ServiceResult<ClassScheduleDto>>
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

public class DeleteScheduleCommandHandler(IUnitOfWork db) : IRequestHandler<DeleteScheduleCommand, ServiceResult<object>>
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


