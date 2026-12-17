using Common;
using LanguageInstitute.Application.Common.Authorization;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.Surveys;
using LanguageInstitute.Application.Features.PublicSite;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Classroom;

public class GetSessionFilesQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetSessionFilesQuery, ServiceResult<List<SessionFileDto>>>
{
    public async Task<ServiceResult<List<SessionFileDto>>> Handle(GetSessionFilesQuery request, CancellationToken cancellationToken)
    {
        var session = await ClassroomAccess.LoadSessionAsync(db, request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<List<SessionFileDto>>.NotFound("Session not found.");
        if (await ClassroomAccess.ForSessionAsync(db, session, request.CurrentUserId, cancellationToken) is null)
            return ServiceResult<List<SessionFileDto>>.Forbidden("You are not part of this class.");

        var rows = await db.ClassMaterials.AsNoTracking()
            .Where(m => m.ClassId == session.ClassId)
            .Select(m => m.LibraryItem)
            .OrderByDescending(i => i.CreatedAt)
            .Select(i => new { i.Id, i.Title, i.MediaType, i.MimeType, i.UploadedByUserId, FullName = (i.UploadedBy.FirstName + " " + i.UploadedBy.LastName), i.CreatedAt, i.PlaybackStatus })
            .ToListAsync(cancellationToken);

        return ServiceResult<List<SessionFileDto>>.Ok(rows
            .DistinctBy(r => r.Id)
            .Select(r => new SessionFileDto(r.Id, r.Title, r.MediaType.ToString(), r.MimeType, r.UploadedByUserId, r.FullName, r.CreatedAt, r.PlaybackStatus.ToString()))
            .ToList());
    }
}

public class GetSessionAgendaQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetSessionAgendaQuery, ServiceResult<SessionAgendaDto>>
{
    public async Task<ServiceResult<SessionAgendaDto>> Handle(GetSessionAgendaQuery request, CancellationToken cancellationToken)
    {
        var session = await ClassroomAccess.LoadSessionAsync(db, request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<SessionAgendaDto>.NotFound("Session not found.");
        if (await ClassroomAccess.ForSessionAsync(db, session, request.CurrentUserId, cancellationToken) is null)
            return ServiceResult<SessionAgendaDto>.Forbidden("You are not part of this class.");
        return ServiceResult<SessionAgendaDto>.Ok(ClassroomMaps.Agenda(session));
    }
}

public class GetSessionVocabularyQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetSessionVocabularyQuery, ServiceResult<List<SessionVocabularyDto>>>
{
    public async Task<ServiceResult<List<SessionVocabularyDto>>> Handle(GetSessionVocabularyQuery request, CancellationToken cancellationToken)
    {
        var session = await db.LiveSessions.Include(s => s.Class)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<List<SessionVocabularyDto>>.NotFound("Session not found.");
        if (await ClassroomAccess.ForSessionAsync(db, session, request.CurrentUserId, cancellationToken) is null)
            return ServiceResult<List<SessionVocabularyDto>>.Forbidden("You are not part of this class.");

        var items = await db.SessionVocabularyItems.AsNoTracking()
            .Where(v => v.LiveSessionId == session.Id)
            .OrderBy(v => v.CreatedAt)
            .ToListAsync(cancellationToken);
        var saved = await SavedWordsAsync(db, request.CurrentUserId, items, cancellationToken);
        return ServiceResult<List<SessionVocabularyDto>>.Ok(
            items.Select(v => ClassroomMaps.Vocabulary(v, saved.Contains((v.LanguageId, StudentWord.Normalize(v.Word))))).ToList());
    }

