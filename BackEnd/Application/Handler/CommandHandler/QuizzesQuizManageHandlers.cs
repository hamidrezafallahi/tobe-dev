using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Quizzes;

/// <summary>Quiz builder (redesign): draft/publish, add a written question, remove a question, results.</summary>
public record SetQuizPublishedCommand(int QuizId, bool IsPublished, int CurrentUserId)
    : IRequest<ServiceResult<ClassQuizDetailDto>>;

public record AddQuizQuestionCommand(int QuizId, CreateQuizQuestionInput Question, int CurrentUserId)
    : IRequest<ServiceResult<ClassQuizDetailDto>>;

public record RemoveQuizQuestionCommand(int QuizId, int QuestionId, int CurrentUserId)
    : IRequest<ServiceResult<ClassQuizDetailDto>>;

public record GetQuizResultsQuery(int QuizId, int CurrentUserId)
    : IRequest<ServiceResult<QuizResultsDto>>;

public record QuizResultRowDto(
    int StudentUserId,
    string StudentName,
    int? Score,
    int? CorrectCount,
    int? TotalQuestions,
    DateTime? CompletedAt);

public record QuizResultsDto(
    int QuizId,
    string Title,
    int MaxScore,
    bool IsPublished,
    int StudentCount,
    int CompletedCount,
    double? AveragePercent,
    List<QuizResultRowDto> Rows,
    List<QuizMissingStudentDto> NotTaken);

public record QuizMissingStudentDto(int StudentUserId, string StudentName);

internal static class QuizManageLoad
{
    public static Task<ClassQuiz?> LoadAsync(IUnitOfWork db, int quizId, CancellationToken ct) =>
        db.ClassQuizzes
            .Include(q => q.Class)
            .Include(q => q.Questions)
            .ThenInclude(q => q.Choices)
            .FirstOrDefaultAsync(q => q.Id == quizId, ct);
}

