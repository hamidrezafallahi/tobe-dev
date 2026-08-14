using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Gradebook;

public record GetClassGradebookQuery(int ClassId, int CurrentUserId)
    : IRequest<ServiceResult<ClassGradebookDto>>;

public class GetClassGradebookQueryHandler(IAppDbContext db)
    : IRequestHandler<GetClassGradebookQuery, ServiceResult<ClassGradebookDto>>
{
    public async Task<ServiceResult<ClassGradebookDto>> Handle(
        GetClassGradebookQuery request,
        CancellationToken cancellationToken)
    {
        var courseClass = await db.CourseClasses
            .FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<ClassGradebookDto>.NotFound("Class not found.");

        var manageError = await GradebookAuth.CanViewAsync(
            db, courseClass, request.CurrentUserId, cancellationToken);
        if (manageError is not null)
            return ServiceResult<ClassGradebookDto>.Forbidden(manageError);

        var students = await db.ClassEnrollments
            .Include(e => e.Student)
            .Where(e => e.ClassId == request.ClassId && e.Status == EnrollmentStatus.Active)
            .OrderBy(e => e.Student.FullName)
            .Select(e => new { e.StudentUserId, e.Student.FullName, e.Student.Email })
            .ToListAsync(cancellationToken);

        var occurrences = await db.ClassSessionOccurrences
            .Where(o => o.ClassId == request.ClassId && o.Status != OccurrenceStatus.Cancelled)
            .Select(o => o.Id)
            .ToListAsync(cancellationToken);

        var marks = occurrences.Count == 0
            ? []
            : await db.AttendanceRecords
                .Where(a => occurrences.Contains(a.OccurrenceId))
                .ToListAsync(cancellationToken);

        var assignments = await db.ClassAssignments
            .Where(a => a.ClassId == request.ClassId)
            .Select(a => new { a.Id, a.MaxScore })
            .ToListAsync(cancellationToken);
        var assignmentIds = assignments.Select(a => a.Id).ToList();
        var maxByAssignment = assignments.ToDictionary(a => a.Id, a => a.MaxScore);

        var submissions = assignmentIds.Count == 0
            ? []
            : await db.AssignmentSubmissions
                .Where(s => assignmentIds.Contains(s.AssignmentId) && s.Score != null)
                .Select(s => new { s.AssignmentId, s.StudentUserId, Score = s.Score!.Value })
                .ToListAsync(cancellationToken);

        var quizzes = await db.ClassQuizzes
            .Where(q => q.ClassId == request.ClassId && q.IsPublished)
            .Select(q => new { q.Id, q.MaxScore })
            .ToListAsync(cancellationToken);
        var quizIds = quizzes.Select(q => q.Id).ToList();
        var maxByQuiz = quizzes.ToDictionary(q => q.Id, q => q.MaxScore);

        var attempts = quizIds.Count == 0
            ? []
            : await db.QuizAttempts
                .Where(a => quizIds.Contains(a.QuizId) && a.CompletedAt != null && a.Score != null)
                .Select(a => new { a.QuizId, a.StudentUserId, Score = a.Score!.Value, a.MaxScore })
                .ToListAsync(cancellationToken);

        var resolved = await GradebookWeightResolver.ResolveAsync(db, courseClass, cancellationToken);
        var weights = new GradebookWeightsDto(
            resolved.AttendancePercent,
            resolved.HomeworkPercent,
            resolved.QuizzesPercent,
            resolved.Source);

        var rows = new List<GradebookRowDto>();
        foreach (var student in students)
        {
            var presentOrExcused = marks.Count(m =>
                m.StudentUserId == student.StudentUserId
                && m.Status is AttendanceStatus.Present or AttendanceStatus.Excused);
            int? attendancePct = occurrences.Count == 0
                ? null
                : GradebookPolicy.ItemPercent(presentOrExcused, occurrences.Count);

            var hwPercents = new List<int>(assignments.Count);
            var gradedHw = 0;
            foreach (var assignment in assignments)
            {
                var sub = submissions.FirstOrDefault(s =>
                    s.AssignmentId == assignment.Id && s.StudentUserId == student.StudentUserId);
                if (sub is null)
                {
                    hwPercents.Add(0);
                    continue;
                }
                gradedHw++;
                hwPercents.Add(GradebookPolicy.ItemPercent(sub.Score, maxByAssignment[assignment.Id]));
            }
            var homeworkPct = GradebookPolicy.AveragePercent(hwPercents);

            var quizPercents = new List<int>(quizzes.Count);
            var completedQuizzes = 0;
            foreach (var quiz in quizzes)
            {
                var attempt = attempts.FirstOrDefault(a =>
                    a.QuizId == quiz.Id && a.StudentUserId == student.StudentUserId);
                if (attempt is null)
                {
                    quizPercents.Add(0);
                    continue;
                }
                completedQuizzes++;
                var max = attempt.MaxScore is > 0 ? attempt.MaxScore.Value : maxByQuiz[quiz.Id];
                quizPercents.Add(GradebookPolicy.ItemPercent(attempt.Score, max));
            }
            var quizPct = GradebookPolicy.AveragePercent(quizPercents);

            rows.Add(new GradebookRowDto(
                student.StudentUserId,
                student.FullName,
                student.Email,
                attendancePct,
                homeworkPct,
                quizPct,
                GradebookPolicy.Combine(
                    attendancePct,
                    homeworkPct,
                    quizPct,
                    resolved.AttendancePercent,
                    resolved.HomeworkPercent,
                    resolved.QuizzesPercent),
                presentOrExcused,
                occurrences.Count,
                gradedHw,
                assignments.Count,
                completedQuizzes,
                quizzes.Count));
        }

        return ServiceResult<ClassGradebookDto>.Ok(new ClassGradebookDto(
            courseClass.Id,
            courseClass.Title,
            weights,
            rows));
    }
}

