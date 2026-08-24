using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Occurrences;

public class GenerateClassOccurrencesCommandValidator : AbstractValidator<GenerateClassOccurrencesCommand>
{
    public GenerateClassOccurrencesCommandValidator()
    {
        RuleFor(x => x.ClassId).GreaterThan(0);
        RuleFor(x => x.WeeksAhead).InclusiveBetween(1, 12);
    }
}

public class GenerateClassOccurrencesCommandHandler(IUnitOfWork db)
    : IRequestHandler<GenerateClassOccurrencesCommand, ServiceResult<GenerateOccurrencesResultDto>>
{
    public async Task<ServiceResult<GenerateOccurrencesResultDto>> Handle(
        GenerateClassOccurrencesCommand request,
        CancellationToken cancellationToken)
    {
        var courseClass = await db.CourseClasses
            .FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<GenerateOccurrencesResultDto>.NotFound("Class not found.");

        var schedules = await db.ClassSchedules
            .Where(s => s.ClassId == request.ClassId)
            .ToListAsync(cancellationToken);

        return await ClassOccurrenceMaterializer.MaterializeAsync(
            db, courseClass, schedules, request.WeeksAhead, request.CurrentUserId, cancellationToken);
    }
}

public class GenerateMyOccurrencesCommandValidator : AbstractValidator<GenerateMyOccurrencesCommand>
{
    public GenerateMyOccurrencesCommandValidator()
    {
        RuleFor(x => x.UserId).GreaterThan(0);
        RuleFor(x => x.WeeksAhead).InclusiveBetween(1, 12);
    }
}

public class GenerateMyOccurrencesCommandHandler(IUnitOfWork db)
    : IRequestHandler<GenerateMyOccurrencesCommand, ServiceResult<GenerateMyOccurrencesResultDto>>
{
    public async Task<ServiceResult<GenerateMyOccurrencesResultDto>> Handle(
        GenerateMyOccurrencesCommand request,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);
        if (user is null)
            return ServiceResult<GenerateMyOccurrencesResultDto>.NotFound("User not found.");

        var role = user.Role.Name;
        var query = db.CourseClasses.AsQueryable();
        if (role.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(c => c.Enrollments.Any(e =>
                e.StudentUserId == request.UserId
                && (e.Status == EnrollmentStatus.Active
                    || e.Status == EnrollmentStatus.PendingPayment
                    || e.Status == EnrollmentStatus.Suspended)));
        }
        else if (role.Equals(RoleNames.Teacher, StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(c => c.TeacherUserId == request.UserId);
        }

        var classes = await query.OrderBy(c => c.Title).ToListAsync(cancellationToken);
        if (classes.Count == 0)
        {
            return ServiceResult<GenerateMyOccurrencesResultDto>.Ok(new GenerateMyOccurrencesResultDto(
                request.WeeksAhead, 0, 0, 0, 0, []));
        }

        var classIds = classes.Select(c => c.Id).ToList();
        var schedules = await db.ClassSchedules
            .Where(s => classIds.Contains(s.ClassId))
            .ToListAsync(cancellationToken);
        var byClass = schedules
            .GroupBy(s => s.ClassId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var skippedTitles = new List<string>();
        var created = 0;
        var existingSkipped = 0;
        var processed = 0;

        foreach (var courseClass in classes)
        {
            var classSchedules = byClass.GetValueOrDefault(courseClass.Id) ?? [];
            if (classSchedules.Count == 0)
            {
                skippedTitles.Add(courseClass.Title);
                continue;
            }

            processed++;
            var result = await ClassOccurrenceMaterializer.MaterializeAsync(
                db, courseClass, classSchedules, request.WeeksAhead, request.CurrentUserId, cancellationToken);
            if (!result.IsSuccess || result.Data is null)
                continue;

            created += result.Data.CreatedCount;
            existingSkipped += result.Data.ExistingSkippedCount;
        }

        return ServiceResult<GenerateMyOccurrencesResultDto>.Ok(new GenerateMyOccurrencesResultDto(
            request.WeeksAhead,
            processed,
            skippedTitles.Count,
            created,
            existingSkipped,
            skippedTitles));
    }
}


