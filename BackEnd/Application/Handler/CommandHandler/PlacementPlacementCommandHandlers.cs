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

public class SubmitPlacementAttemptCommandValidator : AbstractValidator<SubmitPlacementAttemptCommand>
{
    public SubmitPlacementAttemptCommandValidator()
    {
        RuleFor(x => x.TestId).GreaterThan(0);
        RuleFor(x => x.UserId).GreaterThan(0);
        RuleFor(x => x.Answers).NotNull().NotEmpty();
    }
}

public class SubmitPlacementAttemptCommandHandler(
    IUnitOfWork db,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier)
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

        await notifier.PlacementTestFinishedAsync(attempt.Id, request.UserId, attempt.RecommendedLevel);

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


