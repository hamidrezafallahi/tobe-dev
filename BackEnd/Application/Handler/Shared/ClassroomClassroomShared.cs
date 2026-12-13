using LanguageInstitute.Application.Common.Authorization;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Classroom;

internal sealed record ViewerAccess(User User, bool IsTeacher, bool IsStaff, bool IsStudent);

internal static class ClassroomAccess
{
    public static async Task<User?> UserWithRoleAsync(IUnitOfWork db, int userId, CancellationToken ct) =>
        await db.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Id == userId, ct);

    /// <summary>
    /// Session teacher (or class teacher), staff/director/developer, an enrolled student or anyone who joined the room.
    /// Returns null when the user may not see the session.
    /// </summary>
    public static async Task<ViewerAccess?> ForSessionAsync(IUnitOfWork db, LiveSession session, int userId, CancellationToken ct)
    {
        var user = await UserWithRoleAsync(db, userId, ct);
        if (user is null)
            return null;

        var role = user.Role.Name;
        var isTeacher = session.TeacherUserId == userId || session.Class?.TeacherUserId == userId;
        var isStaff = RoleNames.HasStaffAccess(role);
        var isStudent = role.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase);

        if (isTeacher || isStaff)
            return new ViewerAccess(user, isTeacher, isStaff, isStudent);

        if (isStudent)
        {
            var classIds = await ClassContentAccess.GetStudentViewerClassIdsAsync(db, userId, ct);
            if (classIds.Contains(session.ClassId))
                return new ViewerAccess(user, false, false, true);
        }

        var joined = await db.LiveSessionParticipants.AnyAsync(
            p => p.LiveSessionId == session.Id && p.UserId == userId, ct);
        return joined ? new ViewerAccess(user, false, false, isStudent) : null;
    }

    /// <summary>Admitted students still in the room (they get pinned words and grammar saved for them).</summary>
    public static Task<List<int>> PresentStudentIdsAsync(IUnitOfWork db, LiveSession session, CancellationToken ct) =>
        db.LiveSessionParticipants
            .Where(p => p.LiveSessionId == session.Id
                && p.LeftAt == null
                && p.IsAdmitted
                && p.UserId != session.TeacherUserId
                && p.User.Role.Name == RoleNames.Student)
            .Select(p => p.UserId)
            .Distinct()
            .ToListAsync(ct);

    public static bool IsSessionTeacher(LiveSession session, int userId) =>
        session.TeacherUserId == userId || session.Class?.TeacherUserId == userId;

    public static async Task<LiveSession?> LoadSessionAsync(IUnitOfWork db, int sessionId, CancellationToken ct)
    {
        var query = db.LiveSessions.Include(s => s.Class).ThenInclude(c => c.Program)
            .Include(s => s.Teacher).Include(s => s.AgendaItems).AsQueryable();
        if (db.CourseClasses.HasLegacyCourseLink) query = query.Include(s => s.Class).ThenInclude(c => c.Course);
        return await query.FirstOrDefaultAsync(s => s.Id == sessionId, ct);
    }
}

internal static class ClassroomMaps
{
    public static SessionAgendaDto Agenda(LiveSession session) => new(
        session.Id,
        session.Topic,
        session.AgendaItems
            .Where(a => !a.IsDeleted)
            .OrderBy(a => a.SortOrder)
            .Select(a => new AgendaStepDto(a.Id, a.SortOrder, a.Title, a.Minutes))
            .ToList(),
        session.CurrentAgendaIndex,
        session.AgendaStepStartedAt);

    public static SessionVocabularyDto Vocabulary(SessionVocabularyItem v, bool savedByMe) => new(
        v.Id, v.LiveSessionId, v.Word, v.Ipa, v.PartOfSpeech, v.Meaning, v.Example, v.CreatedAt, savedByMe, v.LanguageId);

    /// <summary><paramref name="g"/> must have its GrammarLesson loaded.</summary>
    public static SessionGrammarDto Grammar(SessionGrammarItem g, bool savedByMe) => new(
        g.Id, g.LiveSessionId, g.GrammarLessonId, g.GrammarLesson.Title, g.GrammarLesson.Slug, g.GrammarLesson.Level,
        g.GrammarLesson.Summary, g.GrammarLesson.ContentMd, g.GrammarLesson.IsPublished, g.CreatedAt, savedByMe, g.GrammarLesson.LanguageId);

