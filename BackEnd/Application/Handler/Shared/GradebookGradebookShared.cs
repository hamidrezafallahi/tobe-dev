using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Gradebook;

internal static class GradebookAuth
{
    public static async Task<string?> CanViewAsync(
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

        return "Only the class teacher or staff can view the gradebook.";
    }

    public static async Task<string?> CanManageCoursePolicyAsync(
        IUnitOfWork db,
        int currentUserId,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == currentUserId, cancellationToken);
        if (user is null)
            return "User not found.";

        if (RoleNames.AdminRoles.Contains(user.Role.Name, StringComparer.OrdinalIgnoreCase))
            return null;

        return "Only staff can set course gradebook weights.";
    }
}

public readonly record struct ResolvedWeights(
    int AttendancePercent,
    int HomeworkPercent,
    int QuizzesPercent,
    string Source);

public static class GradebookWeightResolver
{
    public const string SourceDefault = "Default";
    public const string SourceCourse = "Course";
    public const string SourceClass = "Class";

    public static async Task<ResolvedWeights> ResolveAsync(
        IUnitOfWork db,
        CourseClass courseClass,
        CancellationToken cancellationToken)
    {
        var classPolicy = await db.GradebookWeightPolicies
            .FirstOrDefaultAsync(p => p.ClassId == courseClass.Id, cancellationToken);
        if (classPolicy is not null)
            return new ResolvedWeights(
                classPolicy.AttendancePercent,
                classPolicy.HomeworkPercent,
                classPolicy.QuizzesPercent,
                SourceClass);

        if (courseClass.CourseId is int courseId)
        {
            var coursePolicy = await db.GradebookWeightPolicies
                .FirstOrDefaultAsync(p => p.CourseId == courseId, cancellationToken);
            if (coursePolicy is not null)
                return new ResolvedWeights(
                    coursePolicy.AttendancePercent,
                    coursePolicy.HomeworkPercent,
                    coursePolicy.QuizzesPercent,
                    SourceCourse);
        }

        return new ResolvedWeights(
            GradebookPolicy.AttendancePercent,
            GradebookPolicy.HomeworkPercent,
            GradebookPolicy.QuizzesPercent,
            SourceDefault);
    }
}

public static class GradebookCsvBuilder
{
    public static string ToCsv(ClassGradebookDto book)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(
            "ClassId,ClassTitle,WeightSource,AttendanceWeight,HomeworkWeight,QuizzesWeight,StudentUserId,StudentName,StudentEmail,AttendancePercent,HomeworkPercent,QuizPercent,FinalPercent,PresentOrExcusedCount,OccurrenceCount,GradedAssignmentCount,AssignmentCount,CompletedQuizCount,QuizCount,EnrollmentStatus");
        foreach (var row in book.Rows)
        {
            sb.Append(Csv(book.ClassId.ToString()));
            sb.Append(',');
            sb.Append(Csv(book.ClassTitle));
            sb.Append(',');
            sb.Append(Csv(book.Weights.Source));
            sb.Append(',');
            sb.Append(Csv(book.Weights.AttendancePercent.ToString()));
            sb.Append(',');
            sb.Append(Csv(book.Weights.HomeworkPercent.ToString()));
            sb.Append(',');
            sb.Append(Csv(book.Weights.QuizzesPercent.ToString()));
            sb.Append(',');
            sb.Append(Csv(row.StudentUserId.ToString()));
            sb.Append(',');
            sb.Append(Csv(row.StudentName));
            sb.Append(',');
            sb.Append(Csv(row.StudentEmail));
            sb.Append(',');
            sb.Append(Csv(row.AttendancePercent?.ToString() ?? ""));
            sb.Append(',');
            sb.Append(Csv(row.HomeworkPercent?.ToString() ?? ""));
            sb.Append(',');
            sb.Append(Csv(row.QuizPercent?.ToString() ?? ""));
            sb.Append(',');
            sb.Append(Csv(row.FinalPercent.ToString()));
            sb.Append(',');
            sb.Append(Csv(row.PresentOrExcusedCount.ToString()));
            sb.Append(',');
            sb.Append(Csv(row.OccurrenceCount.ToString()));
            sb.Append(',');
            sb.Append(Csv(row.GradedAssignmentCount.ToString()));
            sb.Append(',');
            sb.Append(Csv(row.AssignmentCount.ToString()));
            sb.Append(',');
            sb.Append(Csv(row.CompletedQuizCount.ToString()));
            sb.Append(',');
            sb.Append(Csv(row.QuizCount.ToString()));
            sb.Append(',');
            sb.Append(Csv(row.EnrollmentStatus));
            sb.AppendLine();
        }
        return sb.ToString();
    }

    private static string Csv(string value)
    {
        if (value.Contains('"') || value.Contains(',') || value.Contains('\n') || value.Contains('\r'))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }
}


