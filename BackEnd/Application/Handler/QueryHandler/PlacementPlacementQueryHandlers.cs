using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Placement;

public class GetPublishedPlacementTestsQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetPublishedPlacementTestsQuery, ServiceResult<List<PlacementTestSummaryDto>>>
{
    public async Task<ServiceResult<List<PlacementTestSummaryDto>>> Handle(
        GetPublishedPlacementTestsQuery request,
        CancellationToken cancellationToken)
    {
        var items = await db.PlacementTests
            .Where(t => t.IsPublished)
            .OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id)
            .Select(t => new PlacementTestSummaryDto(
                t.Id,
                t.Title,
                t.LevelScale,
                t.IsPublished,
                t.Questions.Count))
            .ToListAsync(cancellationToken);
        return ServiceResult<List<PlacementTestSummaryDto>>.Ok(items);
    }
}

public class GetPlacementTestQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetPlacementTestQuery, ServiceResult<PlacementTestDetailDto>>
{
    public async Task<ServiceResult<PlacementTestDetailDto>> Handle(
        GetPlacementTestQuery request,
        CancellationToken cancellationToken)
    {
        var test = await db.PlacementTests
            .Include(t => t.Questions)
            .ThenInclude(q => q.Choices)
            .FirstOrDefaultAsync(t => t.Id == request.TestId, cancellationToken);
        if (test is null)
            return ServiceResult<PlacementTestDetailDto>.NotFound("Placement test not found.");
        if (!test.IsPublished)
            return ServiceResult<PlacementTestDetailDto>.Forbidden("Placement test is not published.");

        var questions = test.Questions
            .OrderBy(q => q.SortOrder)
            .Select(q => new PlacementQuestionDto(
                q.Id,
                q.Prompt,
                q.SortOrder,
                q.Choices
                    .OrderBy(c => c.SortOrder)
                    .Select(c => new PlacementChoiceDto(c.Id, c.Text, c.SortOrder))
                    .ToList()))
            .ToList();

        return ServiceResult<PlacementTestDetailDto>.Ok(new PlacementTestDetailDto(
            test.Id, test.Title, test.LevelScale, test.IsPublished, questions));
    }
}

public class GetMyPlacementAttemptsQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetMyPlacementAttemptsQuery, ServiceResult<List<PlacementAttemptDto>>>
{
    public async Task<ServiceResult<List<PlacementAttemptDto>>> Handle(
        GetMyPlacementAttemptsQuery request,
        CancellationToken cancellationToken)
    {
        var items = await db.PlacementAttempts
            .Where(a => a.UserId == request.UserId)
            .OrderByDescending(a => a.StartedAt).ThenByDescending(a => a.Id)
            .Select(a => new PlacementAttemptDto(
                a.Id,
                a.TestId,
                a.Test.Title,
                a.StartedAt,
                a.CompletedAt,
                a.RawScore,
                a.TotalQuestions,
                a.RecommendedLevel))
            .ToListAsync(cancellationToken);
        return ServiceResult<List<PlacementAttemptDto>>.Ok(items);
    }
}

public class GetPlacementAdmissionQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetPlacementAdmissionQuery, ServiceResult<PlacementAdmissionDto>>
{
    public async Task<ServiceResult<PlacementAdmissionDto>> Handle(
        GetPlacementAdmissionQuery request,
        CancellationToken cancellationToken)
    {
        var student = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.StudentUserId, cancellationToken);
        if (student is null || student.Role.Name != RoleNames.Student)
            return ServiceResult<PlacementAdmissionDto>.NotFound("Student not found.");

        var latest = await db.PlacementAttempts
            .Where(a => a.UserId == request.StudentUserId && a.CompletedAt != null)
            .OrderByDescending(a => a.CompletedAt).ThenByDescending(a => a.Id)
            .Select(a => new PlacementAttemptDto(
                a.Id,
                a.TestId,
                a.Test.Title,
                a.StartedAt,
                a.CompletedAt,
                a.RawScore,
                a.TotalQuestions,
                a.RecommendedLevel))
            .FirstOrDefaultAsync(cancellationToken);

        var suggestions = new List<PlacementClassSuggestionDto>();
        if (!string.IsNullOrWhiteSpace(latest?.RecommendedLevel))
        {
            var level = latest.RecommendedLevel;
            var classes = await db.CourseClasses
                .Include(c => c.Term)
                .Include(c => c.Program)
                .Include(c => c.Enrollments)
                .Where(c => c.IsActive && c.Level == level)
                .OrderBy(c => c.Title)
                .ToListAsync(cancellationToken);

            suggestions = classes.Select(c =>
            {
                var active = c.Enrollments.Count(e => !e.IsDeleted && e.Status == EnrollmentStatus.Active);
                var enrolled = c.Enrollments.Any(e =>
                    !e.IsDeleted && e.StudentUserId == request.StudentUserId);
                return new PlacementClassSuggestionDto(
                    c.Id,
                    c.Title,
                    c.Level,
                    c.Capacity,
                    active,
                    Math.Max(0, c.Capacity - active),
                    enrolled,
                    c.Term.Status == AcademicTermStatus.Closed || c.Term.EndDate < DateOnly.FromDateTime(DateTime.UtcNow),
                    c.Term.Name,
                    c.DeliveryMode.ToString(),
                    c.Format.ToString(), c.ProgramId, c.Program?.Name);
            }).ToList();
        }

        return ServiceResult<PlacementAdmissionDto>.Ok(new PlacementAdmissionDto(
            student.Id,
            student.FullName,
            student.Email ?? "",
            latest,
            suggestions));
    }
}