    internal static async Task<HashSet<(int LanguageId, string Word)>> SavedWordsAsync(
        IUnitOfWork db, int userId, IReadOnlyCollection<SessionVocabularyItem> items, CancellationToken ct)
    {
        var normalized = items.Select(v => StudentWord.Normalize(v.Word)).Distinct().ToList();
        if (normalized.Count == 0)
            return [];
        var rows = await db.StudentWords.AsNoTracking()
            .Where(w => w.UserId == userId && normalized.Contains(w.NormalizedWord))
            .Select(w => new { w.LanguageId, w.NormalizedWord })
            .ToListAsync(ct);
        return rows.Select(w => (w.LanguageId, w.NormalizedWord)).ToHashSet();
    }
}

public class GetSessionLobbyQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetSessionLobbyQuery, ServiceResult<SessionLobbyDto>>
{
    public async Task<ServiceResult<SessionLobbyDto>> Handle(GetSessionLobbyQuery request, CancellationToken cancellationToken)
    {
        var session = await ClassroomAccess.LoadSessionAsync(db, request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<SessionLobbyDto>.NotFound("Session not found.");
        var access = await ClassroomAccess.ForSessionAsync(db, session, request.CurrentUserId, cancellationToken);
        if (access is null)
            return ServiceResult<SessionLobbyDto>.Forbidden("You are not part of this class.");

        var occurrence = await db.ClassSessionOccurrences.AsNoTracking()
            .FirstOrDefaultAsync(o => o.LiveSessionId == session.Id, cancellationToken);
        var (sequence, total) = await ClassroomMaps.SequenceAsync(db, session, cancellationToken);

        var inside = await db.LiveSessionParticipants.AsNoTracking()
            .Where(p => p.LiveSessionId == session.Id && p.LeftAt == null && p.IsAdmitted)
            .Select(p => new { p.UserId, FullName = (p.User.FirstName + " " + p.User.LastName) })
            .ToListAsync(cancellationToken);
        var people = inside
            .GroupBy(p => p.UserId)
            .Select(g => new LobbyPersonDto(g.Key, g.First().FullName, g.Key == session.TeacherUserId))
            .OrderByDescending(p => p.IsTeacher)
            .ThenBy(p => p.FullName)
            .ToList();

        var homework = new List<HomeworkInboxItemDto>();
        var wordsDue = 0;
        if (access.IsStudent)
        {
            var now = DateTime.UtcNow;
            var assignments = await db.ClassAssignments.AsNoTracking()
                .Where(a => a.ClassId == session.ClassId && a.DueAtUtc >= now)
                .OrderBy(a => a.DueAtUtc)
                .Take(5)
                .ToListAsync(cancellationToken);
            var ids = assignments.Select(a => a.Id).ToList();
            var subs = await db.AssignmentSubmissions.AsNoTracking()
                .Where(s => ids.Contains(s.AssignmentId) && s.StudentUserId == request.CurrentUserId)
                .ToDictionaryAsync(s => s.AssignmentId, cancellationToken);
            homework = assignments
                .Select(a =>
                {
                    subs.TryGetValue(a.Id, out var sub);
                    return new HomeworkInboxItemDto(a.Id, a.ClassId, session.Class.Title, a.Title, a.DueAtUtc,
                        a.MaxScore, a.AllowLate, a.SubmissionType, sub?.Status, sub?.Score);
                })
                .ToList();
            wordsDue = await db.StudentWords.CountAsync(
                w => w.UserId == request.CurrentUserId && w.DueAt <= now, cancellationToken);
        }

        var surveyRequired = session.Status == LiveSessionStatus.Open && access.IsStudent &&
            await db.ClassEnrollments.AnyAsync(e => e.ClassId == session.ClassId &&
                e.StudentUserId == request.CurrentUserId && e.Status == EnrollmentStatus.Active, cancellationToken) &&
            await MidcourseSurveyRelease.BlocksJoinAsync(db, session.ClassId, request.CurrentUserId, cancellationToken);

        return ServiceResult<SessionLobbyDto>.Ok(new SessionLobbyDto(
            session.Id,
            session.ClassId,
            session.Class.Title,
            session.Class.Level,
            session.Class.Course?.Name ?? session.Class.Program?.Name,
            session.TeacherUserId,
            (session.Teacher.FirstName + " " + session.Teacher.LastName),
            session.Status.ToString(),
            session.StartedAt,
            occurrence?.StartsAtUtc,
            occurrence?.EndsAtUtc,
            sequence,
            total,
            session.WaitingRoomEnabled,
            session.LockJoin,
            ClassroomMaps.Agenda(session),
            people,
            homework,
            wordsDue,
            surveyRequired));
    }
}

public class GetSessionSummaryQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetSessionSummaryQuery, ServiceResult<SessionSummaryDto>>
{
    public async Task<ServiceResult<SessionSummaryDto>> Handle(GetSessionSummaryQuery request, CancellationToken cancellationToken)
    {
        var session = await ClassroomAccess.LoadSessionAsync(db, request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<SessionSummaryDto>.NotFound("Session not found.");
        var access = await ClassroomAccess.ForSessionAsync(db, session, request.CurrentUserId, cancellationToken);
        if (access is null)
            return ServiceResult<SessionSummaryDto>.Forbidden("You are not part of this class.");

        var now = DateTime.UtcNow;
        var sessionEnd = session.EndedAt ?? now;
        var sessionSeconds = Math.Max(1, (int)(sessionEnd - session.StartedAt).TotalSeconds);

        var mine = await db.LiveSessionParticipants.AsNoTracking()
            .Where(p => p.LiveSessionId == session.Id && p.UserId == request.CurrentUserId)
            .ToListAsync(cancellationToken);
        var presentSeconds = mine.Sum(p => LiveAttendancePolicy.PresentSeconds(p.JoinedAt, p.LeftAt, sessionEnd));
        var talkSeconds = mine.Sum(p => p.TalkSeconds);
        string? suggestion = mine.Count == 0 || access.IsTeacher
            ? null
            : LiveAttendancePolicy.Suggest(presentSeconds, sessionSeconds, true).ToString();

        // Talk time in the previous session of this class, for a "more than last time" hint.
        var previousSessionId = await db.LiveSessions.AsNoTracking()
            .Where(s => s.ClassId == session.ClassId && s.Id != session.Id && s.StartedAt < session.StartedAt)
            .OrderByDescending(s => s.StartedAt)
            .Select(s => (int?)s.Id)
            .FirstOrDefaultAsync(cancellationToken);
        int? previousTalk = null;
        if (previousSessionId is int prevId)
        {
            var prevRows = await db.LiveSessionParticipants.AsNoTracking()
                .Where(p => p.LiveSessionId == prevId && p.UserId == request.CurrentUserId)
                .Select(p => p.TalkSeconds)
                .ToListAsync(cancellationToken);
            if (prevRows.Count > 0)
                previousTalk = (int)Math.Round(prevRows.Sum() / 60.0);
        }

        var vocab = await db.SessionVocabularyItems.AsNoTracking()
            .Where(v => v.LiveSessionId == session.Id)
            .OrderBy(v => v.CreatedAt)
            .ToListAsync(cancellationToken);
        var saved = await GetSessionVocabularyQueryHandler.SavedWordsAsync(db, request.CurrentUserId, vocab, cancellationToken);
        var words = vocab.Select(v => ClassroomMaps.Vocabulary(v, saved.Contains((v.LanguageId, StudentWord.Normalize(v.Word))))).ToList();

        var homework = await db.ClassAssignments.AsNoTracking()
            .Include(a => a.CreatedByTeacher)
            .Where(a => a.ClassId == session.ClassId && a.DueAtUtc >= now)
            .OrderBy(a => a.DueAtUtc)
            .Take(3)
            .ToListAsync(cancellationToken);

        var next = await db.ClassSessionOccurrences.AsNoTracking()
            .Where(o => o.ClassId == session.ClassId
                && o.Status != OccurrenceStatus.Cancelled
                && o.LiveSessionId != session.Id
                && o.StartsAtUtc > session.StartedAt.AddMinutes(30))
            .OrderBy(o => o.StartsAtUtc)
            .Select(o => (DateTime?)o.StartsAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        var feedback = await db.SessionFeedbacks.AsNoTracking()
            .FirstOrDefaultAsync(f => f.LiveSessionId == session.Id && f.UserId == request.CurrentUserId, cancellationToken);
        var (sequence, total) = await ClassroomMaps.SequenceAsync(db, session, cancellationToken);

        return ServiceResult<SessionSummaryDto>.Ok(new SessionSummaryDto(
            session.Id,
            session.ClassId,
            session.Class.Title,
            session.Class.Level,
            (session.Teacher.FirstName + " " + session.Teacher.LastName),
            session.Status.ToString(),
            session.StartedAt,
            session.EndedAt,
            sequence,
            total,
            session.Topic,
            (int)Math.Round(presentSeconds / 60.0),
            (int)Math.Round(sessionSeconds / 60.0),
            suggestion,
            (int)Math.Round(talkSeconds / 60.0),
            previousTalk,
            words,
            words.Count(w => w.SavedByMe),
            homework.Select(a => new ClassAssignmentDto(
                a.Id, a.ClassId, a.ModuleId, a.Title, a.Instructions, a.DueAtUtc, a.MaxScore, a.AllowLate,
                a.SubmissionType, a.CreatedByTeacherUserId, (a.CreatedByTeacher.FirstName + " " + a.CreatedByTeacher.LastName))).ToList(),
            next,
            feedback is null ? null : ClassroomMaps.Feedback(feedback)));
    }
}

public class GetSessionFeedbackReportQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetSessionFeedbackReportQuery, ServiceResult<SessionFeedbackReportDto>>
{
    public async Task<ServiceResult<SessionFeedbackReportDto>> Handle(GetSessionFeedbackReportQuery request, CancellationToken cancellationToken)
    {
        var session = await db.LiveSessions.Include(s => s.Class)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);
        if (session is null)
            return ServiceResult<SessionFeedbackReportDto>.NotFound("Session not found.");
        var access = await ClassroomAccess.ForSessionAsync(db, session, request.CurrentUserId, cancellationToken);
        if (access is null || !(access.IsTeacher || access.IsStaff))
            return ServiceResult<SessionFeedbackReportDto>.Forbidden("Only the teacher or staff can read session ratings.");

        var rows = await db.SessionFeedbacks.AsNoTracking()
            .Where(f => f.LiveSessionId == session.Id)
            .ToListAsync(cancellationToken);
        var tags = rows.SelectMany(r => r.TagList)
            .GroupBy(t => t)
            .Select(g => new FeedbackTagCountDto(g.Key, g.Count()))
            .OrderByDescending(t => t.Count)
            .ToList();
        return ServiceResult<SessionFeedbackReportDto>.Ok(new SessionFeedbackReportDto(
            session.Id,
            rows.Count,
            rows.Count == 0 ? 0 : Math.Round(rows.Average(r => r.Rating), 1),
            tags,
            rows.Where(r => !string.IsNullOrWhiteSpace(r.Comment)).Select(r => r.Comment!).ToList()));
    }
}

// ─── Word bank ──────────────────────────────────────────────────────────────

public class GetWordBankQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetWordBankQuery, ServiceResult<WordBankDto>>
{
    public async Task<ServiceResult<WordBankDto>> Handle(GetWordBankQuery request, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var query = db.StudentWords.AsNoTracking().Where(w => w.UserId == request.CurrentUserId);
        var stats = await WordBankStats.ComputeAsync(db, request.CurrentUserId, now, cancellationToken);

        var listQuery = request.DueOnly ? query.Where(w => w.DueAt <= now).OrderBy(w => w.DueAt) : query.OrderByDescending(w => w.CreatedAt);
        var items = await listQuery
            .Take(Math.Clamp(request.Take, 1, 500))
            .ToListAsync(cancellationToken);
        return ServiceResult<WordBankDto>.Ok(new WordBankDto(stats, items.Select(w => ClassroomMaps.Word(w, now)).ToList()));
    }
}

public class GetWordBankStatsQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetWordBankStatsQuery, ServiceResult<WordBankStatsDto>>
{
    public async Task<ServiceResult<WordBankStatsDto>> Handle(GetWordBankStatsQuery request, CancellationToken cancellationToken)
        => ServiceResult<WordBankStatsDto>.Ok(await WordBankStats.ComputeAsync(db, request.CurrentUserId, DateTime.UtcNow, cancellationToken));
}

internal static class WordBankStats
{
    public static async Task<WordBankStatsDto> ComputeAsync(IUnitOfWork db, int userId, DateTime now, CancellationToken ct)
    {
        var rows = await db.StudentWords.AsNoTracking()
            .Where(w => w.UserId == userId)
            .Select(w => new { w.DueAt, w.Box, w.CreatedAt })
            .ToListAsync(ct);
        var weekAgo = now.AddDays(-7);
        return new WordBankStatsDto(
            rows.Count,
            rows.Count(r => r.DueAt <= now),
            rows.Count(r => r.Box >= StudentWord.MaxBox),
            rows.Count(r => r.CreatedAt >= weekAgo));
    }
}

// ─── Global search ──────────────────────────────────────────────────────────

public class GlobalSearchQueryHandler(IUnitOfWork db)
    : IRequestHandler<GlobalSearchQuery, ServiceResult<SearchResultDto>>
{
    private const int PerKind = 5;

    public async Task<ServiceResult<SearchResultDto>> Handle(GlobalSearchQuery request, CancellationToken cancellationToken)
    {
        var term = (request.Query ?? string.Empty).Trim();
        if (term.Length < 2)
            return ServiceResult<SearchResultDto>.Ok(new SearchResultDto(term, []));
        var user = await ClassroomAccess.UserWithRoleAsync(db, request.CurrentUserId, cancellationToken);
        if (user is null)
            return ServiceResult<SearchResultDto>.NotFound("User not found.");

        var role = user.Role.Name;
        var isStaff = RoleNames.HasStaffAccess(role) && !RoleNames.IsDeveloper(role);
        var isTeacher = role.Equals(RoleNames.Teacher, StringComparison.OrdinalIgnoreCase);
        var isStudent = role.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase);
        var lower = term.ToLower();
        var hits = new List<SearchHitDto>();

        // Classes: staff see all; teachers their own; students their enrolled classes.
        var classQuery = db.CourseClasses.AsNoTracking().AsQueryable();
        if (isTeacher)
            classQuery = classQuery.Where(c => c.TeacherUserId == user.Id);
        else if (isStudent)
        {
            var mine = await ClassContentAccess.GetStudentViewerClassIdsAsync(db, user.Id, cancellationToken);
            classQuery = classQuery.Where(c => mine.Contains(c.Id));
        }
        else if (!isStaff)
            classQuery = classQuery.Where(_ => false);

        classQuery = db.CourseClasses.HasLegacyCourseLink
            ? classQuery.Where(c => c.Title.ToLower().Contains(lower)
                || (c.Course != null && c.Course.Name.ToLower().Contains(lower))
                || (c.Program != null && c.Program.Name.ToLower().Contains(lower))
                || (c.Teacher != null && (c.Teacher.FirstName + " " + c.Teacher.LastName).ToLower().Contains(lower)))
            : classQuery.Where(c => c.Title.ToLower().Contains(lower)
                || (c.Program != null && c.Program.Name.ToLower().Contains(lower))
                || (c.Teacher != null && (c.Teacher.FirstName + " " + c.Teacher.LastName).ToLower().Contains(lower)));
        var classes = await classQuery
            .OrderBy(c => c.Title)
            .Take(PerKind)
            .Select(c => new { c.Id, c.Title, c.Level, TeacherName = c.Teacher != null ? (c.Teacher.FirstName + " " + c.Teacher.LastName) : null })
            .ToListAsync(cancellationToken);
        hits.AddRange(classes.Select(c => new SearchHitDto(
            "class", c.Id, c.Title, $"{c.Level}{(c.TeacherName is null ? "" : " · " + c.TeacherName)}",
            isStudent ? $"/dashboard/classes/{c.Id}/learn" : $"/dashboard/classes/{c.Id}/{(isStaff ? "enrollments" : "modules")}")));

        if (isStaff)
        {
            var users = await db.Users.AsNoTracking()
                .Where(u => (u.FirstName + " " + u.LastName).ToLower().Contains(lower)
                    || (u.Email != null && u.Email.ToLower().Contains(lower))
                    || (u.Phone != null && u.Phone.Contains(term)))
                .OrderBy(u => (u.FirstName + " " + u.LastName))
                .Take(PerKind)
                .Select(u => new { u.Id, FullName = (u.FirstName + " " + u.LastName), u.Email, Role = u.Role.Name })
                .ToListAsync(cancellationToken);
            hits.AddRange(users.Select(u => new SearchHitDto(
                "user", u.Id, u.FullName, $"{u.Role} · {u.Email ?? ""}", $"/dashboard/users?q={u.Id}")));

            if (int.TryParse(term.TrimStart('#'), out var invoiceId))
            {
                var invoice = await db.Invoices.AsNoTracking()
                    .Where(i => i.Id == invoiceId)
                    .Select(i => new { i.Id, StudentName = (i.Student.FirstName + " " + i.Student.LastName), i.Status })
                    .FirstOrDefaultAsync(cancellationToken);
                if (invoice is not null)
                    hits.Add(new SearchHitDto("invoice", invoice.Id, $"فاکتور #{invoice.Id}",
                        $"{invoice.StudentName} · {invoice.Status}", "/dashboard/debtors"));
            }

            var requests = await db.PlacementRequests.AsNoTracking()
                .Where(p => p.FirstName.ToLower().Contains(lower)
                    || p.LastName.ToLower().Contains(lower)
                    || p.Phone.Contains(term))
                .OrderByDescending(p => p.CreatedAt)
                .Take(PerKind)
                .Select(p => new { p.Id, p.FirstName, p.LastName, p.Phone, p.Status })
                .ToListAsync(cancellationToken);
            hits.AddRange(requests.Select(p => new SearchHitDto(
                "placement-request", p.Id, $"{p.FirstName} {p.LastName}", $"{p.Phone} · {p.Status}",
                "/dashboard/placement-requests")));
        }

        if (isStaff || isTeacher)
        {
            var programs = await db.AcademicPrograms.AsNoTracking()
                .Where(p => p.Name.ToLower().Contains(lower) && (isStaff || (p.IsActive && p.PublicIsPublished)))
                .OrderBy(p => p.Name).Take(PerKind).Select(p => new { p.Id, p.Name, p.Code }).ToListAsync(cancellationToken);
            hits.AddRange(programs.Select(p => new SearchHitDto("program", p.Id, p.Name, p.Code,
                isStaff ? "/dashboard/programs" : $"/programs/{p.Id}")));
        }

        if ((isStaff || isTeacher) && db.CourseClasses.HasLegacyCourseLink)
        {
            var courses = await db.Courses.AsNoTracking()
                .Where(c => c.Name.ToLower().Contains(lower))
                .OrderBy(c => c.Name)
                .Take(PerKind)
                .Select(c => new { c.Id, c.Name, c.LevelCode })
                .ToListAsync(cancellationToken);
            hits.AddRange(courses.Select(c => new SearchHitDto(
                "course", c.Id, c.Name, c.LevelCode, isStaff ? "/dashboard/programs" : $"/courses/{c.Id}")));
        }

        if (isStudent)
        {
            var mine = await ClassContentAccess.GetStudentViewerClassIdsAsync(db, user.Id, cancellationToken);
            var assignments = await db.ClassAssignments.AsNoTracking()
                .Where(a => mine.Contains(a.ClassId) && a.Title.ToLower().Contains(lower))
                .OrderByDescending(a => a.DueAtUtc)
                .Take(PerKind)
                .Select(a => new { a.Id, a.Title, ClassTitle = a.Class.Title })
                .ToListAsync(cancellationToken);
            hits.AddRange(assignments.Select(a => new SearchHitDto(
                "assignment", a.Id, a.Title, a.ClassTitle, "/dashboard/homework")));

            var words = await db.StudentWords.AsNoTracking()
                .Where(w => w.UserId == user.Id && w.NormalizedWord.Contains(lower))
                .Take(PerKind)
                .Select(w => new { w.Id, w.Word, w.Meaning })
                .ToListAsync(cancellationToken);
            hits.AddRange(words.Select(w => new SearchHitDto("word", w.Id, w.Word, w.Meaning, "/dashboard/words")));
        }

        var grammar = await db.GrammarLessons.AsNoTracking()
            .Where(l => l.IsPublished && (l.Title.ToLower().Contains(lower) || l.Summary.ToLower().Contains(lower)))
            .OrderBy(l => l.Title)
            .Take(PerKind)
            .Select(l => new { l.Id, l.Title, l.Slug, l.Level })
            .ToListAsync(cancellationToken);
        hits.AddRange(grammar.Select(l => new SearchHitDto("grammar", l.Id, l.Title, l.Level, $"/grammar/{l.Slug}")));

        return ServiceResult<SearchResultDto>.Ok(new SearchResultDto(term, hits));
    }
}

// ─── Staff dashboard ────────────────────────────────────────────────────────

public class GetStaffDashboardQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetStaffDashboardQuery, ServiceResult<StaffDashboardDto>>
{
    public async Task<ServiceResult<StaffDashboardDto>> Handle(GetStaffDashboardQuery request, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);
        var dayStart = today.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var dayEnd = dayStart.AddDays(1);
        var weekAgo = now.AddDays(-7);