internal static class GradebookAuth
{
    public static async Task<string?> CanViewAsync(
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

        return "Only the class teacher or staff can view the gradebook.";
    }

    public static async Task<string?> CanManageCoursePolicyAsync(
        IAppDbContext db,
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
        IAppDbContext db,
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

public record UpsertGradebookWeightsCommand(
    int? ClassId,
    int? CourseId,
    int AttendancePercent,
    int HomeworkPercent,
    int QuizzesPercent,
    int CurrentUserId)
    : IRequest<ServiceResult<GradebookWeightsDto>>;

public class UpsertGradebookWeightsCommandHandler(IAppDbContext db)
    : IRequestHandler<UpsertGradebookWeightsCommand, ServiceResult<GradebookWeightsDto>>
{
    public async Task<ServiceResult<GradebookWeightsDto>> Handle(
        UpsertGradebookWeightsCommand request,
        CancellationToken cancellationToken)
    {
        var hasClass = request.ClassId is > 0;
        var hasCourse = request.CourseId is > 0;
        if (hasClass == hasCourse)
            return ServiceResult<GradebookWeightsDto>.Failed("Provide either classId or courseId.");

        try
        {
            GradebookWeightPolicy.EnsureValid(
                request.AttendancePercent,
                request.HomeworkPercent,
                request.QuizzesPercent);
        }
        catch (DomainException ex)
        {
            return ServiceResult<GradebookWeightsDto>.Failed(ex.Message);
        }

        if (hasClass)
        {
            var courseClass = await db.CourseClasses
                .FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
            if (courseClass is null)
                return ServiceResult<GradebookWeightsDto>.NotFound("Class not found.");

            var manageError = await GradebookAuth.CanViewAsync(
                db, courseClass, request.CurrentUserId, cancellationToken);
            if (manageError is not null)
                return ServiceResult<GradebookWeightsDto>.Forbidden(manageError);

            var existing = await db.GradebookWeightPolicies
                .FirstOrDefaultAsync(p => p.ClassId == request.ClassId, cancellationToken);
            try
            {
                if (existing is null)
                {
                    existing = GradebookWeightPolicy.ForClass(
                        request.ClassId!.Value,
                        request.AttendancePercent,
                        request.HomeworkPercent,
                        request.QuizzesPercent,
                        request.CurrentUserId);
                    db.GradebookWeightPolicies.Add(existing);
                }
                else
                {
                    existing.Update(
                        request.AttendancePercent,
                        request.HomeworkPercent,
                        request.QuizzesPercent,
                        request.CurrentUserId);
                }
            }
            catch (DomainException ex)
            {
                return ServiceResult<GradebookWeightsDto>.Failed(ex.Message);
            }

            await db.SaveChangesAsync(cancellationToken);
            return ServiceResult<GradebookWeightsDto>.Ok(new GradebookWeightsDto(
                existing.AttendancePercent,
                existing.HomeworkPercent,
                existing.QuizzesPercent,
                GradebookWeightResolver.SourceClass));
        }

        var courseAuth = await GradebookAuth.CanManageCoursePolicyAsync(
            db, request.CurrentUserId, cancellationToken);
        if (courseAuth is not null)
            return ServiceResult<GradebookWeightsDto>.Forbidden(courseAuth);

        var course = await db.Courses.FirstOrDefaultAsync(c => c.Id == request.CourseId, cancellationToken);
        if (course is null)
            return ServiceResult<GradebookWeightsDto>.NotFound("Course not found.");

        var courseRow = await db.GradebookWeightPolicies
            .FirstOrDefaultAsync(p => p.CourseId == request.CourseId, cancellationToken);
        try
        {
            if (courseRow is null)
            {
                courseRow = GradebookWeightPolicy.ForCourse(
                    request.CourseId!.Value,
                    request.AttendancePercent,
                    request.HomeworkPercent,
                    request.QuizzesPercent,
                    request.CurrentUserId);
                db.GradebookWeightPolicies.Add(courseRow);
            }
            else
            {
                courseRow.Update(
                    request.AttendancePercent,
                    request.HomeworkPercent,
                    request.QuizzesPercent,
                    request.CurrentUserId);
            }
        }
        catch (DomainException ex)
        {
            return ServiceResult<GradebookWeightsDto>.Failed(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<GradebookWeightsDto>.Ok(new GradebookWeightsDto(
            courseRow.AttendancePercent,
            courseRow.HomeworkPercent,
            courseRow.QuizzesPercent,
            GradebookWeightResolver.SourceCourse));
    }
}

public static class GradebookCsvBuilder
{
    public static string ToCsv(ClassGradebookDto book)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(
            "ClassId,ClassTitle,WeightSource,AttendanceWeight,HomeworkWeight,QuizzesWeight,StudentUserId,StudentName,StudentEmail,AttendancePercent,HomeworkPercent,QuizPercent,FinalPercent,PresentOrExcusedCount,OccurrenceCount,GradedAssignmentCount,AssignmentCount,CompletedQuizCount,QuizCount");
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
