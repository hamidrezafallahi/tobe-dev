using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Quizzes;

public class CreateClassQuizCommandValidator : AbstractValidator<CreateClassQuizCommand>
{
    public CreateClassQuizCommandValidator()
    {
        RuleFor(x => x.ClassId).GreaterThan(0);
        RuleFor(x => x.CurrentUserId).GreaterThan(0);
        RuleFor(x => x.Title).NotEmpty().MaximumLength(ClassQuiz.TitleMaxLength);
        RuleFor(x => x.MaxScore).GreaterThan(0);
    }
}

public class CreateClassQuizCommandHandler(IUnitOfWork db)
    : IRequestHandler<CreateClassQuizCommand, ServiceResult<ClassQuizDetailDto>>
{
    public async Task<ServiceResult<ClassQuizDetailDto>> Handle(
        CreateClassQuizCommand request,
        CancellationToken cancellationToken)
    {
        var courseClass = await db.CourseClasses
            .FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<ClassQuizDetailDto>.NotFound("Class not found.");

        var manageError = await QuizAuth.CanManageAsync(
            db, courseClass, request.CurrentUserId, cancellationToken);
        if (manageError is not null)
            return ServiceResult<ClassQuizDetailDto>.Forbidden(manageError);

        if ((request.Questions?.Count ?? 0) == 0 && (request.BankItemIds?.Count ?? 0) == 0)
            return ServiceResult<ClassQuizDetailDto>.Failed("Quiz needs at least one question.");

        var bankIds = (request.BankItemIds ?? []).Where(id => id > 0).Distinct().ToList();
        List<QuestionBankItem> bankItems = [];
        if (bankIds.Count > 0)
        {
            bankItems = await db.QuestionBankItems
                .Include(i => i.Choices)
                .Where(i => bankIds.Contains(i.Id))
                .ToListAsync(cancellationToken);
            if (bankItems.Count != bankIds.Count)
                return ServiceResult<ClassQuizDetailDto>.NotFound("Question bank item not found.");
        }

        ClassQuiz quiz;
        try
        {
            quiz = ClassQuiz.Create(
                request.ClassId,
                request.Title,
                request.MaxScore,
                request.CurrentUserId,
                request.IsPublished ?? true,
                request.CurrentUserId);

            foreach (var q in (request.Questions ?? []).OrderBy(x => x.SortOrder))
            {
                var question = quiz.AddQuestion(q.Prompt, q.Type, q.SortOrder, request.CurrentUserId);
                foreach (var c in (q.Choices ?? []).OrderBy(x => x.SortOrder))
                    question.AddChoice(c.Text, c.IsCorrect, c.SortOrder, request.CurrentUserId);
                question.EnsureValidChoices();
            }

            var sort = quiz.Questions.Count;
            foreach (var id in bankIds)
            {
                var item = bankItems.First(i => i.Id == id);
                QuizQuestionFactory.CopyFromBank(quiz, item, ++sort, request.CurrentUserId);
            }
        }
        catch (DomainException ex)
        {
            return ServiceResult<ClassQuizDetailDto>.Failed(ex.Message);
        }

        db.ClassQuizzes.Add(quiz);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<ClassQuizDetailDto>.Ok(QuizMap.ToDetail(quiz));
    }
}

public class AttachBankQuestionsCommandValidator : AbstractValidator<AttachBankQuestionsCommand>
{
    public AttachBankQuestionsCommandValidator()
    {
        RuleFor(x => x.QuizId).GreaterThan(0);
        RuleFor(x => x.CurrentUserId).GreaterThan(0);
        RuleFor(x => x.BankItemIds).NotNull().NotEmpty();
    }
}

