using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using MediatR;

namespace LanguageInstitute.Application.Features.Occurrences;

public class GenerateClassOccurrencesCommandValidator : AbstractValidator<GenerateClassOccurrencesCommand>
{
    public GenerateClassOccurrencesCommandValidator()
    {
        RuleFor(x => x.ClassId).GreaterThan(0);
        RuleFor(x => x.WeeksAhead).InclusiveBetween(1, 12);
    }
}

public class GenerateClassOccurrencesCommandHandler(IUnitOfWork db, IClassPlanningWriteScope writes)
    : IRequestHandler<GenerateClassOccurrencesCommand, ServiceResult<GenerateOccurrencesResultDto>>
{
    public async Task<ServiceResult<GenerateOccurrencesResultDto>> Handle(
        GenerateClassOccurrencesCommand request, CancellationToken cancellationToken)
    {
        await using var tx = await writes.BeginAsync(cancellationToken);
        var actor = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.CurrentUserId && u.IsActive && !u.IsDeleted, cancellationToken);
        if (actor is null || (!RoleNames.HasStaffAccess(actor.Role.Name) && actor.Role.Name != RoleNames.Teacher))
            return ServiceResult<GenerateOccurrencesResultDto>.Forbidden("Only active staff or the class teacher can generate sessions.");
        var courseClass = await db.CourseClasses.Include(c => c.Term)
            .FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<GenerateOccurrencesResultDto>.NotFound("Class not found.");
        if (!RoleNames.HasStaffAccess(actor.Role.Name) && courseClass.TeacherUserId != actor.Id)
            return ServiceResult<GenerateOccurrencesResultDto>.Forbidden("Only the assigned teacher can generate this class's sessions.");

        var schedules = await db.ClassSchedules.Where(s => s.ClassId == request.ClassId).ToListAsync(cancellationToken);
        var result = await ClassOccurrenceMaterializer.MaterializeAsync(db, courseClass, schedules,
            request.WeeksAhead, request.FromDateUtc, actor.Id, cancellationToken);
        if (result.IsSuccess)
            await tx.CommitAsync(cancellationToken);
        return result;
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

public class GenerateMyOccurrencesCommandHandler(IUnitOfWork db, IClassPlanningWriteScope writes)
    : IRequestHandler<GenerateMyOccurrencesCommand, ServiceResult<GenerateMyOccurrencesResultDto>>
{
    public async Task<ServiceResult<GenerateMyOccurrencesResultDto>> Handle(
        GenerateMyOccurrencesCommand request, CancellationToken cancellationToken)
    {
        await using var tx = await writes.BeginAsync(cancellationToken);
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.UserId && u.IsActive && !u.IsDeleted, cancellationToken);
        if (user is null || request.CurrentUserId != user.Id
            || (!RoleNames.HasStaffAccess(user.Role.Name) && user.Role.Name != RoleNames.Teacher))
            return ServiceResult<GenerateMyOccurrencesResultDto>.Forbidden("Only active staff or the assigned teacher can generate sessions.");

        var query = db.CourseClasses.Include(c => c.Term).AsQueryable();
        if (!RoleNames.HasStaffAccess(user.Role.Name))
            query = query.Where(c => c.TeacherUserId == user.Id);

        var classes = await query.OrderBy(c => c.Id).ToListAsync(cancellationToken);
        var classIds = classes.Select(c => c.Id).ToList();
        var schedules = await db.ClassSchedules.Where(s => classIds.Contains(s.ClassId)).ToListAsync(cancellationToken);
        var byClass = schedules.GroupBy(s => s.ClassId).ToDictionary(g => g.Key, g => g.ToList());
        var skippedTitles = new List<string>();
        var failures = new List<OccurrenceGenerationFailureDto>();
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
            var result = await ClassOccurrenceMaterializer.MaterializeAsync(db, courseClass, classSchedules,
                request.WeeksAhead, request.FromDateUtc, user.Id, cancellationToken);
            if (!result.IsSuccess || result.Data is null)
            {
                failures.Add(new(courseClass.Id, courseClass.Title, result.StatusCode, result.Error));
                continue;
            }
            created += result.Data.CreatedCount;
            existingSkipped += result.Data.ExistingSkippedCount;
        }
        await tx.CommitAsync(cancellationToken);
        return ServiceResult<GenerateMyOccurrencesResultDto>.Ok(new GenerateMyOccurrencesResultDto(
            request.WeeksAhead, processed, skippedTitles.Count, created, existingSkipped, skippedTitles, failures));
    }
}