        var activeEnrollments = await db.ClassEnrollments.CountAsync(e => e.Status == EnrollmentStatus.Active, cancellationToken);
        var activatedThisWeek = await db.ClassEnrollments.CountAsync(
            e => e.Status == EnrollmentStatus.Active && e.ActivatedAt != null && e.ActivatedAt >= weekAgo, cancellationToken);

        var openClasses = await db.CourseClasses.AsNoTracking()
            .Where(c => c.IsActive && c.Term.Status == AcademicTermStatus.Open && c.Term.EndDate >= today)
            .Select(c => new
            {
                c.Id,
                c.Title,
                c.Level,
                c.Capacity,
                c.Format,
                Active = c.Enrollments.Count(e => e.Status == EnrollmentStatus.Active),
                Waitlist = c.WaitlistEntries.Count(w => w.Status == WaitlistStatus.Waiting || w.Status == WaitlistStatus.Offered)
            })
            .ToListAsync(cancellationToken);
        var seatCapacity = openClasses.Sum(c => c.Capacity);
        var avgFill = seatCapacity == 0 ? 0 : (int)Math.Round(openClasses.Sum(c => c.Active) * 100.0 / seatCapacity);
        var almostFull = openClasses
            // A private class is full with its one student; there is nothing to warn about.
            .Where(c => c.Format != ClassFormat.Private && c.Capacity > 0 && c.Active * 100 >= c.Capacity * 70)
            .OrderByDescending(c => (double)c.Active / c.Capacity)
            .ThenByDescending(c => c.Waitlist)
            .Take(5)
            .Select(c => new StaffClassFillDto(c.Id, c.Title, c.Level, c.Capacity, c.Active, c.Waitlist))
            .ToList();