public class SetQuizPublishedCommandHandler(
    IUnitOfWork db,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier)
    : IRequestHandler<SetQuizPublishedCommand, ServiceResult<ClassQuizDetailDto>>
{
    public async Task<ServiceResult<ClassQuizDetailDto>> Handle(SetQuizPublishedCommand request, CancellationToken cancellationToken)
    {
        var quiz = await QuizManageLoad.LoadAsync(db, request.QuizId, cancellationToken);
        if (quiz is null)
            return ServiceResult<ClassQuizDetailDto>.NotFound("Quiz not found.");
        var manageError = await QuizAuth.CanManageAsync(db, quiz.Class, request.CurrentUserId, cancellationToken);
        if (manageError is not null)
            return ServiceResult<ClassQuizDetailDto>.Forbidden(manageError);
        try
        {
            quiz.SetPublished(request.IsPublished, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<ClassQuizDetailDto>.Failed(ex.Message);
        }
        await db.SaveChangesAsync(cancellationToken);
        if (quiz.IsPublished)
            await notifier.QuizPublishedAsync(quiz, quiz.Class.Title);
        return ServiceResult<ClassQuizDetailDto>.Ok(QuizMap.ToDetail(quiz));
    }
}

public class AddQuizQuestionCommandHandler(IUnitOfWork db)
    : IRequestHandler<AddQuizQuestionCommand, ServiceResult<ClassQuizDetailDto>>
{
    public async Task<ServiceResult<ClassQuizDetailDto>> Handle(AddQuizQuestionCommand request, CancellationToken cancellationToken)
    {
        var quiz = await QuizManageLoad.LoadAsync(db, request.QuizId, cancellationToken);
        if (quiz is null)
            return ServiceResult<ClassQuizDetailDto>.NotFound("Quiz not found.");
        var manageError = await QuizAuth.CanManageAsync(db, quiz.Class, request.CurrentUserId, cancellationToken);
        if (manageError is not null)
            return ServiceResult<ClassQuizDetailDto>.Forbidden(manageError);
        if (await db.QuizAttempts.AnyAsync(a => a.QuizId == quiz.Id, cancellationToken))
            return ServiceResult<ClassQuizDetailDto>.Failed("Students have already taken this quiz; questions can no longer be added.");

        try
        {
            var sort = quiz.Questions.Where(q => !q.IsDeleted).Select(q => q.SortOrder).DefaultIfEmpty(0).Max() + 1;
            var question = quiz.AddQuestion(request.Question.Prompt, request.Question.Type, sort, request.CurrentUserId);
            foreach (var c in (request.Question.Choices ?? []).OrderBy(x => x.SortOrder))
                question.AddChoice(c.Text, c.IsCorrect, c.SortOrder, request.CurrentUserId);
            question.EnsureValidChoices();
        }
        catch (DomainException ex)
        {
            return ServiceResult<ClassQuizDetailDto>.Failed(ex.Message);
        }
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<ClassQuizDetailDto>.Ok(QuizMap.ToDetail(quiz));
    }
}

public class RemoveQuizQuestionCommandHandler(IUnitOfWork db)
    : IRequestHandler<RemoveQuizQuestionCommand, ServiceResult<ClassQuizDetailDto>>
{
    public async Task<ServiceResult<ClassQuizDetailDto>> Handle(RemoveQuizQuestionCommand request, CancellationToken cancellationToken)
    {
        var quiz = await QuizManageLoad.LoadAsync(db, request.QuizId, cancellationToken);
        if (quiz is null)
            return ServiceResult<ClassQuizDetailDto>.NotFound("Quiz not found.");
        var manageError = await QuizAuth.CanManageAsync(db, quiz.Class, request.CurrentUserId, cancellationToken);
        if (manageError is not null)
            return ServiceResult<ClassQuizDetailDto>.Forbidden(manageError);
        var hasAttempts = await db.QuizAttempts.AnyAsync(a => a.QuizId == quiz.Id, cancellationToken);
        try
        {
            quiz.RemoveQuestion(request.QuestionId, hasAttempts, request.CurrentUserId);
            if (quiz.IsPublished && !quiz.Questions.Any(q => !q.IsDeleted))
                quiz.SetPublished(false, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<ClassQuizDetailDto>.Failed(ex.Message);
        }
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<ClassQuizDetailDto>.Ok(QuizMap.ToDetail(quiz));
    }
}

public class GetQuizResultsQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetQuizResultsQuery, ServiceResult<QuizResultsDto>>
{
    public async Task<ServiceResult<QuizResultsDto>> Handle(GetQuizResultsQuery request, CancellationToken cancellationToken)
    {
        var quiz = await db.ClassQuizzes.AsNoTracking()
            .Include(q => q.Class)
            .FirstOrDefaultAsync(q => q.Id == request.QuizId, cancellationToken);
        if (quiz is null)
            return ServiceResult<QuizResultsDto>.NotFound("Quiz not found.");
        var manageError = await QuizAuth.CanManageAsync(db, quiz.Class, request.CurrentUserId, cancellationToken);
        if (manageError is not null)
            return ServiceResult<QuizResultsDto>.Forbidden(manageError);

        var rows = await db.QuizAttempts.AsNoTracking()
            .Where(a => a.QuizId == quiz.Id && a.CompletedAt != null)
            .OrderByDescending(a => a.Score)
            .Select(a => new QuizResultRowDto(a.StudentUserId, (a.Student.FirstName + " " + a.Student.LastName), a.Score, a.CorrectCount, a.TotalQuestions, a.CompletedAt))
            .ToListAsync(cancellationToken);

        var students = await db.ClassEnrollments.AsNoTracking()
            .Where(e => e.ClassId == quiz.ClassId && e.Status == EnrollmentStatus.Active)
            .Select(e => new QuizMissingStudentDto(e.StudentUserId, (e.Student.FirstName + " " + e.Student.LastName)))
            .ToListAsync(cancellationToken);
        var taken = rows.Select(r => r.StudentUserId).ToHashSet();
        var notTaken = students.Where(s => !taken.Contains(s.StudentUserId)).OrderBy(s => s.StudentName).ToList();

        double? avg = rows.Count == 0
            ? null
            : Math.Round(rows.Average(r => (r.Score ?? 0) * 100.0 / Math.Max(1, quiz.MaxScore)), 1);

        return ServiceResult<QuizResultsDto>.Ok(new QuizResultsDto(
            quiz.Id, quiz.Title, quiz.MaxScore, quiz.IsPublished, students.Count, rows.Count, avg, rows, notTaken));
    }
}
