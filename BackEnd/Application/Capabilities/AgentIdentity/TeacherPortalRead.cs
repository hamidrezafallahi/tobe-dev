using LanguageInstitute.Application.Capabilities.PublicContent;
using LanguageInstitute.Application.Features.Gradebook;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Capabilities.AgentIdentity;

public sealed record TeacherProfileCard(string FullName, string Role);
public sealed record TeacherClassCard(int Id, string Title, string Level, int TermId, int Capacity, string DeliveryMode);
public sealed record TeacherRosterCard(int Id, int StudentReference, string StudentName);
public sealed record TeacherScheduleCard(int Id, DateTime StartsAtUtc, DateTime EndsAtUtc, string Status);
public sealed record TeacherLiveCard(int Id, DateTime StartedAt, DateTime? EndedAt, string Status);
public sealed record TeacherAttendanceCard(int Id, int StudentReference, string StudentName, string? Status);
public sealed record TeacherAssignmentCard(int Id, string Title, DateTime DueAtUtc, int MaxScore, string SubmissionType, bool AllowLate);
public sealed record TeacherSubmissionCard(int Id, int StudentReference, string StudentName, DateTime? SubmittedAt, string Status, int? Score);
public sealed record TeacherGradeCard(int Id, string StudentName, string EnrollmentStatus, int? AttendancePercent, int? HomeworkPercent, int? QuizPercent, int FinalPercent);

public sealed record GetAgentTeacherProfile(int TeacherId) : IRequest<DiscoveryResult<TeacherProfileCard>>;
public sealed record ListAgentTeachingClasses(int TeacherId, int AfterId, int Limit) : IRequest<DiscoveryResult<DiscoveryPage<TeacherClassCard>>>;
public sealed record ListAgentTeachingRoster(int TeacherId, int ClassId, int AfterId, int Limit) : IRequest<DiscoveryResult<DiscoveryPage<TeacherRosterCard>>>;
public sealed record ListAgentTeachingSchedule(int TeacherId, int ClassId, int AfterId, int Limit) : IRequest<DiscoveryResult<DiscoveryPage<TeacherScheduleCard>>>;
public sealed record ListAgentTeachingLiveSessions(int TeacherId, int ClassId, int AfterId, int Limit) : IRequest<DiscoveryResult<DiscoveryPage<TeacherLiveCard>>>;
public sealed record ListAgentTeachingAttendance(int TeacherId, int OccurrenceId, int AfterId, int Limit) : IRequest<DiscoveryResult<DiscoveryPage<TeacherAttendanceCard>>>;
public sealed record ListAgentTeachingAssignments(int TeacherId, int ClassId, int AfterId, int Limit) : IRequest<DiscoveryResult<DiscoveryPage<TeacherAssignmentCard>>>;
public sealed record ListAgentTeachingSubmissions(int TeacherId, int AssignmentId, int AfterId, int Limit) : IRequest<DiscoveryResult<DiscoveryPage<TeacherSubmissionCard>>>;
public sealed record ListAgentTeachingGradebook(int TeacherId, int ClassId, int AfterId, int Limit) : IRequest<DiscoveryResult<DiscoveryPage<TeacherGradeCard>>>;

