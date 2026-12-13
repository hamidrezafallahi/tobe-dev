using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.PublicSite;

internal static class TeachingModeNames
{
    private static readonly TeachingModes[] Order =
    [
        TeachingModes.Online, TeachingModes.InPerson, TeachingModes.Private, TeachingModes.SemiPrivate, TeachingModes.Group
    ];

    public static IReadOnlyList<string> ToNames(TeachingModes modes) =>
        Order.Where(m => modes.HasFlag(m)).Select(m => m.ToString()).ToList();

    public static TeachingModes Parse(IEnumerable<string>? names)
    {
        var result = TeachingModes.None;
        foreach (var raw in names ?? [])
            result |= ParseOne(raw);
        return result;
    }

    public static TeachingModes ParseOne(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return TeachingModes.None;
        if (Enum.TryParse<TeachingModes>(raw.Trim(), ignoreCase: true, out var mode)
            && mode != TeachingModes.None
            && Order.Contains(mode))
            return mode;
        throw new DomainException("Unknown teaching mode.");
    }
}

internal static class PublicSiteMap
{
    public static RatingSummaryDto Rating(IReadOnlyCollection<int> ratings) =>
        ratings.Count == 0
            ? new RatingSummaryDto(0, 0)
            : new RatingSummaryDto(Math.Round(ratings.Average(), 1), ratings.Count);

    public static IReadOnlyList<TeacherLanguageDto> Languages(TeacherProfile? profile) =>
        profile is null
            ? []
            : profile.Languages
                .Where(l => !l.IsDeleted)
                .OrderBy(l => l.SortOrder)
                .Select(l => new TeacherLanguageDto(l.Language, l.LevelList))
                .ToList();

    public static TeacherProfileAdminDto ToAdminDto(User user, TeacherProfile? profile) => new(
        user.Id,
        user.FullName,
        user.Email ?? "",
        user.IsActive,
        profile?.Id,
        profile?.Headline,
        profile?.Bio,
        profile?.TeachingStyle,
        profile?.PhotoUrl,
        profile?.YearsOfExperience,
        TeachingModeNames.ToNames(profile?.TeachingModes ?? TeachingModes.None),
        Languages(profile),
        profile?.IsPublished ?? false,
        profile?.SortOrder ?? 0,
        profile?.IntroVideoUrl);

    public static CoursePublicProfileAdminDto ToAdminDto(Course course, CoursePublicProfile? profile) => new(
        course.Id,
        course.Name,
        course.Program?.Name ?? string.Empty,
        course.LevelCode,
        course.IsActive,
        profile is not null,
        profile?.Language,
        profile?.ShortDescription,
        profile?.Description,
        profile?.Highlights,
        profile?.Audience,
        profile?.ImageUrl,
        TeachingModeNames.ToNames(profile?.TeachingModes ?? TeachingModes.None),
        profile?.IsPublished ?? false,
        profile?.SortOrder ?? 0);

    public static PublicReviewDto ToPublic(Review r) =>
        new(r.Id, r.AuthorDisplayName, r.Rating, r.Comment, r.CreatedAt);

    public static MyReviewDto ToMine(Review r) => new(
        r.Id, r.TargetType.ToString(), r.TeacherUserId, r.Rating, r.Comment,
        r.Status.ToString(), r.ModerationNote, r.CreatedAt, r.UpdatedAt);

    public static ReviewAdminDto ToAdmin(Review r) => new(
        r.Id,
        r.TargetType.ToString(),
        r.TeacherUserId,
        r.Teacher?.FullName,
        r.AuthorUserId,
        r.Author?.FullName ?? string.Empty,
        r.AuthorDisplayName,
        r.Rating,
        r.Comment,
        r.Status.ToString(),
        r.ModerationNote,
        r.CreatedAt,
        r.ModeratedAt);

