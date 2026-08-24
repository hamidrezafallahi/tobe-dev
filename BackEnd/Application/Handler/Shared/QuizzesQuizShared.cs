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

public record SubmitQuizAnswerDto(int QuestionId, int ChoiceId);

internal sealed record QuizViewAccess(ServiceResponse? Error, bool CanManage);

internal static class QuizAuth
{
    public static async Task<string?> CanManageAsync(
        IUnitOfWork db,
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
        IUnitOfWork db,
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
        IUnitOfWork db,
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