        var newRequestsQuery = db.PlacementRequests.AsNoTracking().Where(p => p.Status == PlacementRequestStatus.New);
        var newCount = await newRequestsQuery.CountAsync(cancellationToken);
        var oldestNew = await newRequestsQuery.OrderBy(p => p.CreatedAt).Select(p => (DateTime?)p.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        var newRequests = await newRequestsQuery.OrderByDescending(p => p.CreatedAt).Take(5).ToListAsync(cancellationToken);

        var openInvoices = await db.Invoices.AsNoTracking()
            .Include(i => i.Student)
            .Include(i => i.Payments)
            .Include(i => i.Enrollment).ThenInclude(e => e!.Class)
            .Where(i => i.Status == InvoiceStatus.Issued || i.Status == InvoiceStatus.PartiallyPaid || i.Status == InvoiceStatus.Overdue)
            .ToListAsync(cancellationToken);
        var overdue = openInvoices.Where(i => i.Status == InvoiceStatus.Overdue || i.DueDate < today).ToList();
        var currency = openInvoices.FirstOrDefault()?.Currency ?? FeePlan.DefaultCurrency;
        var topDebtors = overdue
            .Where(i => i.RemainingAmount > 0)
            .GroupBy(i => i.StudentUserId)
            .Select(g =>
            {
                var worst = g.OrderBy(i => i.DueDate).First();
                return new StaffDebtorDto(
                    g.Key,
                    (worst.Student.FirstName + " " + worst.Student.LastName),
                    worst.Student.Phone,
                    g.Sum(i => i.RemainingAmount),
                    Math.Max(0, today.DayNumber - worst.DueDate.DayNumber),
                    worst.Id,
                    worst.Enrollment?.Class?.Title);
            })
            .OrderByDescending(d => d.Remaining)
            .Take(5)
            .ToList();

        var sessions = await db.ClassSessionOccurrences.AsNoTracking()
            .Where(o => o.StartsAtUtc >= dayStart && o.StartsAtUtc < dayEnd && o.Status != OccurrenceStatus.Cancelled)
            .OrderBy(o => o.StartsAtUtc)
            .Select(o => new
            {
                o.Id,
                o.ClassId,
                o.Class.Title,
                o.Class.Level,
                TeacherName = o.Class.Teacher != null ? (o.Class.Teacher.FirstName + " " + o.Class.Teacher.LastName) : null,
                o.StartsAtUtc,
                o.EndsAtUtc,
                o.Status,
                o.LiveSessionId,
                o.Class.DeliveryMode,
                Enrolled = o.Class.Enrollments.Count(e => e.Status == EnrollmentStatus.Active)
            })
            .ToListAsync(cancellationToken);
        var liveIds = sessions.Where(s => s.LiveSessionId != null).Select(s => s.LiveSessionId!.Value).ToList();
        var liveInfo = await db.LiveSessions.AsNoTracking()
            .Where(s => liveIds.Contains(s.Id))
            .Select(s => new
            {
                s.Id,
                s.Status,
                Online = s.Participants.Count(p => p.LeftAt == null && p.IsAdmitted),
                Ever = s.Participants.Select(p => p.UserId).Distinct().Count()
            })
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        var todayRows = sessions.Select(s =>
        {
            var live = s.LiveSessionId is int lid ? liveInfo.GetValueOrDefault(lid) : null;
            var isLive = live?.Status == LiveSessionStatus.Open;
            // An in-person session never opens a room, so a past one is simply over.
            var ended = s.DeliveryMode == ClassDeliveryMode.InPerson ? "Completed" : "Missed";
            var status = isLive ? "Live" : live is not null ? "Completed" : s.EndsAtUtc < now ? ended : s.Status.ToString();
            return new StaffSessionRowDto(
                s.Id, s.ClassId, s.Title, s.Level, s.TeacherName, s.StartsAtUtc, s.EndsAtUtc, status,
                s.LiveSessionId, isLive, isLive ? live!.Online : live?.Ever ?? 0, s.Enrolled, s.DeliveryMode.ToString());
        }).ToList();

        return ServiceResult<StaffDashboardDto>.Ok(new StaffDashboardDto(
            currency,
            activeEnrollments,
            activatedThisWeek,
            openClasses.Count,
            avgFill,
            newCount,
            oldestNew,
            overdue.Count,
            overdue.Sum(i => i.RemainingAmount),
            todayRows,
            newRequests.Select(p => PublicSite.PublicSiteMap.ToDto(p)).ToList(),
            almostFull,
            topDebtors));
    }
}

// ─── Teacher dashboard ──────────────────────────────────────────────────────

public class GetTeacherDashboardQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetTeacherDashboardQuery, ServiceResult<TeacherDashboardDto>>
{
    public async Task<ServiceResult<TeacherDashboardDto>> Handle(GetTeacherDashboardQuery request, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);
        var dayStart = today.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var dayEnd = dayStart.AddDays(1);
        var teacherId = request.CurrentUserId;

