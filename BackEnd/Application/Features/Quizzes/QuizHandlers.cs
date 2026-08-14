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

public record CreateQuizChoiceInput(string Text, bool IsCorrect, int SortOrder);

public record CreateQuizQuestionInput(
    string Prompt,
    QuizQuestionType Type,
    int SortOrder,
    IReadOnlyList<CreateQuizChoiceInput> Choices);

public record GetClassQuizzesQuery(int ClassId, int CurrentUserId)
    : IRequest<ServiceResult<List<ClassQuizSummaryDto>>>;

public class GetClassQuizzesQueryHandler(IAppDbContext db)
    : IRequestHandler<GetClassQuizzesQuery, ServiceResult<List<ClassQuizSummaryDto>>>
{
    public async Task<ServiceResult<List<ClassQuizSummaryDto>>> Handle(
        GetClassQuizzesQuery request,
        CancellationToken cancellationToken)
    {
        var access = await QuizAuth.EnsureCanViewAsync(db, request.ClassId, request.CurrentUserId, cancellationToken);
        if (access.Error is not null)
            return ServiceResult<List<ClassQuizSummaryDto>>.Failed(access.Error.Error!, access.Error.StatusCode);

        var query = db.ClassQuizzes.Where(q => q.ClassId == request.ClassId);
        if (!access.CanManage)
            query = query.Where(q => q.IsPublished);

        var items = await query
            .OrderBy(q => q.Title)
            .Select(q => new ClassQuizSummaryDto(
                q.Id,
                q.ClassId,
                q.Title,
                q.MaxScore,
                q.IsPublished,
                q.Questions.Count))
            .ToListAsync(cancellationToken);

        return ServiceResult<List<ClassQuizSummaryDto>>.Ok(items);
    }
}

public record GetClassQuizQuery(int QuizId, int CurrentUserId)
    : IRequest<ServiceResult<ClassQuizDetailDto>>;

public class GetClassQuizQueryHandler(IAppDbContext db)
    : IRequestHandler<GetClassQuizQuery, ServiceResult<ClassQuizDetailDto>>
{
    public async Task<ServiceResult<ClassQuizDetailDto>> Handle(
        GetClassQuizQuery request,
        CancellationToken cancellationToken)
    {
        var quiz = await db.ClassQuizzes
            .Include(q => q.Questions)
            .ThenInclude(q => q.Choices)
            .FirstOrDefaultAsync(q => q.Id == request.QuizId, cancellationToken);
        if (quiz is null)
            return ServiceResult<ClassQuizDetailDto>.NotFound("Quiz not found.");

        var access = await QuizAuth.EnsureCanViewAsync(db, quiz.ClassId, request.CurrentUserId, cancellationToken);
        if (access.Error is not null)
            return ServiceResult<ClassQuizDetailDto>.Failed(access.Error.Error!, access.Error.StatusCode);

        if (!access.CanManage && !quiz.IsPublished)
            return ServiceResult<ClassQuizDetailDto>.Forbidden("Quiz is not published.");

        return ServiceResult<ClassQuizDetailDto>.Ok(QuizMap.ToDetail(quiz));
    }
}

public record CreateClassQuizCommand(
    int ClassId,
    string Title,
    int MaxScore,
    bool? IsPublished,
    IReadOnlyList<CreateQuizQuestionInput> Questions,
    int CurrentUserId,
    IReadOnlyList<int>? BankItemIds = null)
    : IRequest<ServiceResult<ClassQuizDetailDto>>;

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

public class CreateClassQuizCommandHandler(IAppDbContext db)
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

public record AttachBankQuestionsCommand(int QuizId, IReadOnlyList<int> BankItemIds, int CurrentUserId)
    : IRequest<ServiceResult<ClassQuizDetailDto>>;

public class AttachBankQuestionsCommandValidator : AbstractValidator<AttachBankQuestionsCommand>
{
    public AttachBankQuestionsCommandValidator()
    {
        RuleFor(x => x.QuizId).GreaterThan(0);
        RuleFor(x => x.CurrentUserId).GreaterThan(0);
        RuleFor(x => x.BankItemIds).NotNull().NotEmpty();
    }
}

public class AttachBankQuestionsCommandHandler(IAppDbContext db)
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

public record SubmitQuizAnswerDto(int QuestionId, int ChoiceId);

public record SubmitQuizAttemptCommand(
    int QuizId,
    int CurrentUserId,
    IReadOnlyList<SubmitQuizAnswerDto> Answers)
    : IRequest<ServiceResult<QuizAttemptDto>>;

public class SubmitQuizAttemptCommandValidator : AbstractValidator<SubmitQuizAttemptCommand>
{
    public SubmitQuizAttemptCommandValidator()
    {
        RuleFor(x => x.QuizId).GreaterThan(0);
        RuleFor(x => x.CurrentUserId).GreaterThan(0);
        RuleFor(x => x.Answers).NotNull().NotEmpty();
    }
}

public class SubmitQuizAttemptCommandHandler(IAppDbContext db)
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

public record GetMyQuizAttemptQuery(int QuizId, int CurrentUserId)
    : IRequest<ServiceResult<MyQuizAttemptDto>>;

