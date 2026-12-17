using LanguageInstitute.Application.Capabilities.PublicContent;
using LanguageInstitute.Application.Common.Authorization;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.Progress;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Capabilities.AgentIdentity;

// Minimal read models, not REST admin DTOs. UserId is an internal server-derived subject.
public sealed record StudentProfileCard(string FullName, string Role);
public sealed record StudentScheduleCard(int Id, int ClassId, string ClassTitle, DateTime StartsAtUtc, DateTime EndsAtUtc, string Status);
public sealed record StudentAssignmentCard(int Id, int ClassId, string Title, DateTime DueAtUtc, int MaxScore, string? SubmissionStatus, int? Score, string? Feedback);
public sealed record StudentAttendanceCard(int Id, int ClassId, int OccurrenceId, DateTime StartsAtUtc, string Status);
public sealed record StudentInvoiceCard(int Id, int? EnrollmentId, DateOnly IssueDate, DateOnly DueDate, string StoredStatus, decimal TotalAmount, decimal DiscountAmount, decimal PaidAmount, decimal RemainingAmount, string Currency);
public sealed record StudentLibraryCard(int Id, string Title, string MediaType);
public sealed record StudentLiveCard(int Id, int ClassId, string ClassTitle, DateTime StartedAt);
public sealed record StudentNotificationCard(int Id, string Title, string Body, DateTime SentAt, bool IsRead);

public sealed record GetAgentStudentProfile(int UserId) : IRequest<DiscoveryResult<StudentProfileCard>>;
public sealed record ListAgentStudentSchedule(int UserId, int AfterId, int Limit) : IRequest<DiscoveryResult<DiscoveryPage<StudentScheduleCard>>>;
public sealed record ListAgentStudentAssignments(int UserId, int AfterId, int Limit) : IRequest<DiscoveryResult<DiscoveryPage<StudentAssignmentCard>>>;
public sealed record ListAgentStudentAttendance(int UserId, int AfterId, int Limit) : IRequest<DiscoveryResult<DiscoveryPage<StudentAttendanceCard>>>;
public sealed record GetAgentStudentProgress(int UserId, int ClassId) : IRequest<DiscoveryResult<StudentProgressDto>>;
public sealed record ListAgentStudentInvoices(int UserId, int AfterId, int Limit) : IRequest<DiscoveryResult<DiscoveryPage<StudentInvoiceCard>>>;
public sealed record ListAgentStudentLibrary(int UserId, int AfterId, int Limit) : IRequest<DiscoveryResult<DiscoveryPage<StudentLibraryCard>>>;
public sealed record ListAgentStudentLiveSessions(int UserId, int AfterId, int Limit) : IRequest<DiscoveryResult<DiscoveryPage<StudentLiveCard>>>;
public sealed record ListAgentStudentNotifications(int UserId, int AfterId, int Limit) : IRequest<DiscoveryResult<DiscoveryPage<StudentNotificationCard>>>;