        var classes = db.CourseClasses.HasLegacyCourseLink ? await db.CourseClasses.AsNoTracking()
            .Where(c => c.TeacherUserId == teacherId && c.IsActive)
            .Select(c => new
            {
                c.Id,
                c.Title,
                c.Level,
                CourseName = c.Course != null ? c.Course.Name : null,
                TermName = c.Term.Name,
                TermOpen = c.Term.Status == AcademicTermStatus.Open,
                c.Capacity,
                c.DeliveryMode,
                c.Format,
                Active = c.Enrollments.Count(e => e.Status == EnrollmentStatus.Active),
                Waitlist = c.WaitlistEntries.Count(w => w.Status == WaitlistStatus.Waiting || w.Status == WaitlistStatus.Offered),
                CourseSessions = c.PlannedSessionCount ?? (c.Course != null ? c.Course.DefaultSessionCount : null)
            })
            .ToListAsync(cancellationToken) : await db.CourseClasses.AsNoTracking()
            .Where(c => c.TeacherUserId == teacherId && c.IsActive)
            .Select(c => new
            {
                c.Id,
                c.Title,
                c.Level,
                CourseName = c.Program != null ? c.Program.Name : null,
                TermName = c.Term.Name,
                TermOpen = c.Term.Status == AcademicTermStatus.Open,
                c.Capacity,
                c.DeliveryMode,
                c.Format,
                Active = c.Enrollments.Count(e => e.Status == EnrollmentStatus.Active),
                Waitlist = c.WaitlistEntries.Count(w => w.Status == WaitlistStatus.Waiting || w.Status == WaitlistStatus.Offered),
                CourseSessions = c.PlannedSessionCount
            })
            .ToListAsync(cancellationToken);
        var classIds = classes.Select(c => c.Id).ToList();
        var byClass = classes.ToDictionary(c => c.Id);

