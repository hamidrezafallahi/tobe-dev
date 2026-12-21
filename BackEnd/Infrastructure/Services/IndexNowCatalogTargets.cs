using LanguageInstitute.Application.Common.IndexNow;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Infrastructure.Services;

internal static class IndexNowCatalogTargets
{
    // Only explicit creation markers resolve generated identities after commit. Both keys
    // have unique constraints among non-deleted rows in the canonical database.
    public static async Task<Dictionary<string, string>> ResolveAsync(AppDbContext db, IEnumerable<string> paths, CancellationToken ct)
    {
        var allPaths = paths.Distinct(StringComparer.Ordinal).ToArray();
        var courseCodes = allPaths.Where(x => x.StartsWith(IndexNowOutboxMessage.PendingCourseCodePrefix, StringComparison.Ordinal))
            .Select(x => x[IndexNowOutboxMessage.PendingCourseCodePrefix.Length..]).ToArray();
        var teacherUserIds = allPaths.Where(x => x.StartsWith(IndexNowOutboxMessage.PendingTeacherUserPrefix, StringComparison.Ordinal))
            .Select(x => int.TryParse(x[IndexNowOutboxMessage.PendingTeacherUserPrefix.Length..], out var userId) ? userId : 0)
            .Where(x => x > 0).ToArray();
        var resolved = new Dictionary<string, string>(StringComparer.Ordinal);
        if (courseCodes.Length > 0)
            foreach (var course in await db.Courses.AsNoTracking().Where(x => x.IsActive && courseCodes.Contains(x.Code))
                .Select(x => new { x.Code, x.Id }).ToListAsync(ct))
                resolved.Add(IndexNowOutboxMessage.PendingCourseCodePrefix + course.Code, IndexNowPaths.Course(course.Id));
        if (teacherUserIds.Length > 0)
            foreach (var teacher in await db.TeacherProfiles.AsNoTracking().Where(x => x.IsPublished && teacherUserIds.Contains(x.UserId))
                .Select(x => new { x.UserId, x.Id }).ToListAsync(ct))
                resolved.Add(IndexNowOutboxMessage.PendingTeacherUserPrefix + teacher.UserId, IndexNowPaths.Teacher(teacher.Id));
        return resolved;
    }
}