    public static PlacementRequestDto ToDto(PlacementRequest p, string? requestedClassTitle = null, int? requestedProgramId = null, string? requestedProgramName = null) => new(
        p.Id,
        p.FirstName,
        p.LastName,
        p.Phone,
        p.Email,
        p.Age,
        p.Language,
        p.CurrentLevel,
        p.PreferredMode == TeachingModes.None ? "Any" : p.PreferredMode.ToString(),
        p.PreferredTime,
        p.Notes,
        p.Status.ToString(),
        p.StaffNote,
        p.SmsStatus.ToString(),
        ErrorCatalog.KeyOf(p.SmsError).Code,
        p.CreatedAt,
        p.UpdatedAt,
        p.RequestedClassId,
        requestedClassTitle, requestedProgramId, requestedProgramName);

    /// <summary>Weekly slots of classes, keyed by class id, ordered Saturday-first (Iranian week).</summary>
    public static async Task<Dictionary<int, List<ClassSlotDto>>> SlotsAsync(
        IUnitOfWork db, IReadOnlyCollection<int> classIds, CancellationToken ct)
    {
        if (classIds.Count == 0)
            return new Dictionary<int, List<ClassSlotDto>>();
        var rows = await db.ClassSchedules.AsNoTracking()
            .Where(s => classIds.Contains(s.ClassId))
            .Select(s => new { s.ClassId, s.DayOfWeek, s.StartTime, s.EndTime })
            .ToListAsync(ct);
        return rows
            .GroupBy(r => r.ClassId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(r => ((int)r.DayOfWeek + 1) % 7).ThenBy(r => r.StartTime)
                    .Select(r => new ClassSlotDto((int)r.DayOfWeek, r.StartTime.ToString("HH:mm"), r.EndTime.ToString("HH:mm")))
                    .ToList());
    }

    /// <summary>Counts of approved ratings per star (index 0 = one star … 4 = five stars).</summary>
    public static IReadOnlyList<int> Breakdown(IReadOnlyCollection<int> ratings) =>
        Enumerable.Range(1, 5).Select(star => ratings.Count(r => r == star)).ToList();

    /// <summary>Latest course-level tuition (not class-specific).</summary>
    public static async Task<FeePlan?> LatestCourseFeeAsync(IUnitOfWork db, int courseId, CancellationToken ct) =>
        await db.FeePlans
            .Where(f => f.CourseId == courseId && f.ClassId == null && f.IsActive)
            .OrderByDescending(f => f.CreatedAt)
            .FirstOrDefaultAsync(ct);
}

/// <summary>Who may write a review: logged-in Students; teacher reviews only from that teacher's learners.</summary>
internal sealed record ReviewTarget(ReviewTargetType Type, int? TeacherUserId);

internal static class ReviewRules
{
    public static async Task<(ReviewTarget? Target, User? Author, ServiceResponse? Error)> ResolveAsync(
        IUnitOfWork db,
        int? teacherProfileId,
        int currentUserId,
        CancellationToken ct)
    {
        var author = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == currentUserId, ct);
        if (author is null)
            return (null, null, ServiceResponse.Failed("User not found.", 401));
        if (!author.Role.Name.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase))
            return (null, author, ServiceResponse.Failed("Only learners can write reviews.", 403));

        if (teacherProfileId is null)
            return (new ReviewTarget(ReviewTargetType.Institute, null), author, null);

        var profile = await db.TeacherProfiles
            .FirstOrDefaultAsync(p => p.Id == teacherProfileId && p.IsPublished, ct);
        if (profile is null)
            return (null, author, ServiceResponse.Failed("Teacher not found.", 404));

        var taughtBy = await db.ClassEnrollments.AnyAsync(e =>
            e.StudentUserId == currentUserId
            && e.Status != EnrollmentStatus.PendingPayment
            && e.Class.TeacherUserId == profile.UserId, ct);
        if (!taughtBy)
            return (null, author, ServiceResponse.Failed("You can review a teacher only after attending their class.", 403));

        return (new ReviewTarget(ReviewTargetType.Teacher, profile.UserId), author, null);
    }

    public static Task<Review?> FindExistingAsync(IUnitOfWork db, ReviewTarget target, int authorUserId, CancellationToken ct) =>
        db.Reviews.FirstOrDefaultAsync(r =>
            r.AuthorUserId == authorUserId
            && r.TargetType == target.Type
            && r.TeacherUserId == target.TeacherUserId, ct);
}