    /// <summary><paramref name="s"/> must have its GrammarLesson loaded.</summary>
    public static StudentGrammarDto StudentGrammar(StudentGrammarLesson s) => new(
        s.Id, s.GrammarLessonId, s.GrammarLesson.Title, s.GrammarLesson.Slug, s.GrammarLesson.Level, s.GrammarLesson.Summary,
        s.GrammarLesson.IsPublished, s.GrammarLesson.ReadMinutes(), s.SourceSessionId, s.CreatedAt, s.GrammarLesson.LanguageId);

    public static StudentWordDto Word(StudentWord w, DateTime nowUtc) => new(
        w.Id, w.Word, w.Ipa, w.Meaning, w.Example, w.Box, w.DueAt, w.IsDue(nowUtc), w.ReviewCount,
        w.LastReviewedAt, w.SourceSessionId, w.CreatedAt, w.LanguageId);

    public static SessionFeedbackDto Feedback(SessionFeedback f) => new(f.Rating, f.TagList, f.Comment, f.CreatedAt);

    /// <summary>Lesson rhythm used when a class has never had a plan (matches the public "how a lesson runs" section).</summary>
    public static readonly IReadOnlyList<(string Title, int Minutes)> DefaultAgenda =
    [
        ("گرم‌کردن", 10),
        ("ورودی تازه", 20),
        ("تمرین", 25),
        ("گروه‌های کوچک", 20),
        ("جمع‌بندی", 15)
    ];

    public static async Task<(int? Sequence, int? Total)> SequenceAsync(IUnitOfWork db, LiveSession session, CancellationToken ct)
    {
        var occurrence = await db.ClassSessionOccurrences.AsNoTracking()
            .FirstOrDefaultAsync(o => o.LiveSessionId == session.Id, ct);
        var total = await db.ClassSessionOccurrences
            .CountAsync(o => o.ClassId == session.ClassId && o.Status != OccurrenceStatus.Cancelled, ct);
        var fallbackTotal = session.Class?.PlannedSessionCount ?? session.Class?.Course?.DefaultSessionCount;
        return (occurrence?.SequenceNo, total > 0 ? Math.Max(total, fallbackTotal ?? 0) : fallbackTotal);
    }
}

internal static class WordBank
{
    /// <summary>Adds a word or merges details into the existing card. Returns (card, added).</summary>
    public static async Task<(StudentWord Word, bool Added)> UpsertAsync(
        IUnitOfWork db,
        int userId,
        string word,
        string? ipa,
        string? meaning,
        string? example,
        int? sourceSessionId,
        int? sourceVocabularyItemId,
        CancellationToken ct,
        IDictionary<string, StudentWord>? pending = null,
        int languageId = ContentLanguage.EnglishId)
    {
        var normalized = StudentWord.Normalize(word);
        var key = $"{userId}:{languageId}:{normalized}";
        if (pending is not null && pending.TryGetValue(key, out var queued))
            return (queued, false);

        var existing = await db.StudentWords
            .FirstOrDefaultAsync(w => w.UserId == userId && w.LanguageId == languageId && w.NormalizedWord == normalized, ct);
        if (existing is not null)
        {
            existing.MergeDetails(ipa, meaning, example);
            return (existing, false);
        }

        var created = StudentWord.Create(userId, word, ipa, meaning, example, sourceSessionId, sourceVocabularyItemId, languageId);
        db.StudentWords.Add(created);
        if (pending is not null)
            pending[key] = created;
        return (created, true);
    }
}

internal static class GrammarBank
{
    /// <summary>Adds the lesson to the student's list unless it is already there. Returns true when it was added.</summary>
    public static async Task<bool> AddAsync(
        IUnitOfWork db,
        int userId,
        int grammarLessonId,
        int? sourceSessionId,
        CancellationToken ct,
        ISet<string>? pending = null)
    {
        var key = $"{userId}:{grammarLessonId}";
        if (pending is not null && pending.Contains(key))
            return false;
        if (await db.StudentGrammarLessons.AnyAsync(g => g.UserId == userId && g.GrammarLessonId == grammarLessonId, ct))
            return false;
        db.StudentGrammarLessons.Add(StudentGrammarLesson.Create(userId, grammarLessonId, sourceSessionId));
        pending?.Add(key);
        return true;
    }
}
