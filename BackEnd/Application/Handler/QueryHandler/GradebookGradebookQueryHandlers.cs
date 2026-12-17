using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Gradebook;

public class GetClassGradebookQueryHandler(IUnitOfWork db)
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

        // Completed enrollments stay in the book: their grades are final and they are the
        // only rows that can receive a completion certificate.
        var students = await db.ClassEnrollments
            .Include(e => e.Student)
            .Where(e => e.ClassId == request.ClassId
                && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Completed))
            .OrderBy(e => (e.Student.FirstName + " " + e.Student.LastName))
            .Select(e => new { e.StudentUserId, FullName = (e.Student.FirstName + " " + e.Student.LastName), e.Student.Email, e.Status })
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
                student.Email ?? "",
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
                quizzes.Count,
                student.Status.ToString()));
        }

        return ServiceResult<ClassGradebookDto>.Ok(new ClassGradebookDto(
            courseClass.Id,
            courseClass.Title,
            weights,
            rows));
    }
}