public class GetMyQuizAttemptQueryHandler(IAppDbContext db)
    : IRequestHandler<GetMyQuizAttemptQuery, ServiceResult<MyQuizAttemptDto>>
{
    public async Task<ServiceResult<MyQuizAttemptDto>> Handle(
        GetMyQuizAttemptQuery request,
        CancellationToken cancellationToken)
    {
        var quiz = await db.ClassQuizzes.FirstOrDefaultAsync(q => q.Id == request.QuizId, cancellationToken);
        if (quiz is null)
            return ServiceResult<MyQuizAttemptDto>.NotFound("Quiz not found.");

        var access = await QuizAuth.EnsureCanViewAsync(db, quiz.ClassId, request.CurrentUserId, cancellationToken);
        if (access.Error is not null)
            return ServiceResult<MyQuizAttemptDto>.Failed(access.Error.Error!, access.Error.StatusCode);

        var attempt = await db.QuizAttempts
            .FirstOrDefaultAsync(
                a => a.QuizId == request.QuizId && a.StudentUserId == request.CurrentUserId,
                cancellationToken);

        return ServiceResult<MyQuizAttemptDto>.Ok(
            new MyQuizAttemptDto(attempt is not null, attempt is null ? null : QuizMap.ToAttempt(attempt, quiz.Title)));
    }
}

internal sealed record QuizViewAccess(ServiceResponse? Error, bool CanManage);

internal static class QuizAuth
{
    public static async Task<string?> CanManageAsync(
        IAppDbContext db,
        CourseClass courseClass,
        int currentUserId,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == currentUserId, cancellationToken);
        if (user is null)
            return "User not found.";

        var role = user.Role.Name;
        if (RoleNames.AdminRoles.Contains(role, StringComparer.OrdinalIgnoreCase))
            return null;

        if (role.Equals(RoleNames.Teacher, StringComparison.OrdinalIgnoreCase)
            && courseClass.TeacherUserId == currentUserId)
            return null;

        return "Only the class teacher or staff can manage quizzes.";
    }

    public static async Task<QuizViewAccess> EnsureCanViewAsync(
        IAppDbContext db,
        int classId,
        int currentUserId,
        CancellationToken cancellationToken)
    {
        var courseClass = await db.CourseClasses.FirstOrDefaultAsync(c => c.Id == classId, cancellationToken);
        if (courseClass is null)
            return new QuizViewAccess(ServiceResult<object>.NotFound("Class not found."), false);

        var manageError = await CanManageAsync(db, courseClass, currentUserId, cancellationToken);
        if (manageError is null)
            return new QuizViewAccess(null, true);

        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == currentUserId, cancellationToken);
        if (user is null)
            return new QuizViewAccess(ServiceResult<object>.NotFound("User not found."), false);

        if (!user.Role.Name.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase))
            return new QuizViewAccess(ServiceResult<object>.Forbidden(manageError), false);

        var enrolled = await db.ClassEnrollments.AnyAsync(e =>
            e.ClassId == classId
            && e.StudentUserId == currentUserId
            && (e.Status == EnrollmentStatus.Active
                || e.Status == EnrollmentStatus.PendingPayment
                || e.Status == EnrollmentStatus.Suspended),
            cancellationToken);
        if (!enrolled)
            return new QuizViewAccess(ServiceResult<object>.Forbidden("Not enrolled in this class."), false);

        return new QuizViewAccess(null, false);
    }

    public static async Task<ServiceResponse?> EnsureActiveStudentAsync(
        IAppDbContext db,
        int classId,
        int currentUserId,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == currentUserId, cancellationToken);
        if (user is null)
            return ServiceResult<object>.NotFound("User not found.");

        if (!user.Role.Name.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase))
            return ServiceResult<object>.Forbidden("Only enrolled students can take quizzes.");

        var enrollment = await db.ClassEnrollments.FirstOrDefaultAsync(e =>
            e.ClassId == classId && e.StudentUserId == currentUserId,
            cancellationToken);
        if (enrollment is null)
            return ServiceResult<object>.Forbidden("Not enrolled in this class.");
        if (enrollment.Status != EnrollmentStatus.Active)
            return ServiceResult<object>.Forbidden("Only active enrollment can take quizzes.");

        return null;
    }
}

internal static class QuizQuestionFactory
{
    public static void CopyFromBank(ClassQuiz quiz, QuestionBankItem item, int sortOrder, int userId)
    {
        var question = quiz.AddQuestion(item.Prompt, item.Type, sortOrder, userId, item.Id);
        foreach (var c in item.Choices.Where(x => !x.IsDeleted).OrderBy(x => x.SortOrder))
            question.AddChoice(c.Text, c.IsCorrect, c.SortOrder, userId);
        question.EnsureValidChoices();
    }
}

internal static class QuizMap
{
    public static ClassQuizDetailDto ToDetail(ClassQuiz quiz) => new(
        quiz.Id,
        quiz.ClassId,
        quiz.Title,
        quiz.MaxScore,
        quiz.IsPublished,
        quiz.Questions
            .Where(q => !q.IsDeleted)
            .OrderBy(q => q.SortOrder)
            .Select(q => new QuizQuestionDto(
                q.Id,
                q.Prompt,
                q.Type,
                q.SortOrder,
                q.BankItemId,
                q.Choices
                    .Where(c => !c.IsDeleted)
                    .OrderBy(c => c.SortOrder)
                    .Select(c => new QuizChoiceDto(c.Id, c.Text, c.SortOrder))
                    .ToList()))
            .ToList());

    public static QuizAttemptDto ToAttempt(QuizAttempt attempt, string quizTitle) => new(
        attempt.Id,
        attempt.QuizId,
        quizTitle,
        attempt.StartedAt,
        attempt.CompletedAt,
        attempt.Score,
        attempt.CorrectCount,
        attempt.TotalQuestions,
        attempt.MaxScore);
}