public class AttachBankQuestionsCommandHandler(IUnitOfWork db)
    : IRequestHandler<AttachBankQuestionsCommand, ServiceResult<ClassQuizDetailDto>>
{
    public async Task<ServiceResult<ClassQuizDetailDto>> Handle(
        AttachBankQuestionsCommand request,
        CancellationToken cancellationToken)
    {
        var quiz = await db.ClassQuizzes
            .Include(q => q.Class)
            .Include(q => q.Questions)
            .ThenInclude(q => q.Choices)
            .FirstOrDefaultAsync(q => q.Id == request.QuizId, cancellationToken);
        if (quiz is null)
            return ServiceResult<ClassQuizDetailDto>.NotFound("Quiz not found.");

        var manageError = await QuizAuth.CanManageAsync(
            db, quiz.Class, request.CurrentUserId, cancellationToken);
        if (manageError is not null)
            return ServiceResult<ClassQuizDetailDto>.Forbidden(manageError);

        var bankIds = request.BankItemIds.Where(id => id > 0).Distinct().ToList();
        if (bankIds.Count == 0)
            return ServiceResult<ClassQuizDetailDto>.Failed("Select at least one bank question.");

        var already = quiz.Questions
            .Where(q => !q.IsDeleted && q.BankItemId is int bid && bankIds.Contains(bid))
            .Select(q => q.BankItemId!.Value)
            .ToList();
        if (already.Count > 0)
            return ServiceResult<ClassQuizDetailDto>.Conflict("Question already in this quiz.");

        var bankItems = await db.QuestionBankItems
            .Include(i => i.Choices)
            .Where(i => bankIds.Contains(i.Id))
            .ToListAsync(cancellationToken);
        if (bankItems.Count != bankIds.Count)
            return ServiceResult<ClassQuizDetailDto>.NotFound("Question bank item not found.");

        try
        {
            var sort = quiz.Questions.Where(q => !q.IsDeleted).Select(q => q.SortOrder).DefaultIfEmpty(0).Max();
            foreach (var id in bankIds)
            {
                var item = bankItems.First(i => i.Id == id);
                QuizQuestionFactory.CopyFromBank(quiz, item, ++sort, request.CurrentUserId);
            }
        }
        catch (DomainException ex)
        {
            return ServiceResult<ClassQuizDetailDto>.Failed(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<ClassQuizDetailDto>.Ok(QuizMap.ToDetail(quiz));
    }
}

public class SubmitQuizAttemptCommandValidator : AbstractValidator<SubmitQuizAttemptCommand>
{
    public SubmitQuizAttemptCommandValidator()
    {
        RuleFor(x => x.QuizId).GreaterThan(0);
        RuleFor(x => x.CurrentUserId).GreaterThan(0);
        RuleFor(x => x.Answers).NotNull().NotEmpty();
    }
}

public class SubmitQuizAttemptCommandHandler(IUnitOfWork db)
    : IRequestHandler<SubmitQuizAttemptCommand, ServiceResult<QuizAttemptDto>>
{
    public async Task<ServiceResult<QuizAttemptDto>> Handle(
        SubmitQuizAttemptCommand request,
        CancellationToken cancellationToken)
    {
        var quiz = await db.ClassQuizzes
            .Include(q => q.Questions)
            .ThenInclude(q => q.Choices)
            .FirstOrDefaultAsync(q => q.Id == request.QuizId, cancellationToken);
        if (quiz is null)
            return ServiceResult<QuizAttemptDto>.NotFound("Quiz not found.");
        if (!quiz.IsPublished)
            return ServiceResult<QuizAttemptDto>.Conflict("Quiz is not published.");

        var enrollError = await QuizAuth.EnsureActiveStudentAsync(
            db, quiz.ClassId, request.CurrentUserId, cancellationToken);
        if (enrollError is not null)
            return ServiceResult<QuizAttemptDto>.Failed(enrollError.Error!, enrollError.StatusCode);

        var already = await db.QuizAttempts.AnyAsync(
            a => a.QuizId == request.QuizId && a.StudentUserId == request.CurrentUserId,
            cancellationToken);
        if (already)
            return ServiceResult<QuizAttemptDto>.Conflict("Already submitted.");

        var questions = quiz.Questions.Where(q => !q.IsDeleted).OrderBy(q => q.SortOrder).ToList();
        if (questions.Count == 0)
            return ServiceResult<QuizAttemptDto>.Failed("Quiz has no questions.");

        var submitted = request.Answers
            .GroupBy(a => a.QuestionId)
            .ToDictionary(g => g.Key, g => g.Last().ChoiceId);

        if (submitted.Count != questions.Count || questions.Any(q => !submitted.ContainsKey(q.Id)))
            return ServiceResult<QuizAttemptDto>.Failed("Answer every question exactly once.");

        var correct = 0;
        var answers = new List<(int QuestionId, int ChoiceId)>();
        foreach (var question in questions)
        {
            var choiceId = submitted[question.Id];
            var choice = question.Choices.FirstOrDefault(c => c.Id == choiceId && !c.IsDeleted);
            if (choice is null)
                return ServiceResult<QuizAttemptDto>.Failed("Invalid choice for a question.");
            if (choice.IsCorrect)
                correct++;
            answers.Add((question.Id, choice.Id));
        }

        QuizAttempt attempt;
        try
        {
            attempt = QuizAttempt.Start(quiz.Id, request.CurrentUserId, request.CurrentUserId);
            foreach (var (questionId, choiceId) in answers)
                attempt.Answers.Add(QuizAttemptAnswer.Create(0, questionId, choiceId, request.CurrentUserId));
            attempt.Complete(correct, questions.Count, quiz.MaxScore, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<QuizAttemptDto>.Failed(ex.Message);
        }

        db.QuizAttempts.Add(attempt);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<QuizAttemptDto>.Ok(QuizMap.ToAttempt(attempt, quiz.Title));
    }
}