public sealed class StudentPortalReadHandler(IUnitOfWork db, ISender sender) :
    IRequestHandler<GetAgentStudentProfile, DiscoveryResult<StudentProfileCard>>,
    IRequestHandler<ListAgentStudentSchedule, DiscoveryResult<DiscoveryPage<StudentScheduleCard>>>,
    IRequestHandler<ListAgentStudentAssignments, DiscoveryResult<DiscoveryPage<StudentAssignmentCard>>>,
    IRequestHandler<ListAgentStudentAttendance, DiscoveryResult<DiscoveryPage<StudentAttendanceCard>>>,
    IRequestHandler<GetAgentStudentProgress, DiscoveryResult<StudentProgressDto>>,
    IRequestHandler<ListAgentStudentInvoices, DiscoveryResult<DiscoveryPage<StudentInvoiceCard>>>,
    IRequestHandler<ListAgentStudentLibrary, DiscoveryResult<DiscoveryPage<StudentLibraryCard>>>,
    IRequestHandler<ListAgentStudentLiveSessions, DiscoveryResult<DiscoveryPage<StudentLiveCard>>>,
    IRequestHandler<ListAgentStudentNotifications, DiscoveryResult<DiscoveryPage<StudentNotificationCard>>>
{
    private static bool Valid(int user, int afterId, int limit) => user > 0 && DiscoveryRules.Page(afterId, limit);

    public async Task<DiscoveryResult<StudentProfileCard>> Handle(GetAgentStudentProfile request, CancellationToken ct)
    {
        var row = await db.Users.AsNoTracking().Where(u => u.Id == request.UserId && !u.IsDeleted &&
            u.IsActive && !u.MustChangePassword && u.Role.Name == "Student")
            .Select(u => new StudentProfileCard((u.FirstName + " " + u.LastName), u.Role.Name)).SingleOrDefaultAsync(ct);
        return row == null ? new(false, "not_found", null) : new(true, null, row);
    }

    public async Task<DiscoveryResult<DiscoveryPage<StudentScheduleCard>>> Handle(ListAgentStudentSchedule request, CancellationToken ct)
    {
        if (!Valid(request.UserId, request.AfterId, request.Limit)) return DiscoveryRules.Invalid<DiscoveryPage<StudentScheduleCard>>();
        var ids = await ClassContentAccess.GetStudentViewerClassIdsAsync(db, request.UserId, ct);
        var rows = await db.ClassSessionOccurrences.AsNoTracking()
            .Where(o => !o.IsDeleted && ids.Contains(o.ClassId) && o.Id > request.AfterId && o.Status != OccurrenceStatus.Cancelled)
            .OrderBy(o => o.Id).Take(request.Limit + 1)
            .Select(o => new { o.Id, o.ClassId, Title = o.Class.Title, o.StartsAtUtc, o.EndsAtUtc, o.Status }).ToListAsync(ct);
        return DiscoveryRules.PageOf(rows.Select(o => new StudentScheduleCard(o.Id, o.ClassId,
            DiscoveryRules.Clip(o.Title, 200), o.StartsAtUtc, o.EndsAtUtc, o.Status.ToString())).ToList(), request.Limit, o => o.Id);
    }

    public async Task<DiscoveryResult<DiscoveryPage<StudentAssignmentCard>>> Handle(ListAgentStudentAssignments request, CancellationToken ct)
    {
        if (!Valid(request.UserId, request.AfterId, request.Limit)) return DiscoveryRules.Invalid<DiscoveryPage<StudentAssignmentCard>>();
        var ids = await ClassContentAccess.GetStudentViewerClassIdsAsync(db, request.UserId, ct);
        var rows = await db.ClassAssignments.AsNoTracking()
            .Where(a => !a.IsDeleted && ids.Contains(a.ClassId) && a.Id > request.AfterId)
            .OrderBy(a => a.Id).Take(request.Limit + 1)
            .Select(a => new { a.Id, a.ClassId, a.Title, a.DueAtUtc, a.MaxScore }).ToListAsync(ct);
        var assignmentIds = rows.Select(a => a.Id).ToArray();
        var submissions = await db.AssignmentSubmissions.AsNoTracking()
            .Where(s => !s.IsDeleted && s.StudentUserId == request.UserId && assignmentIds.Contains(s.AssignmentId))
            .Select(s => new { s.AssignmentId, s.Status, s.Score, s.Feedback }).ToListAsync(ct);
        var result = rows.Select(a =>
        {
            var s = submissions.SingleOrDefault(x => x.AssignmentId == a.Id);
            return new StudentAssignmentCard(a.Id, a.ClassId, DiscoveryRules.Clip(a.Title, 200), a.DueAtUtc,
                a.MaxScore, s?.Status.ToString(), s?.Score, s?.Feedback is string feedback ? DiscoveryRules.Clip(feedback, 1000) : null);
        }).ToList();
        return DiscoveryRules.PageOf(result, request.Limit, a => a.Id);
    }

    public async Task<DiscoveryResult<DiscoveryPage<StudentAttendanceCard>>> Handle(ListAgentStudentAttendance request, CancellationToken ct)
    {
        if (!Valid(request.UserId, request.AfterId, request.Limit)) return DiscoveryRules.Invalid<DiscoveryPage<StudentAttendanceCard>>();
        var ids = await ClassContentAccess.GetStudentViewerClassIdsAsync(db, request.UserId, ct);
        var rows = await db.AttendanceRecords.AsNoTracking()
            .Where(a => !a.IsDeleted && a.StudentUserId == request.UserId && ids.Contains(a.Occurrence.ClassId) && a.Id > request.AfterId)
            .OrderBy(a => a.Id).Take(request.Limit + 1)
            .Select(a => new { a.Id, a.Occurrence.ClassId, a.OccurrenceId, a.Occurrence.StartsAtUtc, a.Status }).ToListAsync(ct);
        return DiscoveryRules.PageOf(rows.Select(a => new StudentAttendanceCard(a.Id, a.ClassId, a.OccurrenceId,
            a.StartsAtUtc, a.Status.ToString())).ToList(), request.Limit, a => a.Id);
    }

    public async Task<DiscoveryResult<StudentProgressDto>> Handle(GetAgentStudentProgress request, CancellationToken ct)
    {
        if (request.UserId <= 0 || request.ClassId <= 0) return DiscoveryRules.Invalid<StudentProgressDto>();
        // Reuse the canonical gradebook calculation, restricted to one active enrollment.
        var result = await sender.Send(new GetMyProgressQuery(request.UserId, request.ClassId), ct);
        var row = result.IsSuccess ? result.Data?.FirstOrDefault() : null;
        return row == null ? new(false, "not_found", null) : new(true, null, row);
    }

    public async Task<DiscoveryResult<DiscoveryPage<StudentInvoiceCard>>> Handle(ListAgentStudentInvoices request, CancellationToken ct)
    {
        if (!Valid(request.UserId, request.AfterId, request.Limit)) return DiscoveryRules.Invalid<DiscoveryPage<StudentInvoiceCard>>();
        // No InvoiceOverdueSweep: a read must not update other accounts or issue payments.
        var rows = await db.Invoices.AsNoTracking().Include(i => i.Payments)
            .Where(i => !i.IsDeleted && i.StudentUserId == request.UserId && i.Status != InvoiceStatus.Draft && i.Id > request.AfterId)
            .OrderBy(i => i.Id).Take(request.Limit + 1).ToListAsync(ct);
        return DiscoveryRules.PageOf(rows.Select(i => new StudentInvoiceCard(i.Id, i.EnrollmentId, i.IssueDate,
            i.DueDate, i.Status.ToString(), i.TotalAmount, i.DiscountAmount, i.PaidAmount, i.RemainingAmount, i.Currency)).ToList(),
            request.Limit, i => i.Id);
    }

    public async Task<DiscoveryResult<DiscoveryPage<StudentLibraryCard>>> Handle(ListAgentStudentLibrary request, CancellationToken ct)
    {
        if (!Valid(request.UserId, request.AfterId, request.Limit)) return DiscoveryRules.Invalid<DiscoveryPage<StudentLibraryCard>>();
        var ids = await ClassContentAccess.GetStudentViewerClassIdsAsync(db, request.UserId, ct);
        // Same class-material/published-module authorization as the existing library query.
        var rows = await db.LibraryItems.AsNoTracking()
            .Where(i => !i.IsDeleted && i.Id > request.AfterId &&
                (db.ClassMaterials.Any(m => !m.IsDeleted && ids.Contains(m.ClassId) && m.LibraryItemId == i.Id) ||
                 db.ClassModuleItems.Any(m => !m.IsDeleted && ids.Contains(m.ClassId) && m.LibraryItemId == i.Id && m.Module.IsPublished)))
            .OrderBy(i => i.Id).Take(request.Limit + 1)
            .Select(i => new { i.Id, i.Title, i.MediaType }).ToListAsync(ct);
        return DiscoveryRules.PageOf(rows.Select(i => new StudentLibraryCard(i.Id, DiscoveryRules.Clip(i.Title, 200),
            i.MediaType.ToString())).ToList(), request.Limit, i => i.Id);
    }

    public async Task<DiscoveryResult<DiscoveryPage<StudentLiveCard>>> Handle(ListAgentStudentLiveSessions request, CancellationToken ct)
    {
        if (!Valid(request.UserId, request.AfterId, request.Limit)) return DiscoveryRules.Invalid<DiscoveryPage<StudentLiveCard>>();
        var rows = await db.LiveSessions.AsNoTracking()
            .Where(s => !s.IsDeleted && s.Status == LiveSessionStatus.Open && s.Id > request.AfterId &&
                db.ClassEnrollments.Any(e => !e.IsDeleted && e.StudentUserId == request.UserId && e.ClassId == s.ClassId && e.Status == EnrollmentStatus.Active))
            .OrderBy(s => s.Id).Take(request.Limit + 1)
            .Select(s => new StudentLiveCard(s.Id, s.ClassId, s.Class.Title, s.StartedAt)).ToListAsync(ct);
        return DiscoveryRules.PageOf(rows, request.Limit, s => s.Id);
    }

    public async Task<DiscoveryResult<DiscoveryPage<StudentNotificationCard>>> Handle(ListAgentStudentNotifications request, CancellationToken ct)
    {
        if (!Valid(request.UserId, request.AfterId, request.Limit)) return DiscoveryRules.Invalid<DiscoveryPage<StudentNotificationCard>>();
        // Stored inbox only: no NotificationSync, email delivery or mark-read side effects.
        var rows = await db.InAppNotifications.AsNoTracking()
            .Where(n => !n.IsDeleted && n.UserId == request.UserId && n.Id > request.AfterId)
            .OrderBy(n => n.Id).Take(request.Limit + 1)
            .Select(n => new { n.Id, n.Title, n.Body, n.SentAt, n.ReadAt }).ToListAsync(ct);
        return DiscoveryRules.PageOf(rows.Select(n => new StudentNotificationCard(n.Id, DiscoveryRules.Clip(n.Title, 200),
            DiscoveryRules.Clip(n.Body, 1000), n.SentAt, n.ReadAt != null)).ToList(), request.Limit, n => n.Id);
    }
}