public sealed class TeacherPortalReadHandler(IUnitOfWork db, ISender sender) :
    IRequestHandler<GetAgentTeacherProfile, DiscoveryResult<TeacherProfileCard>>,
    IRequestHandler<ListAgentTeachingClasses, DiscoveryResult<DiscoveryPage<TeacherClassCard>>>,
    IRequestHandler<ListAgentTeachingRoster, DiscoveryResult<DiscoveryPage<TeacherRosterCard>>>,
    IRequestHandler<ListAgentTeachingSchedule, DiscoveryResult<DiscoveryPage<TeacherScheduleCard>>>,
    IRequestHandler<ListAgentTeachingLiveSessions, DiscoveryResult<DiscoveryPage<TeacherLiveCard>>>,
    IRequestHandler<ListAgentTeachingAttendance, DiscoveryResult<DiscoveryPage<TeacherAttendanceCard>>>,
    IRequestHandler<ListAgentTeachingAssignments, DiscoveryResult<DiscoveryPage<TeacherAssignmentCard>>>,
    IRequestHandler<ListAgentTeachingSubmissions, DiscoveryResult<DiscoveryPage<TeacherSubmissionCard>>>,
    IRequestHandler<ListAgentTeachingGradebook, DiscoveryResult<DiscoveryPage<TeacherGradeCard>>>
{
    private static bool Valid(int teacher, int afterId, int limit) => teacher > 0 && DiscoveryRules.Page(afterId, limit);
    private IQueryable<CourseClass> Assigned(int teacher) => db.CourseClasses.AsNoTracking()
        .Where(c => !c.IsDeleted && c.TeacherUserId == teacher &&
            db.Users.Any(u => u.Id == teacher && u.IsActive && !u.IsDeleted && !u.MustChangePassword &&
                u.Role.Name == "Teacher" && u.Role.IsActive && !u.Role.IsDeleted));
    private static DiscoveryResult<T> Missing<T>() where T : class => new(false, "not_found", null);
    private static string Clip(string value) => DiscoveryRules.Clip(value, 200);

    public async Task<DiscoveryResult<TeacherProfileCard>> Handle(GetAgentTeacherProfile r, CancellationToken ct)
    {
        var row = await db.Users.AsNoTracking().Where(u => u.Id == r.TeacherId && !u.IsDeleted && u.IsActive &&
            !u.MustChangePassword && u.Role.Name == "Teacher" && u.Role.IsActive && !u.Role.IsDeleted)
            .Select(u => new TeacherProfileCard((u.FirstName + " " + u.LastName), u.Role.Name)).SingleOrDefaultAsync(ct);
        return row == null ? Missing<TeacherProfileCard>() : new(true, null, row);
    }

    public async Task<DiscoveryResult<DiscoveryPage<TeacherClassCard>>> Handle(ListAgentTeachingClasses r, CancellationToken ct)
    {
        if (!Valid(r.TeacherId, r.AfterId, r.Limit)) return DiscoveryRules.Invalid<DiscoveryPage<TeacherClassCard>>();
        var rows = await Assigned(r.TeacherId).Where(c => c.Id > r.AfterId).OrderBy(c => c.Id).Take(r.Limit + 1)
            .Select(c => new { c.Id, c.Title, c.Level, c.TermId, c.Capacity, c.DeliveryMode }).ToListAsync(ct);
        return DiscoveryRules.PageOf(rows.Select(c => new TeacherClassCard(c.Id, Clip(c.Title), c.Level,
            c.TermId, c.Capacity, c.DeliveryMode.ToString())).ToList(), r.Limit, c => c.Id);
    }

    public async Task<DiscoveryResult<DiscoveryPage<TeacherRosterCard>>> Handle(ListAgentTeachingRoster r, CancellationToken ct)
    {
        if (!Valid(r.TeacherId, r.AfterId, r.Limit) || r.ClassId <= 0) return DiscoveryRules.Invalid<DiscoveryPage<TeacherRosterCard>>();
        var classes = Assigned(r.TeacherId).Where(c => c.Id == r.ClassId);
        if (!await classes.AnyAsync(ct)) return Missing<DiscoveryPage<TeacherRosterCard>>();
        var rows = await db.ClassEnrollments.AsNoTracking().Where(e => !e.IsDeleted && e.Status == EnrollmentStatus.Active &&
            e.Id > r.AfterId && classes.Any(c => c.Id == e.ClassId)).OrderBy(e => e.Id).Take(r.Limit + 1)
            .Select(e => new { e.Id, e.StudentUserId, FullName = (e.Student.FirstName + " " + e.Student.LastName) }).ToListAsync(ct);
        return DiscoveryRules.PageOf(rows.Select(e => new TeacherRosterCard(e.Id, e.StudentUserId, Clip(e.FullName))).ToList(), r.Limit, e => e.Id);
    }

    public async Task<DiscoveryResult<DiscoveryPage<TeacherScheduleCard>>> Handle(ListAgentTeachingSchedule r, CancellationToken ct)
    {
        if (!Valid(r.TeacherId, r.AfterId, r.Limit) || r.ClassId <= 0) return DiscoveryRules.Invalid<DiscoveryPage<TeacherScheduleCard>>();
        var classes = Assigned(r.TeacherId).Where(c => c.Id == r.ClassId);
        if (!await classes.AnyAsync(ct)) return Missing<DiscoveryPage<TeacherScheduleCard>>();
        var rows = await db.ClassSessionOccurrences.AsNoTracking().Where(o => !o.IsDeleted && o.Id > r.AfterId &&
            classes.Any(c => c.Id == o.ClassId)).OrderBy(o => o.Id).Take(r.Limit + 1)
            .Select(o => new { o.Id, o.StartsAtUtc, o.EndsAtUtc, o.Status }).ToListAsync(ct);
        return DiscoveryRules.PageOf(rows.Select(o => new TeacherScheduleCard(o.Id, o.StartsAtUtc, o.EndsAtUtc,
            o.Status.ToString())).ToList(), r.Limit, o => o.Id);
    }

    public async Task<DiscoveryResult<DiscoveryPage<TeacherLiveCard>>> Handle(ListAgentTeachingLiveSessions r, CancellationToken ct)
    {
        if (!Valid(r.TeacherId, r.AfterId, r.Limit) || r.ClassId <= 0) return DiscoveryRules.Invalid<DiscoveryPage<TeacherLiveCard>>();
        var classes = Assigned(r.TeacherId).Where(c => c.Id == r.ClassId);
        if (!await classes.AnyAsync(ct)) return Missing<DiscoveryPage<TeacherLiveCard>>();
        var rows = await db.LiveSessions.AsNoTracking().Where(s => !s.IsDeleted && s.TeacherUserId == r.TeacherId &&
            s.Id > r.AfterId && classes.Any(c => c.Id == s.ClassId)).OrderBy(s => s.Id).Take(r.Limit + 1)
            .Select(s => new { s.Id, s.StartedAt, s.EndedAt, s.Status }).ToListAsync(ct);
        return DiscoveryRules.PageOf(rows.Select(s => new TeacherLiveCard(s.Id, s.StartedAt, s.EndedAt,
            s.Status.ToString())).ToList(), r.Limit, s => s.Id);
    }

    public async Task<DiscoveryResult<DiscoveryPage<TeacherAttendanceCard>>> Handle(ListAgentTeachingAttendance r, CancellationToken ct)
    {
        if (!Valid(r.TeacherId, r.AfterId, r.Limit) || r.OccurrenceId <= 0) return DiscoveryRules.Invalid<DiscoveryPage<TeacherAttendanceCard>>();
        var classes = Assigned(r.TeacherId);
        var occurrences = db.ClassSessionOccurrences.AsNoTracking().Where(o => !o.IsDeleted &&
            o.Id == r.OccurrenceId && classes.Any(c => c.Id == o.ClassId));
        if (!await occurrences.AnyAsync(ct)) return Missing<DiscoveryPage<TeacherAttendanceCard>>();
        var rows = await db.ClassEnrollments.AsNoTracking().Where(e => !e.IsDeleted && e.Status == EnrollmentStatus.Active &&
            e.Id > r.AfterId && occurrences.Any(o => o.ClassId == e.ClassId)).OrderBy(e => e.Id).Take(r.Limit + 1)
            .Select(e => new { e.Id, e.StudentUserId, FullName = (e.Student.FirstName + " " + e.Student.LastName) }).ToListAsync(ct);
        var students = rows.Select(e => e.StudentUserId).ToArray();
        var marks = await db.AttendanceRecords.AsNoTracking().Where(a => !a.IsDeleted &&
            a.OccurrenceId == r.OccurrenceId && students.Contains(a.StudentUserId) && occurrences.Any(o => o.Id == a.OccurrenceId))
            .Select(a => new { a.StudentUserId, a.Status }).ToListAsync(ct);
        return DiscoveryRules.PageOf(rows.Select(e => new TeacherAttendanceCard(e.Id, e.StudentUserId, Clip(e.FullName),
            marks.SingleOrDefault(a => a.StudentUserId == e.StudentUserId)?.Status.ToString())).ToList(), r.Limit, e => e.Id);
    }

    public async Task<DiscoveryResult<DiscoveryPage<TeacherAssignmentCard>>> Handle(ListAgentTeachingAssignments r, CancellationToken ct)
    {
        if (!Valid(r.TeacherId, r.AfterId, r.Limit) || r.ClassId <= 0) return DiscoveryRules.Invalid<DiscoveryPage<TeacherAssignmentCard>>();
        var classes = Assigned(r.TeacherId).Where(c => c.Id == r.ClassId);
        if (!await classes.AnyAsync(ct)) return Missing<DiscoveryPage<TeacherAssignmentCard>>();
        var rows = await db.ClassAssignments.AsNoTracking().Where(a => !a.IsDeleted && a.Id > r.AfterId &&
            classes.Any(c => c.Id == a.ClassId)).OrderBy(a => a.Id).Take(r.Limit + 1)
            .Select(a => new { a.Id, a.Title, a.DueAtUtc, a.MaxScore, a.SubmissionType, a.AllowLate }).ToListAsync(ct);
        return DiscoveryRules.PageOf(rows.Select(a => new TeacherAssignmentCard(a.Id, Clip(a.Title), a.DueAtUtc,
            a.MaxScore, a.SubmissionType.ToString(), a.AllowLate)).ToList(), r.Limit, a => a.Id);
    }

    public async Task<DiscoveryResult<DiscoveryPage<TeacherSubmissionCard>>> Handle(ListAgentTeachingSubmissions r, CancellationToken ct)
    {
        if (!Valid(r.TeacherId, r.AfterId, r.Limit) || r.AssignmentId <= 0) return DiscoveryRules.Invalid<DiscoveryPage<TeacherSubmissionCard>>();
        var classes = Assigned(r.TeacherId);
        var assignments = db.ClassAssignments.AsNoTracking().Where(a => !a.IsDeleted &&
            a.Id == r.AssignmentId && classes.Any(c => c.Id == a.ClassId));
        if (!await assignments.AnyAsync(ct)) return Missing<DiscoveryPage<TeacherSubmissionCard>>();
        var rows = await db.AssignmentSubmissions.AsNoTracking().Where(s => !s.IsDeleted && s.Id > r.AfterId &&
            s.Status != SubmissionStatus.Draft && assignments.Any(a => a.Id == s.AssignmentId))
            .OrderBy(s => s.Id).Take(r.Limit + 1)
            .Select(s => new { s.Id, s.StudentUserId, FullName = (s.Student.FirstName + " " + s.Student.LastName), s.SubmittedAt, s.Status, s.Score }).ToListAsync(ct);
        return DiscoveryRules.PageOf(rows.Select(s => new TeacherSubmissionCard(s.Id, s.StudentUserId, Clip(s.FullName),
            s.SubmittedAt, s.Status.ToString(), s.Score)).ToList(), r.Limit, s => s.Id);
    }

    public async Task<DiscoveryResult<DiscoveryPage<TeacherGradeCard>>> Handle(ListAgentTeachingGradebook r, CancellationToken ct)
    {
        if (!Valid(r.TeacherId, r.AfterId, r.Limit) || r.ClassId <= 0) return DiscoveryRules.Invalid<DiscoveryPage<TeacherGradeCard>>();
        if (!await Assigned(r.TeacherId).AnyAsync(c => c.Id == r.ClassId, ct)) return Missing<DiscoveryPage<TeacherGradeCard>>();
        // Existing gradebook computes attendance, homework, quizzes and weighting. Keep its calculation authoritative.
        var book = await sender.Send(new GetClassGradebookQuery(r.ClassId, r.TeacherId), ct);
        if (!book.IsSuccess || book.Data == null) return Missing<DiscoveryPage<TeacherGradeCard>>();
        var rows = book.Data.Rows.Where(s => s.StudentUserId > r.AfterId).OrderBy(s => s.StudentUserId).Take(r.Limit + 1)
            .Select(s => new TeacherGradeCard(s.StudentUserId, Clip(s.StudentName), s.EnrollmentStatus,
                s.AttendancePercent, s.HomeworkPercent, s.QuizPercent, s.FinalPercent)).ToList();
        return DiscoveryRules.PageOf(rows, r.Limit, s => s.Id);
    }
}