        var occTotals = await db.ClassSessionOccurrences.AsNoTracking()
            .Where(o => classIds.Contains(o.ClassId) && o.Status != OccurrenceStatus.Cancelled)
            .GroupBy(o => o.ClassId)
            .Select(g => new { ClassId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.ClassId, x => x.Count, cancellationToken);

        var openSessions = await db.LiveSessions.AsNoTracking()
            .Where(s => classIds.Contains(s.ClassId) && s.Status == LiveSessionStatus.Open)
            .Select(s => new { s.Id, s.ClassId, s.Topic })
            .ToListAsync(cancellationToken);
        var openByClass = openSessions.GroupBy(s => s.ClassId).ToDictionary(g => g.Key, g => g.First());

        // Today plus the next upcoming session (may be on a later day).
        var upcoming = await db.ClassSessionOccurrences.AsNoTracking()
            .Where(o => classIds.Contains(o.ClassId)
                && o.Status != OccurrenceStatus.Cancelled
                && ((o.StartsAtUtc >= dayStart && o.StartsAtUtc < dayEnd) || o.StartsAtUtc >= now))
            .OrderBy(o => o.StartsAtUtc)
            .Take(30)
            .ToListAsync(cancellationToken);

        var occIdsToday = upcoming.Where(o => o.StartsAtUtc < dayEnd).Select(o => o.Id).ToList();
        var markedToday = await db.AttendanceRecords.AsNoTracking()
            .Where(a => occIdsToday.Contains(a.OccurrenceId))
            .Select(a => a.OccurrenceId)
            .Distinct()
            .ToListAsync(cancellationToken);

        TeacherSessionDto ToSession(ClassSessionOccurrence o)
        {
            var c = byClass[o.ClassId];
            var live = openByClass.GetValueOrDefault(o.ClassId);
            var isLive = live is not null && (o.LiveSessionId == live.Id || o.LiveSessionId is null && o.StartsAtUtc <= now && o.EndsAtUtc >= now);
            return new TeacherSessionDto(
                o.Id, o.ClassId, c.Title, c.Level, o.StartsAtUtc, o.EndsAtUtc, o.SequenceNo,
                Math.Max(occTotals.GetValueOrDefault(o.ClassId), c.CourseSessions ?? 0),
                o.Status.ToString(), o.LiveSessionId ?? (isLive ? live!.Id : null), isLive, c.Active, c.Waitlist,
                isLive ? live!.Topic : null,
                // An in-person session has no room to suggest from: once it ends, attendance is simply due.
                (o.LiveSessionId is not null || (c.DeliveryMode == ClassDeliveryMode.InPerson && c.Active > 0))
                    && o.EndsAtUtc < now && !markedToday.Contains(o.Id),
                o.IsMakeup,
                c.DeliveryMode.ToString());
        }

        var todayList = upcoming.Where(o => o.StartsAtUtc >= dayStart && o.StartsAtUtc < dayEnd).Select(ToSession).ToList();
        // Skip an occurrence the teacher already ended early: it keeps its LiveSessionId but is no longer live.
        var next = upcoming.Where(o => o.EndsAtUtc >= now).Select(ToSession)
            .FirstOrDefault(s => s.IsLive || s.LiveSessionId is null);

        // To-do queue: ungraded work, unconfirmed attendance, unpublished quizzes.
        var todo = new List<TeacherTodoDto>();
        var ungraded = await db.AssignmentSubmissions.AsNoTracking()
            .Where(s => classIds.Contains(s.Assignment.ClassId)
                && (s.Status == SubmissionStatus.Submitted || s.Status == SubmissionStatus.Resubmitted)
                && s.Score == null)
            .GroupBy(s => new { s.AssignmentId, s.Assignment.Title, s.Assignment.ClassId })
            .Select(g => new { g.Key.AssignmentId, g.Key.Title, g.Key.ClassId, Count = g.Count() })
            .ToListAsync(cancellationToken);
        foreach (var u in ungraded.OrderByDescending(x => x.Count).Take(4))
            todo.Add(new TeacherTodoDto("grade", $"{u.Count} تکلیف منتظر تصحیح", u.Title, u.ClassId, u.AssignmentId, u.Count));

        var pastWithLive = await db.ClassSessionOccurrences.AsNoTracking()
            .Where(o => classIds.Contains(o.ClassId)
                && o.Status != OccurrenceStatus.Cancelled
                && (o.LiveSessionId != null
                    || (o.Class.DeliveryMode == ClassDeliveryMode.InPerson && o.Class.Enrollments.Any(e => e.Status == EnrollmentStatus.Active)))
                && o.EndsAtUtc < now
                && o.EndsAtUtc >= now.AddDays(-14)
                && !db.AttendanceRecords.Any(a => a.OccurrenceId == o.Id))
            .OrderByDescending(o => o.StartsAtUtc)
            .Take(3)
            .Select(o => new { o.Id, o.ClassId, o.SequenceNo, ClassTitle = o.Class.Title, o.LiveSessionId })
            .ToListAsync(cancellationToken);
        foreach (var o in pastWithLive)
            todo.Add(new TeacherTodoDto(
                "attendance",
                $"حضور جلسهٔ {o.SequenceNo} تأیید نشده",
                o.LiveSessionId is null ? $"{o.ClassTitle} · حضور را دستی ثبت کنید" : $"{o.ClassTitle} · پیشنهاد از کلاس آنلاین آماده است",
                o.ClassId, o.Id, 1));

        var drafts = await db.ClassQuizzes.AsNoTracking()
            .Where(q => classIds.Contains(q.ClassId) && !q.IsPublished)
            .Select(q => new { q.Id, q.Title, q.ClassId, Questions = q.Questions.Count })
            .Take(3)
            .ToListAsync(cancellationToken);
        foreach (var q in drafts)
            todo.Add(new TeacherTodoDto("quiz", $"آزمون «{q.Title}» منتشر نشده", $"پیش‌نویس · {q.Questions} سؤال", q.ClassId, q.Id, 1));

        // Class cards.
        var attendance = await db.AttendanceRecords.AsNoTracking()
            .Where(a => classIds.Contains(a.Occurrence.ClassId))
            .GroupBy(a => a.Occurrence.ClassId)
            .Select(g => new
            {
                ClassId = g.Key,
                Total = g.Count(),
                Present = g.Count(a => a.Status == AttendanceStatus.Present || a.Status == AttendanceStatus.Excused || a.Status == AttendanceStatus.Late)
            })
            .ToDictionaryAsync(x => x.ClassId, cancellationToken);
        var slots = await PublicSite.PublicSiteMap.SlotsAsync(db, classIds, cancellationToken);
        var ungradedByClass = ungraded.GroupBy(u => u.ClassId).ToDictionary(g => g.Key, g => g.Sum(x => x.Count));

        var cards = classes
            .OrderByDescending(c => c.TermOpen)
            .ThenBy(c => c.Title)
            .Select(c =>
            {
                var att = attendance.GetValueOrDefault(c.Id);
                var live = openByClass.GetValueOrDefault(c.Id);
                return new TeacherClassCardDto(
                    c.Id, c.Title, c.Level, c.CourseName, c.TermName, c.Capacity, c.Active,
                    att is null || att.Total == 0 ? null : (int)Math.Round(att.Present * 100.0 / att.Total),
                    (slots.GetValueOrDefault(c.Id) ?? []).Select(s => $"{s.DayOfWeek}|{s.Start}|{s.End}").ToList(),
                    ungradedByClass.GetValueOrDefault(c.Id),
                    live is not null,
                    live?.Id,
                    c.DeliveryMode.ToString(),
                    c.Format.ToString());
            })
            .ToList();

        return ServiceResult<TeacherDashboardDto>.Ok(new TeacherDashboardDto(todayList, next, todo, cards));
    }
}

// ─── Public schedule ────────────────────────────────────────────────────────

public class GetPublicScheduleQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetPublicScheduleQuery, ServiceResult<PublicScheduleDto>>
{
    public async Task<ServiceResult<PublicScheduleDto>> Handle(GetPublicScheduleQuery request, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        // Iranian week starts on Saturday.
        var from = request.FromDate ?? today.AddDays(-(((int)today.DayOfWeek + 1) % 7));
        var fromUtc = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var toUtc = fromUtc.AddDays(7);

        var directIds = PublicProgramCatalog.VisibleClasses(db, today).Select(c => c.Id);
        var hasLegacy = db.CourseClasses.HasLegacyCourseLink;
        var legacyIds = hasLegacy ? PublicProgramCatalog.LegacyVisibleClasses(db, today).Select(c => c.Id) : directIds;
        var rows = hasLegacy ? await db.ClassSessionOccurrences.AsNoTracking()
            .Where(o => o.StartsAtUtc >= fromUtc && o.StartsAtUtc < toUtc && !o.IsDeleted
                && o.Status != OccurrenceStatus.Cancelled
                && (directIds.Contains(o.ClassId) || legacyIds.Contains(o.ClassId)))
            .OrderBy(o => o.StartsAtUtc)
            .Select(o => new
            {
                o.Id,
                o.ClassId,
                o.Class.Title,
                o.Class.Level,
                o.Class.CourseId,
                CourseName = o.Class.Course != null ? o.Class.Course.Name : null,
                ProgramId = o.Class.CourseId == null ? o.Class.ProgramId : null,
                ProgramName = o.Class.CourseId == null && o.Class.Program != null ? o.Class.Program.Name : null,
                TeacherName = db.TeacherProfiles.Where(p => p.UserId == o.Class.TeacherUserId && p.IsPublished && !p.IsDeleted && p.User.IsActive && !p.User.IsDeleted).Select(p => (p.User.FirstName + " " + p.User.LastName)).FirstOrDefault(),
                o.StartsAtUtc,
                o.EndsAtUtc,
                o.Class.Capacity,
                o.Class.DeliveryMode,
                o.Class.Format,
                Active = o.Class.Enrollments.Count(e => !e.IsDeleted && e.Status == EnrollmentStatus.Active),
                o.Status,
                TermName = o.Class.Term.Name
            })
            .ToListAsync(cancellationToken) : await db.ClassSessionOccurrences.AsNoTracking()
            .Where(o => o.StartsAtUtc >= fromUtc && o.StartsAtUtc < toUtc && !o.IsDeleted
                && o.Status != OccurrenceStatus.Cancelled
                && directIds.Contains(o.ClassId))
            .OrderBy(o => o.StartsAtUtc)
            .Select(o => new
            {
                o.Id,
                o.ClassId,
                o.Class.Title,
                o.Class.Level,
                CourseId = (int?)null,
                CourseName = (string?)null,
                ProgramId = o.Class.ProgramId,
                ProgramName = o.Class.Program != null ? o.Class.Program.Name : null,
                TeacherName = db.TeacherProfiles.Where(p => p.UserId == o.Class.TeacherUserId && p.IsPublished && !p.IsDeleted && p.User.IsActive && !p.User.IsDeleted).Select(p => (p.User.FirstName + " " + p.User.LastName)).FirstOrDefault(),
                o.StartsAtUtc,
                o.EndsAtUtc,
                o.Class.Capacity,
                o.Class.DeliveryMode,
                o.Class.Format,
                Active = o.Class.Enrollments.Count(e => !e.IsDeleted && e.Status == EnrollmentStatus.Active),
                o.Status,
                TermName = o.Class.Term.Name
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(r => new PublicScheduleItemDto(
                r.Id, r.ClassId, r.Title, r.Level, r.CourseId, r.CourseName, r.TeacherName,
                r.StartsAtUtc, r.EndsAtUtc, r.Capacity, Math.Max(0, r.Capacity - r.Active),
                r.Status == OccurrenceStatus.Live, r.DeliveryMode.ToString(), r.Format.ToString(), r.ProgramId, r.ProgramName))
            .ToList();
        var termName = rows.Select(r => r.TermName).FirstOrDefault()
            ?? await db.AcademicTerms.AsNoTracking()
                .Where(t => t.Status == AcademicTermStatus.Open)
                .OrderByDescending(t => t.StartDate)
                .Select(t => t.Name)
                .FirstOrDefaultAsync(cancellationToken);

        return ServiceResult<PublicScheduleDto>.Ok(new PublicScheduleDto(fromUtc, toUtc, termName, items));
    }
}

// ─── Library catalog ────────────────────────────────────────────────────────

public class GetLibraryCatalogQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetLibraryCatalogQuery, ServiceResult<List<LibraryCatalogItemDto>>>
{
    public async Task<ServiceResult<List<LibraryCatalogItemDto>>> Handle(GetLibraryCatalogQuery request, CancellationToken cancellationToken)
    {
        var canOpenAll = false;
        var allowed = new HashSet<int>();
        if (request.CurrentUserId is int userId)
        {
            var user = await ClassroomAccess.UserWithRoleAsync(db, userId, cancellationToken);
            if (user is not null)
            {
                var role = user.Role.Name;
                canOpenAll = RoleNames.AdminRoles.Contains(role, StringComparer.OrdinalIgnoreCase)
                    || role.Equals(RoleNames.Teacher, StringComparison.OrdinalIgnoreCase);
                if (!canOpenAll && role.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase))
                {
                    var classIds = await ClassContentAccess.GetStudentViewerClassIdsAsync(db, userId, cancellationToken);
                    var fromMaterials = await db.ClassMaterials
                        .Where(m => classIds.Contains(m.ClassId))
                        .Select(m => m.LibraryItemId)
                        .ToListAsync(cancellationToken);
                    var fromModules = await db.ClassModuleItems
                        .Where(i => classIds.Contains(i.ClassId) && i.LibraryItemId != null && i.Module.IsPublished)
                        .Select(i => i.LibraryItemId!.Value)
                        .ToListAsync(cancellationToken);
                    allowed = fromMaterials.Concat(fromModules).ToHashSet();
                }
            }
        }

        var items = await db.LibraryItems.AsNoTracking()
            .Include(i => i.UploadedBy)
            .OrderByDescending(i => i.CreatedAt)
            .ToListAsync(cancellationToken);
        var itemIds = items.Select(i => i.Id).ToList();
        var links = await db.ClassMaterials.AsNoTracking()
            .Where(m => itemIds.Contains(m.LibraryItemId))
            .Select(m => new { m.LibraryItemId, m.Class.Title })
            .ToListAsync(cancellationToken);
        var linkMap = links.GroupBy(l => l.LibraryItemId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Title).Distinct().ToList());

        var result = items
            .Where(i => i.IsPublic || linkMap.ContainsKey(i.Id) || canOpenAll || allowed.Contains(i.Id))
            .Select(i =>
            {
                var canOpen = i.IsPublic || canOpenAll || allowed.Contains(i.Id);
                return new LibraryCatalogItemDto(
                    i.Id, i.Title, i.Description, i.MediaType, i.MimeType, i.Level, i.IsPublic, canOpen,
                    linkMap.GetValueOrDefault(i.Id) ?? [], (i.UploadedBy.FirstName + " " + i.UploadedBy.LastName), i.CreatedAt,
                    canOpen ? i.FilePath : null);
            })
            .ToList();
        return ServiceResult<List<LibraryCatalogItemDto>>.Ok(result);
    }
}

public class GetLibraryAdminQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetLibraryAdminQuery, ServiceResult<List<LibraryAdminItemDto>>>
{
    public async Task<ServiceResult<List<LibraryAdminItemDto>>> Handle(GetLibraryAdminQuery request, CancellationToken cancellationToken)
    {
        var user = await ClassroomAccess.UserWithRoleAsync(db, request.CurrentUserId, cancellationToken);
        if (user is null)
            return ServiceResult<List<LibraryAdminItemDto>>.NotFound("User not found.");
        var role = user.Role.Name;
        if (!RoleNames.HasStaffAccess(role) && !role.Equals(RoleNames.Teacher, StringComparison.OrdinalIgnoreCase))
            return ServiceResult<List<LibraryAdminItemDto>>.Forbidden("Forbidden.");

        var items = await db.LibraryItems.AsNoTracking()
            .Include(i => i.UploadedBy)
            .OrderByDescending(i => i.CreatedAt)
            .ToListAsync(cancellationToken);
        var itemIds = items.Select(i => i.Id).ToList();
        var links = await db.ClassMaterials.AsNoTracking()
            .Where(m => itemIds.Contains(m.LibraryItemId))
            .Select(m => new { m.LibraryItemId, m.ClassId, m.Class.Title })
            .ToListAsync(cancellationToken);
        var linkMap = links.GroupBy(l => l.LibraryItemId)
            .ToDictionary(g => g.Key, g => g.Select(x => new LibraryLinkedClassDto(x.ClassId, x.Title)).ToList());

        return ServiceResult<List<LibraryAdminItemDto>>.Ok(items.Select(i => new LibraryAdminItemDto(
            i.Id, i.Title, i.Description, i.MediaType, i.MimeType, i.FilePath, i.Level, i.IsPublic,
            linkMap.GetValueOrDefault(i.Id) ?? [], (i.UploadedBy.FirstName + " " + i.UploadedBy.LastName), i.CreatedAt)).ToList());
    }
}
