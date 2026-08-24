using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Schedules;

internal static class TeacherScheduleConflictLookup
{
    public static async Task<string?> FindAsync(
        IUnitOfWork db,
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
            $"Teacher already has an overlapping schedule: {hit.ClassTitle} ({dayOfWeek} {hit.StartTime.ToString("HH:mm")}ΓÇô{hit.EndTime.ToString("HH:mm")}).";
    }
}


