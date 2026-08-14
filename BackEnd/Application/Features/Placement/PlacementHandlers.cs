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

public record GetPublishedPlacementTestsQuery : IRequest<ServiceResult<List<PlacementTestSummaryDto>>>;

public class GetPublishedPlacementTestsQueryHandler(IAppDbContext db)
    : IRequestHandler<GetPublishedPlacementTestsQuery, ServiceResult<List<PlacementTestSummaryDto>>>
{
    public async Task<ServiceResult<List<PlacementTestSummaryDto>>> Handle(
        GetPublishedPlacementTestsQuery request,
        CancellationToken cancellationToken)
    {
        var items = await db.PlacementTests
            .Where(t => t.IsPublished)
            .OrderBy(t => t.Title)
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

public record GetPlacementTestQuery(int TestId) : IRequest<ServiceResult<PlacementTestDetailDto>>;

public class GetPlacementTestQueryHandler(IAppDbContext db)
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

public record SubmitPlacementAnswerDto(int QuestionId, int ChoiceId);

public record SubmitPlacementAttemptCommand(
    int TestId,
    int UserId,
    IReadOnlyList<SubmitPlacementAnswerDto> Answers)
    : IRequest<ServiceResult<PlacementAttemptDto>>;

public class SubmitPlacementAttemptCommandValidator : AbstractValidator<SubmitPlacementAttemptCommand>
{
    public SubmitPlacementAttemptCommandValidator()
    {
        RuleFor(x => x.TestId).GreaterThan(0);
        RuleFor(x => x.UserId).GreaterThan(0);
        RuleFor(x => x.Answers).NotNull().NotEmpty();
    }
}

public class SubmitPlacementAttemptCommandHandler(IAppDbContext db)
    : IRequestHandler<SubmitPlacementAttemptCommand, ServiceResult<PlacementAttemptDto>>
{
    public async Task<ServiceResult<PlacementAttemptDto>> Handle(
        SubmitPlacementAttemptCommand request,
        CancellationToken cancellationToken)
    {
        var test = await db.PlacementTests
            .Include(t => t.Questions)
            .ThenInclude(q => q.Choices)
            .FirstOrDefaultAsync(t => t.Id == request.TestId, cancellationToken);
        if (test is null)
            return ServiceResult<PlacementAttemptDto>.NotFound("Placement test not found.");
        if (!test.IsPublished)
            return ServiceResult<PlacementAttemptDto>.Conflict("Placement test is not published.");

        var questions = test.Questions.Where(q => !q.IsDeleted).OrderBy(q => q.SortOrder).ToList();
        if (questions.Count == 0)
            return ServiceResult<PlacementAttemptDto>.Failed("Placement test has no questions.");

        var submitted = request.Answers
            .GroupBy(a => a.QuestionId)
            .ToDictionary(g => g.Key, g => g.Last().ChoiceId);

        if (submitted.Count != questions.Count || questions.Any(q => !submitted.ContainsKey(q.Id)))
            return ServiceResult<PlacementAttemptDto>.Failed("Answer every question exactly once.");

        var correct = 0;
        var answers = new List<(int QuestionId, int ChoiceId)>();
        foreach (var question in questions)
        {
            var choiceId = submitted[question.Id];
            var choice = question.Choices.FirstOrDefault(c => c.Id == choiceId && !c.IsDeleted);
            if (choice is null)
                return ServiceResult<PlacementAttemptDto>.Failed("Invalid choice for a question.");
            if (choice.IsCorrect)
                correct++;
            answers.Add((question.Id, choice.Id));
        }

        PlacementAttempt attempt;
        try
        {
            attempt = PlacementAttempt.Start(request.UserId, test.Id, request.UserId);
            foreach (var (questionId, choiceId) in answers)
                attempt.Answers.Add(PlacementAttemptAnswer.Create(0, questionId, choiceId, request.UserId));
            attempt.Complete(correct, questions.Count, request.UserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<PlacementAttemptDto>.Failed(ex.Message);
        }

        db.PlacementAttempts.Add(attempt);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<PlacementAttemptDto>.Ok(new PlacementAttemptDto(
            attempt.Id,
            test.Id,
            test.Title,
            attempt.StartedAt,
            attempt.CompletedAt,
            attempt.RawScore,
            attempt.TotalQuestions,
            attempt.RecommendedLevel));
    }
}

public record GetMyPlacementAttemptsQuery(int UserId)
    : IRequest<ServiceResult<List<PlacementAttemptDto>>>;

public class GetMyPlacementAttemptsQueryHandler(IAppDbContext db)
    : IRequestHandler<GetMyPlacementAttemptsQuery, ServiceResult<List<PlacementAttemptDto>>>
{
    public async Task<ServiceResult<List<PlacementAttemptDto>>> Handle(
        GetMyPlacementAttemptsQuery request,
        CancellationToken cancellationToken)
    {
        var items = await db.PlacementAttempts
            .Where(a => a.UserId == request.UserId)
            .OrderByDescending(a => a.StartedAt)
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

public record GetPlacementAdmissionQuery(int StudentUserId)
    : IRequest<ServiceResult<PlacementAdmissionDto>>;

public class GetPlacementAdmissionQueryHandler(IAppDbContext db)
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
            .OrderByDescending(a => a.CompletedAt)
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
                    c.Term.Status == AcademicTermStatus.Closed,
                    c.Term.Name);
            }).ToList();
        }

        return ServiceResult<PlacementAdmissionDto>.Ok(new PlacementAdmissionDto(
            student.Id,
            student.FullName,
            student.Email,
            latest,
            suggestions));
    }
}
