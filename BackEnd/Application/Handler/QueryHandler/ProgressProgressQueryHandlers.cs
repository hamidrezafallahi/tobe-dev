using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.Gradebook;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Progress;

public class GetMyProgressQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetMyProgressQuery, ServiceResult<List<StudentProgressDto>>>
{
    public async Task<ServiceResult<List<StudentProgressDto>>> Handle(
        GetMyProgressQuery request,
        CancellationToken cancellationToken)
    {
        var enrollments = await db.ClassEnrollments
            .Include(e => e.Class)
            .Where(e => e.StudentUserId == request.CurrentUserId && e.Status == EnrollmentStatus.Active &&
                (request.ClassId == null || e.ClassId == request.ClassId))
            .OrderByDescending(e => e.EnrolledAt).ThenByDescending(e => e.Id)
            .ToListAsync(cancellationToken);

        if (enrollments.Count == 0)
            return ServiceResult<List<StudentProgressDto>>.Ok([]);

        var classIds = enrollments.Select(e => e.ClassId).ToList();
        var studentId = request.CurrentUserId;

        var occurrences = await db.ClassSessionOccurrences
            .Where(o => classIds.Contains(o.ClassId) && o.Status != OccurrenceStatus.Cancelled)
            .Select(o => new { o.Id, o.ClassId })
            .ToListAsync(cancellationToken);
        var occurrenceIds = occurrences.Select(o => o.Id).ToList();

        var marks = occurrenceIds.Count == 0
            ? []
            : await db.AttendanceRecords
                .Where(a => occurrenceIds.Contains(a.OccurrenceId) && a.StudentUserId == studentId)
                .ToListAsync(cancellationToken);

        var assignments = await db.ClassAssignments
            .Where(a => classIds.Contains(a.ClassId))
            .Select(a => new { a.Id, a.ClassId, a.MaxScore })
            .ToListAsync(cancellationToken);
        var assignmentIds = assignments.Select(a => a.Id).ToList();

        var submissions = assignmentIds.Count == 0
            ? []
            : await db.AssignmentSubmissions
                .Where(s => assignmentIds.Contains(s.AssignmentId) && s.StudentUserId == studentId)
                .Select(s => new { s.AssignmentId, s.Status, s.Score })
                .ToListAsync(cancellationToken);

        var quizzes = await db.ClassQuizzes
            .Where(q => classIds.Contains(q.ClassId) && q.IsPublished)
            .Select(q => new { q.Id, q.ClassId, q.MaxScore })
            .ToListAsync(cancellationToken);
        var quizIds = quizzes.Select(q => q.Id).ToList();

        var attempts = quizIds.Count == 0
            ? []
            : await db.QuizAttempts
                .Where(a => quizIds.Contains(a.QuizId) && a.StudentUserId == studentId
                    && a.CompletedAt != null && a.Score != null)
                .Select(a => new { a.QuizId, Score = a.Score!.Value, a.MaxScore })
                .ToListAsync(cancellationToken);

        var rows = new List<StudentProgressDto>(enrollments.Count);
        foreach (var enrollment in enrollments)
        {
            var courseClass = enrollment.Class;
            var classOccurrences = occurrences.Where(o => o.ClassId == courseClass.Id).ToList();
            var presentOrExcused = marks.Count(m =>
                classOccurrences.Any(o => o.Id == m.OccurrenceId)
                && m.Status is AttendanceStatus.Present or AttendanceStatus.Excused);
            int? attendancePct = classOccurrences.Count == 0
                ? null
                : GradebookPolicy.ItemPercent(presentOrExcused, classOccurrences.Count);

            var classAssignments = assignments.Where(a => a.ClassId == courseClass.Id).ToList();
            var hwPercents = new List<int>(classAssignments.Count);
            var completedHw = 0;
            foreach (var assignment in classAssignments)
            {
                var sub = submissions.FirstOrDefault(s => s.AssignmentId == assignment.Id);
                if (sub is not null && sub.Status != SubmissionStatus.Draft)
                    completedHw++;
                if (sub?.Score is int score)
                    hwPercents.Add(GradebookPolicy.ItemPercent(score, assignment.MaxScore));
                else
                    hwPercents.Add(0);
            }
            var homeworkPct = GradebookPolicy.AveragePercent(hwPercents);

            var classQuizzes = quizzes.Where(q => q.ClassId == courseClass.Id).ToList();
            var quizPercents = new List<int>(classQuizzes.Count);
            var completedQuizzes = 0;
            foreach (var quiz in classQuizzes)
            {
                var attempt = attempts.FirstOrDefault(a => a.QuizId == quiz.Id);
                if (attempt is null)
                {
                    quizPercents.Add(0);
                    continue;
                }
                completedQuizzes++;
                var max = attempt.MaxScore is > 0 ? attempt.MaxScore.Value : quiz.MaxScore;
                quizPercents.Add(GradebookPolicy.ItemPercent(attempt.Score, max));
            }
            var quizPct = GradebookPolicy.AveragePercent(quizPercents);

            var resolved = await GradebookWeightResolver.ResolveAsync(db, courseClass, cancellationToken);
            rows.Add(new StudentProgressDto(
                courseClass.Id,
                courseClass.Title,
                courseClass.Level,
                attendancePct,
                presentOrExcused,
                classOccurrences.Count,
                completedHw,
                classAssignments.Count,
                homeworkPct,
                completedQuizzes,
                classQuizzes.Count,
                quizPct,
                GradebookPolicy.Combine(
                    attendancePct,
                    homeworkPct,
                    quizPct,
                    resolved.AttendancePercent,
                    resolved.HomeworkPercent,
                    resolved.QuizzesPercent),
                new GradebookWeightsDto(
                    resolved.AttendancePercent,
                    resolved.HomeworkPercent,
                    resolved.QuizzesPercent,
                    resolved.Source)));
        }

        return ServiceResult<List<StudentProgressDto>>.Ok(rows);
    }
}


